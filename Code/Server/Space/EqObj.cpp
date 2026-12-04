#include <algorithm>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>

#include <Common/Archetype.h>
#include <Common/CArchGroup.h>
#include <Common/CArchGroupManager.h>
#include <Common/CArchGrpTraverser.h>
#include <Common/CAttachedEquip.h>
#include <Common/CEArmor.h>
#include <Common/CECargo.h>
#include <Common/CECargoPod.h>
#include <Common/CEGun.h>
#include <Common/CELauncher.h>
#include <Common/CEShield.h>
#include <Common/CETractor.h>
#include <Common/CEqObj.h>
#include <Common/CEquipTraverser.h>
#include <Common/CExternalEquip.h>
#include <Common/CFLIDMaker.h>
#include <Common/CLoot.h>
#include <Common/CShip.h>
#include <Common/CSolar.h>
#include <Common/IBehaviorManager.h>
#include <Common/IObjInspect.h>
#include <Common/PhySys.h>
#include <Common/ShieldEquipConsts.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/EqObj.h"
#include "Space/ProjectileLaunch.h"
#include "Space/ServerFuseDB.h"
#include "Space/SpaceDefs.h"
#include "Space/SpaceMessages.h"
#include "Space/SrvCounterMeasureDropper.h"
#include "Space/SrvGun.h"
#include "Space/SrvMineDropper.h"
#include "Space/SrvRepairDroid.h"
#include "Space/SrvThruster.h"
#include "Space/SrvTractor.h"

/*
 * EqObj.cpp
 *
 * The server's object of everything with equipment: the server side of the
 * equipment, its fuses, its damage model and its loot.
 */

namespace
{
	// How often the cargo decays, the speed loot is thrown off with, and the
	// most loot objects an item makes (unless it is temporary).
	const float CARGO_DECAY_INTERVAL = 1.0f;
	const float LOOT_LAUNCH_SPEED = 15.0f;
	const int MAX_LOOT_PER_ITEM = 6;

	// The time after which a dead hull or a disabled launcher of an object
	// that recovers comes back.
	const double RECOVERY_TIME = 60.0;

	// May the player take the loot of this object: a solar's goes only to a
	// player the solar allows (PlayerData::visit_allowed).
	bool LootAllowed(unsigned int client, CObject* object)
	{
		if (!Players.is_valid(client))
		{
			return true;
		}
		CSolar* solar = CObjectCast<CSolar>(object);
		return Players[client].visit_allowed(solar->get_id(), solar->GetVisitValue());
	}

	// The player took loot of a solar: the visit is noted.
	void NoteLootVisit(CObject* object, unsigned int client)
	{
		CSolar* solar = CObjectCast<CSolar>(object);
		if (solar != nullptr && Players.is_valid(client))
		{
			Players[client].add_visit(solar->get_id(), solar->GetVisitValue());
		}
	}

	// A ship that strafes or fires its thrusters may not switch its engine off.
	bool IsThrusting(const CShip* ship)
	{
		return ship->get_strafe_dir() != 0 || ship->any_thrusters_on();
	}

	// The damage a player's ship takes is scaled by the player's difficulty.
	float PlayerScaled(const EqObj* object, float damage)
	{
		const unsigned int client = object->csimple()->GetOwnerPlayer();
		const unsigned int ship = object->get_id();
		if (Players.is_valid_ship_owner(client, ship))
		{
			return Players[client].get_damage_scale() * damage;
		}
		return damage;
	}

	// Tells the controllers and the object's AI about damage.
	void SendDamage(CEqObj* eqobj, const DamageMessage& message)
	{
		SendControllerMessage(CONTROLLER_MSG_DAMAGE, &message);

		IBehaviorManager* behavior = eqobj->get_behavior_interface();
		if (behavior != nullptr)
		{
			DamageNotice notice;
			notice.system = message.system;
			notice.inflictor = message.inflictor;
			notice.object = message.object;
			notice.equipType = message.equipType;
			notice.groupType = message.groupType;
			notice.cause = message.cause;
			notice.damage = message.damage;
			notice.relativeDamage = message.relativeDamage;
			notice.relativeHealth = message.relativeHealth;

			IBehaviorManager::Message notify;
			notify.type = BEHAVIOR_MSG_DAMAGE;
			notify.data = &notice;
			behavior->receive(notify);
		}
	}

	// Lights or puts out the fuses whose hit points the change from
	// 'hit_pts' to 'new_hit_pts' passes.
	template <class Light, class Unlight>
	void BurnFuses(const Archetype::FuseIgnitionList& fuses, float hit_pts, float new_hit_pts, Light light, Unlight unlight)
	{
		for (const Archetype::FuseIgnition& fuse : fuses)
		{
			if (hit_pts > new_hit_pts)
			{
				if (hit_pts > fuse.hitPts && fuse.hitPts >= new_hit_pts)
				{
					light(fuse);
				}
			}
			else if (fuse.hitPts < new_hit_pts && hit_pts <= fuse.hitPts)
			{
				unlight(fuse);
			}
		}
	}
}

EqObj::EqObj() : decayTimer(0.0f), dying(false)
{
}

EqObj::~EqObj()
{
	dockings.clear();
	disconnect_equipment();
}

bool EqObj::is_dying() const
{
	return is_fuse_burning();
}

//-----------------------------------------------------------------------------
// IObjAffect
//-----------------------------------------------------------------------------

int EqObj::fire_weapons(const unsigned short* guns, unsigned int count, const Vector* target, int client)
{
	if (starSystem == nullptr || is_dead())
	{
		return -5;
	}

	int result = 0;
	std::vector<unsigned short> fired;
	CSimple* gunTarget = nullptr;
	unsigned short gunSubTarget = SUBOBJ_ID_NONE;

	for (unsigned int i = 0; i < count; i++)
	{
		SrvLauncher* launcher = static_cast<SrvLauncher*>(find_server_equip(guns[i]));
		if (launcher == nullptr)
		{
			result = -2;
			continue;
		}

		CEquip* equip = launcher->equip;
		if (equip == nullptr)
		{
			continue;
		}

		bool ok;
		if (client == -1 || client == 0)
		{
			// The server's own shot; without a target, or with projectiles
			// that keep to the gun, straight ahead.
			if (target == nullptr || CELauncher::cast(equip)->ProjectileArch()->forceGunOri)
			{
				launcher->fire_forward(client);
				continue;
			}
			ok = launcher->fire(*target);
		}
		else
		{
			ok = launcher->fire_remote(*target);
		}

		// The guns' shots (not the missiles') are told to the observers.
		CEGun* gun = ok ? CEGun::cast(equip) : nullptr;
		if (gun != nullptr && gun->MunitionArch()->seeker == Archetype::Munition::SeekerType::None)
		{
			fired.push_back(gun->GetID());
			if (gunTarget == nullptr)
			{
				gun->GetTarget(gunTarget, gunSubTarget);
			}
		}
	}

	if (!fired.empty())
	{
		// A multiplayer client gets the target position relative to the
		// target object.
		Vector position = *target;
		if (!SinglePlayer() && gunTarget != nullptr)
		{
			Transform transform = gunTarget->get_transform();
			position = transform.inverse_rotate_translate(*target);
		}
		get_system()->guns_fired(get_id(), fired, position, client);
	}
	return result;
}

int EqObj::tractor_single(const unsigned short& tractor, IObjRW* object, int client)
{
	if (starSystem == nullptr || is_dead())
	{
		return -5;
	}
	if (object == nullptr)
	{
		return -4;
	}

	int result = 0;
	if (client == -1)
	{
		client = 0;
	}

	// A single player's client works its own tractor.
	if (!SinglePlayer() || client == 0)
	{
		CEquip* equip = ceqobj()->equipManager.FindByID(tractor);
		if (equip == nullptr)
		{
			result = -2;
		}
		else if (static_cast<CETractor*>(equip)->AddTarget(CObjectCast<CLoot>(const_cast<CObject*>(object->cobject()))) != 0)
		{
			result = -5;
		}
	}

	if (client != 0 || result == 0)
	{
		XTractorObjects info;
		info.ship = get_id();
		info.unknown04 = tractor;
		info.objects.push_back(object->get_id());
		starSystem->tractor_objects(client, info);
	}
	return result;
}

int EqObj::tractor_objects(const unsigned short& tractor, const std::vector<IObjRW*>& objects, int client)
{
	if (starSystem == nullptr || is_dead())
	{
		return -5;
	}

	int result = 0;
	if (client == -1)
	{
		client = 0;
	}

	if (!SinglePlayer() || client == 0)
	{
		CETractor* beam = CETractor::cast(ceqobj()->equipManager.FindByID(tractor));
		if (beam == nullptr)
		{
			result = -2;
		}
		else
		{
			int count = 0;
			for (IObjRW* object : objects)
			{
				if (object != nullptr && beam->AddTarget(CObjectCast<CLoot>(const_cast<CObject*>(object->cobject()))) == 0)
				{
					count++;
				}
			}
			if (count == 0)
			{
				result = -4;
			}
		}
	}

	if (client != 0 || result == 0)
	{
		XTractorObjects info;
		info.ship = get_id();
		info.unknown04 = tractor;
		for (IObjRW* object : objects)
		{
			info.objects.push_back(object->get_id());
		}
		starSystem->tractor_objects(client, info);
	}
	return result;
}

int EqObj::set_gun_target(const unsigned short& gun, IObjRW* target, unsigned short sub_obj, int client)
{
	if (starSystem == nullptr || is_dead())
	{
		return -5;
	}

	int result = 0;
	if (client == -1)
	{
		client = 0;
	}

	bool set = false;
	if (!SinglePlayer() || client == 0)
	{
		CEquip* equip = ceqobj()->equipManager.FindByID(gun);
		if (equip == nullptr || equip->IsDestroyed())
		{
			result = -2;
		}
		else
		{
			CEGun* cegun = CEGun::cast(equip);
			if (cegun == nullptr)
			{
				result = -4;
			}
			else
			{
				CSimple* simple = target != nullptr ? CObjectCast<CSimple>(const_cast<CObject*>(target->cobject())) : nullptr;
				set = cegun->SetTarget(simple, sub_obj);
			}
		}
	}

	if (client != 0 || (set && result == 0))
	{
		starSystem->set_gun_target(get_id(), gun, target, sub_obj, client);
	}
	return result;
}

int EqObj::toggle_item(const unsigned short& id, bool on, int client)
{
	if (starSystem == nullptr || is_dead())
	{
		return -5;
	}

	int result = 0;
	if (client == -1)
	{
		client = 0;
	}

	bool changed = false;
	if (!SinglePlayer() || client == 0)
	{
		CEquip* equip = ceqobj()->equipManager.FindByID(id);
		if (equip == nullptr || equip->IsDestroyed())
		{
			result = -2;
		}
		else if (!on && equip->GetType() == EQUIP_ENGINE && IsThrusting(CObjectCast<CShip>(cobj)))
		{
			result = -5;
		}
		else if (equip->IsActive() != on)
		{
			equip->Activate(on);
			changed = true;
		}
	}

	if (client != 0 || (changed && result == 0))
	{
		starSystem->activate_equip(get_id(), id, on, client);
	}
	return result;
}

int EqObj::use_item(unsigned short id, unsigned int count, int)
{
	if (starSystem == nullptr || is_dead())
	{
		return -5;
	}

	CECargo* cargo = CECargo::cast(ceqobj()->equipManager.FindByID(id));
	if (cargo == nullptr)
	{
		SERVER_WARNING("EqObj::use_item() couldn't find target item on Client request.");
		return -2;
	}

	if (cargo->GetCount() < count)
	{
		count = cargo->GetCount();
	}

	int used = 0;
	switch (cargo->EquipArch()->get_class_type())
	{
	case Archetype::REPAIR_KIT:
		used = use_repair_kits(id, cargo->EquipArch(), count);
		break;

	case Archetype::SHIELD_BATTERY:
		used = use_shield_batteries(id, cargo->EquipArch(), count);
		break;

	default:
		return -5;
	}

	if (used <= 0)
	{
		return -5;
	}

	cargo->RemoveFromStack(used);
	starSystem->use_item(this, id, used);
	return 0;
}

int EqObj::use_repair_kits(unsigned short, const Archetype::Equipment* kit, int count)
{
	// Repair kits mend the hull.
	if (ceqobj()->get_relative_health() >= 1.0f)
	{
		return 0;
	}

	DamageList repair;
	repair.set_cause(DC_REPAIR_KIT);
	repair.set_inflictor_id(get_id());
	repair.set_inflictor_owner_player(csimple()->GetOwnerPlayer());

	const float hitPts = ceqobj()->get_hit_pts();
	const float maxHitPts = ceqobj()->get_max_hit_pts();

	// As many kits as the damage needs (one more for a rest above 5% of a
	// kit), at most 'count'.
	const float needed = (maxHitPts - hitPts) / kit->hitPoints;
	int used = static_cast<int>(needed);
	if (needed - used > 0.05f)
	{
		used++;
	}
	if (count < used)
	{
		used = count;
	}

	if (used > 0)
	{
		repair.add_damage_entry(SUBOBJ_ID_ROOT, (std::min)(used * kit->hitPoints + hitPts, maxHitPts), DamageEntry::SOF_ALIVE);
		apply_damage_list(repair);
	}
	return used;
}

int EqObj::use_shield_batteries(unsigned short, const Archetype::Equipment* battery, int count)
{
	// Shield batteries charge the weakest shield.
	float lowest = 1.0f;
	CEquip* shield = nullptr;

	CEquipTraverser traverser(EQUIP_SHIELD);
	for (CEquip* equip = ceqobj()->equipManager.Traverse(traverser); equip != nullptr;
		equip = ceqobj()->equipManager.Traverse(traverser))
	{
		const float health = equip->GetRelativeHealth();
		if (health < lowest && equip->GetMaxHitPoints() > 0.0f)
		{
			lowest = health;
			shield = equip;
		}
	}

	if (shield == nullptr)
	{
		return 0;
	}

	DamageList damage;
	damage.set_cause(DC_SHIELD_BATTERY);
	damage.set_inflictor_id(get_id());
	damage.set_inflictor_owner_player(get_owner_player());

	const float hitPts = shield->GetHitPoints();
	const float maxHitPts = shield->GetMaxHitPoints();
	const float needed = (maxHitPts - hitPts) / battery->hitPoints;
	int used = static_cast<int>(needed);
	if (needed - used > 0.05f)
	{
		used++;
	}
	if (count < used)
	{
		used = count;
	}

	if (used > 0)
	{
		damage.add_damage_entry(shield->GetID(), (std::min)(used * battery->hitPoints + hitPts, maxHitPts), DamageEntry::SOF_ALIVE);
		apply_damage_list(damage);
	}
	return used;
}

int EqObj::activate(bool on, unsigned int index)
{
	return ceqobj()->activate(on, index);
}

//-----------------------------------------------------------------------------
// Docking
//-----------------------------------------------------------------------------

void EqObj::add_docking(int dock, unsigned int object)
{
	Docking docking;
	docking.dock = dock;
	docking.object = object;
	dockings.push_back(docking);
	starSystem->add_active(this);
}

bool EqObj::remove_docking(int dock, unsigned int object)
{
	for (auto it = dockings.begin(); it != dockings.end(); ++it)
	{
		if (it->object == object && (dock < 0 || it->dock == dock))
		{
			dockings.erase(it);
			starSystem->remove_active(this);
			return true;
		}
	}
	return false;
}

void EqObj::update_docking(float)
{
	CEqObj* eqobj = ceqobj();
	auto it = dockings.begin();
	while (it != dockings.end())
	{
		GameObject* object = starSystem->find(it->object, OBJ_SHIPS);
		if (object == nullptr)
		{
			it = dockings.erase(it);
			starSystem->remove_active(this);
			continue;
		}

		const Archetype::DockHardpointInfo& dock = eqobj->eqobjarch()->dockInfo[it->dock];

		Vector position;
		Matrix orientation;
		eqobj->launch_pos(position, orientation, it->dock);

		// Where the ship's mount point is.
		INSTANCE_INDEX hardpoint;
		HardpointInfo info;
		FindHardpoint_OS(object->get_index(), "hpmount", hardpoint, info);
		Transform mount(info.orientation, info.point);
		Transform world = DALib::Engine->get_transform(object->get_index()) * mount;

		Vector offset = world.translation - position;
		if (offset.magnitude_squared() >= dock.radius * dock.radius)
		{
			++it;
			continue;
		}

		// The ship reached the dock: through a gate or hole, or it lands
		// (moor points: it moors).
		// (As shipped: an object with no type counts as a gate.)
		const unsigned int type = get_object_type();
		if (type == (type & (OBJ_JUMP_GATE | OBJ_AIRLOCK_GATE)) || (type & OBJ_JUMP_HOLE) != 0)
		{
			starSystem->jump_out(object, this);
		}
		else
		{
			const bool lands = !(dock.type == TERMINAL_MOOR_SMALL || dock.type == TERMINAL_MOOR_MEDIUM ||
				dock.type == TERMINAL_MOOR_LARGE);
			starSystem->queue_dock(object, this, ceqobj()->get_dock_target(), lands);
		}

		it = dockings.erase(it);
		starSystem->remove_active(this);
	}
}

bool EqObj::is_docking(unsigned int object) const
{
	for (const Docking& docking : dockings)
	{
		if (docking.object == object)
		{
			return true;
		}
	}
	return false;
}

//-----------------------------------------------------------------------------
// GameObject
//-----------------------------------------------------------------------------

void EqObj::kill()
{
	for (size_t i = 0; i < dockings.size(); i++)
	{
		starSystem->remove_active(this);
	}

	if (!SinglePlayer() || csimple()->GetOwnerPlayer() == 0)
	{
		ceqobj()->disconnect(static_cast<IObjRW*>(this));
	}

	GameObject::kill();
}

void EqObj::init_equipment()
{
	connect_equipment();

	CEqObj* eqobj = ceqobj();
	for (const Archetype::FuseIgnition& fuse : eqobj->eqobjarch()->fuseIgnitions)
	{
		if (eqobj->get_hit_pts() <= fuse.hitPts)
		{
			light_fuse(0, fuse.fuse, SUBOBJ_ID_ROOT, fuse.fuseT, -1.0f);
		}
	}

	CArchGrpTraverser traverser;
	for (CArchGroup* group = eqobj->archGroupManager.Traverse(traverser); group != nullptr;
		group = eqobj->archGroupManager.Traverse(traverser))
	{
		for (const Archetype::FuseIgnition& fuse : group->FuseIgnitions())
		{
			if (group->GetHitPoints() <= fuse.hitPts)
			{
				light_fuse(0, fuse.fuse, group->GetID(), fuse.fuseT, -1.0f);
			}
		}
	}
}

bool EqObj::update(float delta)
{
	if (!GameObject::update(delta))
	{
		return false;
	}

	// An object that recovers gets its hull back a while after it was
	// destroyed, and its disabled launchers a while after they were hit.
	if (ceqobj()->recovers)
	{
		const double now = Timing::read();

		DamageList damage;
		damage.set_cause(DC_RECOVERY);
		if (ceqobj()->get_relative_health() <= 0.0 && now - lastDamageTime > RECOVERY_TIME)
		{
			damage.add_damage_entry(SUBOBJ_ID_ROOT, ceqobj()->get_max_hit_pts(), DamageEntry::SOF_ALIVE);
		}

		for (ServerEquip* server : equipment)
		{
			CEquip* equip = server->equip;
			if (CELauncher::cast(equip) != nullptr && equip->IsDisabled() &&
				now - static_cast<SrvLauncher*>(server)->lastDamage > RECOVERY_TIME)
			{
				damage.add_damage_entry(equip->GetID(), equip->GetMaxHitPoints(), DamageEntry::SOF_ALIVE);
			}
		}

		if (!damage.damageEntries.empty())
		{
			apply_damage_list(damage);
		}
	}

	update_docking(delta);

	for (ServerEquip* server : equipment)
	{
		server->update(delta);
	}

	decayTimer += delta;
	if (decayTimer > CARGO_DECAY_INTERVAL)
	{
		decay_cargo(decayTimer);
		decayTimer = 0.0f;
	}

	for (ServerFuse& fuse : fuses)
	{
		fuse.Burn(delta);
	}

	return !is_dead();
}

bool EqObj::object_destroyed(DestroyType type, unsigned int killer)
{
	if (!dying)
	{
		dying = true;
		if (csimple()->GetOwnerPlayer() == 0)
		{
			// A controller may give the object a death fuse (a death in a
			// comm): it burns first.
			if (type == FUSE)
			{
				DeathFuseMessage fuse;
				fuse.system = starSystem->get_id();
				fuse.object = get_id();
				get_type(fuse.type);
				fuse.time = 0.0f;
				SendControllerMessage(CONTROLLER_MSG_DEATH_FUSE, &fuse);

				if (fuse.time > 0.0f && light_fuse(killer, DEATH_COMM_FUSE, SUBOBJ_ID_NONE, 0.0f, fuse.time))
				{
					IBehaviorManager* behavior = ceqobj()->get_behavior_interface();
					if (behavior != nullptr)
					{
						const unsigned int id = get_id();
						IBehaviorManager::Message message;
						message.type = BEHAVIOR_MSG_DYING;
						message.data = &id;
						behavior->receive(message);
					}

					for (size_t i = 0; i < dockings.size(); i++)
					{
						starSystem->remove_active(this);
					}

					ceqobj()->disconnect(static_cast<IObjRW*>(this));
					return false;
				}
			}
		}
		else if (!SinglePlayer() && type == FUSE && is_player())
		{
			// A player's ship was destroyed: everyone hears of it.
			SendGroupMessageToAll(static_cast<BaseGroupMessage::Type>(20), get_owner_player());
			serverStats.deaths++;
		}
	}

	csimple()->set_hit_pts(0.0f);

	ObjectDestroyedMessage message;
	message.object = get_id();
	message.killer = killer;
	message.system = starSystem->get_id();
	message.type = type;
	message.ownerPlayer = csimple()->GetOwnerPlayer();
	message.position = get_position();
	if (type == FUSE)
	{
		get_loot(message.loot);
	}
	SendControllerMessage(CONTROLLER_MSG_OBJECT_DESTROYED, &message);

	starSystem->object_destroyed(this, type);
	kill();

	if (type == FUSE)
	{
		explode();
		// A multiplayer client drops its own ship's loot.
		if (SinglePlayer() || csimple()->GetOwnerPlayer() == 0)
		{
			drop_loot(message.loot);
		}
	}
	return true;
}

void EqObj::explode()
{
	const Archetype::EqObj* archetype = ceqobj()->eqobjarch();
	if (archetype->explosionArch.IsEmpty())
	{
		return;
	}

	const Archetype::Explosion* explosion = Archetype::GetExplosion(archetype->explosionArch);
	if (IsDamagingExplosion(explosion))
	{
		ExplosionDamageEvent event;
		event.projectileID = get_id();
		event.attackerID = get_id();
		event.cause = DC_EXPLOSION;
		event.position = get_position();
		event.explosion = explosion;
		event.collisionGroup = PhySys::GetCollisionGroup(cobj);
		starSystem->explosion(event);
	}
}

void EqObj::get_loot(EquipDescVector& loot)
{
	EquipDesc item;
	CEquipTraverser traverser;
	for (CEquip* equip = ceqobj()->equipManager.Traverse(traverser); equip != nullptr;
		equip = ceqobj()->equipManager.Traverse(traverser))
	{
		if (!equip->IsDestroyed() && equip->GetType() != EQUIP_CARGO_POD && equip->IsLootable() && equip->GetEquipDesc(item))
		{
			loot.equip.push_back(item);
		}
	}
}

void EqObj::drop_loot(const EquipDescVector& loot)
{
	std::vector<LootLaunch> launches;
	launches.reserve(loot.equip.size());

	// Items are thrown off until there are six loot objects or more.
	int count = 0;
	for (const EquipDesc& item : loot.equip)
	{
		if (count >= MAX_LOOT_PER_ITEM)
		{
			break;
		}
		count += make_loot(item, launches);
	}

	if (!launches.empty())
	{
		starSystem->create_loot(get_id(), LOOT_DROPPED, launches.data(), static_cast<unsigned int>(launches.size()));
	}
}

//-----------------------------------------------------------------------------
// The server side of the equipment
//-----------------------------------------------------------------------------

void EqObj::connect_equipment()
{
	disconnect_equipment();

	CEquipTraverser traverser;
	for (CEquip* equip = ceqobj()->equipManager.Traverse(traverser); equip != nullptr;
		equip = ceqobj()->equipManager.Traverse(traverser))
	{
		create_server_equip(equip->GetID());
	}
}

void EqObj::disconnect_equipment()
{
	for (ServerEquip* server : equipment)
	{
		delete server;
	}
	equipment.clear();
}

void EqObj::create_server_equip(unsigned short id)
{
	CEquip* equip = ceqobj()->equipManager.FindByID(id);
	switch (equip->GetType())
	{
	case EQUIP_TRACTOR:
		equipment.push_back(new SrvTractor(equip, this));
		break;

	case EQUIP_THRUSTER:
		equipment.push_back(new SrvThruster(equip, this));
		break;

	case EQUIP_REPAIR_DROID:
		equipment.push_back(new SrvRepairDroid(equip, this));
		break;

	case EQUIP_GUN:
		equipment.push_back(new SrvGun(equip, this));
		break;

	case EQUIP_MINE_DROPPER:
		equipment.push_back(new SrvMineDropper(equip, this));
		break;

	case EQUIP_COUNTERMEASURE_DROPPER:
		equipment.push_back(new SrvCounterMeasureDropper(equip, this));
		break;
	}
}

ServerEquip* EqObj::find_server_equip(unsigned short id)
{
	CEquip* equip = ceqobj()->equipManager.FindByID(id);
	for (ServerEquip* server : equipment)
	{
		if (server->equip == equip)
		{
			return server;
		}
	}
	return nullptr;
}

//-----------------------------------------------------------------------------
// What the fuse actions do
//-----------------------------------------------------------------------------

void EqObj::damage_root(float hit_pts, bool relative, DamageList& damage)
{
	if (relative)
	{
		if (hit_pts >= 0.0f)
		{
			damage_hull(hit_pts, damage);
		}
	}
	else if (ceqobj()->get_hit_pts() - hit_pts > 0.0f)
	{
		// As shipped: the hull loses 'hit_pts', not the difference.
		damage_hull(hit_pts, damage);
	}
}

bool EqObj::destroy_group(const char* group, DamageEntry::SubObjFate fate, DamageList& damage)
{
	CArchGroup* archGroup = ceqobj()->archGroupManager.FindByName(group);
	if (archGroup == nullptr)
	{
		return false;
	}
	destroy_collision_group(archGroup, fate, damage, true);
	return true;
}

bool EqObj::damage_group(const char* group, float hit_pts, bool relative, DamageList& damage)
{
	CArchGroup* archGroup = ceqobj()->archGroupManager.FindByName(group);
	if (archGroup == nullptr)
	{
		return false;
	}

	if (relative)
	{
		if (hit_pts >= 0.0f)
		{
			damage_collision_group(archGroup, hit_pts, damage);
		}
	}
	else
	{
		const float loss = archGroup->GetHitPoints() - hit_pts;
		if (loss > 0.0f)
		{
			damage_collision_group(archGroup, loss, damage);
		}
	}
	return true;
}

bool EqObj::destroy_hp_attachment(const char* hardpoint, DamageEntry::SubObjFate fate, DamageList& damage)
{
	CExternalEquip* equip = ceqobj()->equipManager.FindByHardpoint(hardpoint);
	if (equip == nullptr)
	{
		return false;
	}
	destroy_equipment(equip, fate, damage);
	return true;
}

bool EqObj::damage_hp_attachment(const char* hardpoint, float hit_pts, bool relative, DamageList& damage)
{
	CExternalEquip* equip = ceqobj()->equipManager.FindByHardpoint(hardpoint);
	if (equip == nullptr)
	{
		return false;
	}

	if (relative)
	{
		damage_equipment(equip, hit_pts, damage);
	}
	else
	{
		const float loss = equip->GetHitPoints() - hit_pts;
		if (loss > 0.0f)
		{
			damage_equipment(equip, loss, damage);
		}
	}
	return true;
}

bool EqObj::dump_cargo(const char* hardpoint, DamageList& damage)
{
	bool dumped = false;
	CEquipTraverser traverser(EQUIP_CARGO);
	for (CECargo* cargo = static_cast<CECargo*>(ceqobj()->equipManager.Traverse(traverser)); cargo != nullptr;
		cargo = static_cast<CECargo*>(ceqobj()->equipManager.Traverse(traverser)))
	{
		// The cargo in the hold (not in pods).
		if (cargo->GetContainer() != nullptr)
		{
			continue;
		}

		EquipDesc item;
		if (!cargo->GetEquipDesc(item))
		{
			continue;
		}

		const unsigned int inflictor = damage.get_inflictor_owner_player();
		if (CObjectCast<CSolar>(cobj) != nullptr && !LootAllowed(inflictor, cobj))
		{
			continue;
		}

		dumped = true;
		if (hardpoint != nullptr)
		{
			item.set_hardpoint(hardpoint);
		}

		std::vector<LootLaunch> loot;
		if (make_loot(item, loot) != 0)
		{
			starSystem->create_loot(get_id(), LOOT_DROPPED, loot.data(), static_cast<unsigned int>(loot.size()));
		}

		damage.add_damage_entry(cargo->GetID(), 0.0f, DamageEntry::SOF_DESTROYED);
		NoteLootVisit(cobj, damage.get_inflictor_owner_player());
	}
	return dumped;
}

bool EqObj::destroy_shields(DamageList& damage)
{
	CEquipTraverser traverser(EQUIP_SHIELD);
	for (CEquip* shield = ceqobj()->equipManager.Traverse(traverser); shield != nullptr;
		shield = ceqobj()->equipManager.Traverse(traverser))
	{
		damage_shield(shield, -1.0f, damage);
	}
	return true;
}

//-----------------------------------------------------------------------------
// Damage
//-----------------------------------------------------------------------------

void EqObj::process_damage_hit(const DamageHit& hit, DamageList& damage)
{
	GameObject::process_damage_hit(hit, damage);
	if (hit.subObj == SUBOBJ_ID_ROOT)
	{
		return;
	}

	if (SubObjectID::IsArchGroupID(hit.subObj))
	{
		CArchGroup* group = ceqobj()->archGroupManager.FindByID(hit.subObj);
		if (group != nullptr)
		{
			damage_collision_group(group, hit.damage, damage);
		}
	}
	else if (SubObjectID::IsEquipID(hit.subObj))
	{
		CEquip* equip = ceqobj()->equipManager.FindByID(hit.subObj);
		if (equip != nullptr)
		{
			if (equip->GetType() != EQUIP_SHIELD)
			{
				damage_equipment(equip, hit.damage, damage);
			}
			else
			{
				damage_shield(equip, hit.damage, damage);
			}
		}
	}
}

void EqObj::process_munition_impact(const MunitionImpact& impact, DamageList& damage)
{
	CEqObj* eqobj = ceqobj();
	IBehaviorManager* behavior = eqobj->get_behavior_interface();
	if (behavior != nullptr)
	{
		IBehaviorManager::Message message;
		message.type = BEHAVIOR_MSG_MUNITION_HIT;
		message.data = &impact;
		behavior->receive(message);
	}

	if (impact.subObj == SUBOBJ_ID_ROOT || impact.subObj == SUBOBJ_ID_NONE)
	{
		damage_hull(impact.munition->hullDamage, damage);
		damage_energy(impact.munition->energyDamage, damage);
	}
	else if (SubObjectID::IsArchGroupID(impact.subObj))
	{
		CArchGroup* group = eqobj->archGroupManager.FindByID(impact.subObj);
		if (group != nullptr)
		{
			damage_collision_group(group, impact.munition->hullDamage, damage);
			damage_energy(impact.munition->energyDamage, damage);
		}
	}
	else if (SubObjectID::IsEquipID(impact.subObj))
	{
		CEquip* equip = eqobj->equipManager.FindByID(impact.subObj);
		if (equip != nullptr)
		{
			if (equip->GetType() != EQUIP_SHIELD)
			{
				damage_equipment(equip, impact.munition->hullDamage, damage);
				damage_energy(impact.munition->energyDamage, damage);
			}
			else
			{
				munition_hit_shield(static_cast<CEShield*>(equip), impact.munition, damage);
			}
		}
	}
}

void EqObj::munition_hit_shield(CEShield* shield, const Archetype::Munition* munition, DamageList& damage)
{
	const float total = munition->hullDamage * ShieldEquipConsts::HULL_DAMAGE_FACTOR + munition->energyDamage;
	damage_shield(shield, shield->GetWeaponModifier(munition->weaponType) * total, damage);
}

void EqObj::process_explosion_damage(const ExplosionDamageEvent& explosion, DamageList& damage)
{
	// A shield that is up takes it all.
	if (!process_explosion_damage_shield(explosion, damage))
	{
		process_explosion_damage_hull(explosion, damage);
		process_explosion_damage_external(explosion, damage);
		process_explosion_damage_energy(explosion, damage);
	}
}

void EqObj::process_explosion_damage_hull(const ExplosionDamageEvent& explosion, DamageList& damage)
{
	CEqObj* eqobj = ceqobj();

	float radius;
	Vector center;
	eqobj->get_explosion_dmg_bounding_sphere(radius, center);
	const int thirds = ExplosionThirds(*explosion.explosion, explosion.position, center, radius);
	if (thirds != 0)
	{
		const float hull = (thirds / 3.0f) * explosion.explosion->hullDamage;
		damage_hull(eqobj->get_archetype()->explosionResistance * hull, damage);
	}
}

void EqObj::process_explosion_damage_external(const ExplosionDamageEvent& explosion, DamageList& damage)
{
	const CEqObj* eqobj = ceqobj();

	CEquipTraverser traverser(EQUIP_ATTACHED_NO_SHIELD);
	for (const CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr;
		equip = eqobj->equipManager.Traverse(traverser))
	{
		const CAttachedEquip* attached = static_cast<const CAttachedEquip*>(equip);
		float radius;
		Vector center;
		attached->GetRadius(radius);
		attached->GetCenterOfMass(center);
		const int thirds = ExplosionThirds(*explosion.explosion, explosion.position, center, radius);
		if (thirds != 0)
		{
			const float hull = (thirds / 3.0f) * explosion.explosion->hullDamage;
			damage_equipment(attached, attached->AttachedEquipArch()->explosionResistance * hull, damage);
		}
	}

	CArchGrpTraverser groups;
	for (const CArchGroup* group = eqobj->archGroupManager.Traverse(groups); group != nullptr;
		group = eqobj->archGroupManager.Traverse(groups))
	{
		float radius;
		Vector center;
		group->GetRadius(radius);
		group->GetCenterOfMass(center);
		const int thirds = ExplosionThirds(*explosion.explosion, explosion.position, center, radius);
		if (thirds != 0)
		{
			const float hull = (thirds / 3.0f) * explosion.explosion->hullDamage;
			damage_collision_group(group, group->ExplosionResistance() * hull, damage);
		}
	}
}

void EqObj::process_explosion_damage_energy(const ExplosionDamageEvent& explosion, DamageList& damage)
{
	CEqObj* eqobj = ceqobj();
	if (eqobj->get_max_power() < 0.0f || explosion.explosion->energyDamage == 0.0f)
	{
		return;
	}

	Vector center;
	const float radius = eqobj->get_physical_radius_r(center);
	const int thirds = ExplosionThirds(*explosion.explosion, explosion.position, center, radius);
	if (thirds != 0)
	{
		const float resistance = eqobj->get_archetype()->explosionResistance;
		damage_energy((thirds / 3.0f) * explosion.explosion->energyDamage * resistance, damage);
	}
}

bool EqObj::process_explosion_damage_shield(const ExplosionDamageEvent& explosion, DamageList& damage)
{
	bool shielded = false;
	const CEqObj* eqobj = ceqobj();

	CEquipTraverser traverser(EQUIP_SHIELD);
	for (const CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr;
		equip = eqobj->equipManager.Traverse(traverser))
	{
		if (!equip->IsFunctioning())
		{
			continue;
		}
		shielded = true;

		const CAttachedEquip* shield = static_cast<const CAttachedEquip*>(equip);
		float radius;
		Vector center;
		shield->GetRadius(radius);
		shield->GetCenterOfMass(center);
		const int thirds = ExplosionThirds(*explosion.explosion, explosion.position, center, radius);
		if (thirds != 0)
		{
			const float total = (explosion.explosion->hullDamage * ShieldEquipConsts::HULL_DAMAGE_FACTOR +
				explosion.explosion->energyDamage) * (thirds / 3.0f);
			damage_shield(shield, shield->AttachedEquipArch()->explosionResistance * total, damage);
		}
	}
	return shielded;
}

void EqObj::destroy_cargo_pod(const CEquip* pod, DamageEntry::SubObjFate fate, DamageList& damage)
{
	const CECargo* cargo = static_cast<const CECargoPod*>(pod)->GetContents();
	if (cargo != nullptr)
	{
		if (fate == DamageEntry::SOF_LOOT || fate == DamageEntry::SOF_LOOT_SILENT)
		{
			const unsigned int inflictor = damage.get_inflictor_owner_player();
			if (CObjectCast<CSolar>(cobj) == nullptr || LootAllowed(inflictor, cobj))
			{
				EquipDesc item;
				if (fate == DamageEntry::SOF_LOOT)
				{
					EquipLootMessage message;
					message.system = starSystem->get_id();
					message.object = get_id();
					message.inflictor = damage.get_inflictor_id();
					message.cause = damage.get_cause();
					cargo->GetEquipDesc(message.item);
					SendControllerMessage(CONTROLLER_MSG_EQUIPMENT_LOOT, &message);
					item = message.item;
				}
				else
				{
					cargo->GetEquipDesc(item);
				}

				if (item.get_count() > 0 && item.get_status() > 0.0f)
				{
					// The pod floats off with what is left of its contents.
					LootLaunch loot;
					if (make_equipment_loot(pod, loot))
					{
						loot.contentsHitPts = item.get_status() * loot.contents->hitPoints;
						loot.units = item.get_count();
						starSystem->create_loot(get_id(), damage.get_cause() == DC_TRACTOR ? LOOT_JETTISONED : LOOT_DROPPED, &loot, 1);
						NoteLootVisit(cobj, damage.get_inflictor_owner_player());
					}
				}
				else
				{
					fate = DamageEntry::SOF_DEBRIS;
				}
			}
			damage.add_damage_entry(cargo->GetID(), 0.0f, DamageEntry::SOF_DESTROYED);
		}
		else if (fate == DamageEntry::SOF_DEBRIS)
		{
			// As shipped: the contents of a pod that breaks up become loot.
			destroy_equipment(cargo, DamageEntry::SOF_LOOT, damage);
		}
		else
		{
			damage.add_damage_entry(cargo->GetID(), 0.0f, DamageEntry::SOF_DESTROYED);
		}
	}
	damage.add_damage_entry(pod->GetID(), 0.0f, fate);
}

void EqObj::destroy_equipment(const CEquip* equip, DamageEntry::SubObjFate fate, DamageList& damage)
{
	if (equip->IsDestroyed())
	{
		return;
	}

	if (equip->GetType() == EQUIP_CARGO_POD)
	{
		destroy_cargo_pod(equip, fate, damage);
		return;
	}

	if (fate == DamageEntry::SOF_LOOT || fate == DamageEntry::SOF_LOOT_SILENT)
	{
		const unsigned int inflictor = damage.get_inflictor_owner_player();
		if (!equip->IsLootable() || equip->IsDisabled() || (CObjectCast<CSolar>(cobj) != nullptr && !LootAllowed(inflictor, cobj)))
		{
			fate = DamageEntry::SOF_DEBRIS;
		}
		else
		{
			EquipDesc item;
			if (fate == DamageEntry::SOF_LOOT)
			{
				EquipLootMessage message;
				message.system = starSystem->get_id();
				message.object = get_id();
				message.inflictor = damage.get_inflictor_id();
				message.cause = damage.get_cause();
				equip->GetEquipDesc(message.item);
				SendControllerMessage(CONTROLLER_MSG_EQUIPMENT_LOOT, &message);
				item = message.item;
			}
			else
			{
				equip->GetEquipDesc(item);
			}

			if (item.get_count() > 0 && item.get_status() > 0.0f)
			{
				const CAttachedEquip* attached = CAttachedEquip::cast(equip);
				if (attached != nullptr)
				{
					// The piece floats off as it is.
					LootLaunch loot;
					if (make_equipment_loot(attached, loot))
					{
						loot.hitPts = loot.contentsHitPts = item.get_status() * loot.contents->hitPoints;
						starSystem->create_loot(get_id(), damage.get_cause() == DC_TRACTOR ? LOOT_JETTISONED : LOOT_DROPPED, &loot, 1);
					}
				}
				else
				{
					std::vector<LootLaunch> loot;
					if (make_loot(item, loot) != 0)
					{
						starSystem->create_loot(get_id(), LOOT_DROPPED, loot.data(), static_cast<unsigned int>(loot.size()));
					}
				}
				NoteLootVisit(cobj, damage.get_inflictor_owner_player());
			}
			else
			{
				fate = DamageEntry::SOF_DEBRIS;
			}
		}
	}
	damage.add_damage_entry(equip->GetID(), 0.0f, fate);
}

bool EqObj::damage_hull(float damage, DamageList& damage_list)
{
	if (damage > 0.0f)
	{
		damage = PlayerScaled(this, damage);

		CEquip* armor = ceqobj()->equipManager.FindFirst(EQUIP_ARMOR);
		if (armor != nullptr)
		{
			damage /= static_cast<CEArmor*>(armor)->ArmorArch()->hitPtsScale;
		}
	}
	return GameObject::damage_hull(damage, damage_list);
}

bool EqObj::damage_equipment(const CEquip* equip, float damage, DamageList& damage_list)
{
	if (damage == 0.0f || equip->IsDestroyed())
	{
		return false;
	}

	float hitPts = damage_list.get_hit_pts_left(equip->GetID());
	if (hitPts < 0.0f)
	{
		hitPts = equip->GetHitPoints();
	}

	float newHitPts = hitPts;
	if (damage > 0.0f)
	{
		// A player's attached equipment is tougher.
		if (CAttachedEquip::cast(equip) != nullptr && csimple()->GetOwnerPlayer() != 0)
		{
			damage = PlayerScaled(this, damage / PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE);
		}
		newHitPts = hitPts - damage > 0.0f ? hitPts - damage : 0.0f;
	}
	else if (damage < 0.0f)
	{
		newHitPts = 0.0f;
	}

	if (ignores_damage(damage_list))
	{
		const float minRelative = 1.0f - get_max_hit_pts_loss();
		const float maxHitPts = equip->GetMaxHitPoints();
		if ((maxHitPts != 0.0f ? hitPts / maxHitPts : 0.0f) < minRelative)
		{
			newHitPts = hitPts;
		}
		else if (newHitPts / maxHitPts < minRelative)
		{
			newHitPts = maxHitPts * minRelative;
		}
	}

	if (newHitPts == hitPts)
	{
		return false;
	}

	if (newHitPts > 0.0f)
	{
		damage_list.add_damage_entry(equip->GetID(), newHitPts, DamageEntry::SOF_ALIVE);
		return false;
	}

	// Destroyed; the launchers of a multiplayer object that recovers stay
	// (disabled).
	DamageEntry::SubObjFate fate = DamageEntry::SOF_DEBRIS;
	if (!SinglePlayer() && ceqobj()->recovers && CELauncher::cast(equip) != nullptr)
	{
		fate = DamageEntry::SOF_ALIVE;
	}
	destroy_equipment(equip, fate, damage_list);
	return true;
}

bool EqObj::damage_shield(const CEquip* shield, float damage, DamageList& damage_list)
{
	if (damage == 0.0f || shield->IsDestroyed())
	{
		return false;
	}

	float hitPts = damage_list.get_hit_pts_left(shield->GetID());
	if (hitPts < 0.0f)
	{
		hitPts = shield->GetHitPoints();
	}

	float newHitPts = hitPts;
	if (damage > 0.0f)
	{
		damage = PlayerScaled(this, damage);
		newHitPts = hitPts - damage > 0.0f ? hitPts - damage : 0.0f;
	}
	else if (damage < 0.0f)
	{
		newHitPts = 0.0f;
	}

	if (ignores_damage(damage_list))
	{
		const float maxLoss = get_max_hit_pts_loss();
		if (maxLoss > 0.0f)
		{
			const float maxHitPts = shield->GetMaxHitPoints();
			const float newRelative = maxHitPts != 0.0f ? newHitPts / maxHitPts : 0.0f;
			const float relative = maxHitPts != 0.0f ? hitPts / maxHitPts : 0.0f;
			const float minRelative = 1.0f - maxLoss;
			if (newRelative < minRelative)
			{
				newHitPts = relative < minRelative ? hitPts : shield->GetMaxHitPoints() * minRelative;
			}
		}
		else
		{
			newHitPts = hitPts;
		}
	}

	// True if the shield crosses its offline threshold.
	bool crossed = false;
	if (newHitPts != hitPts)
	{
		damage_list.add_damage_entry(shield->GetID(), newHitPts, DamageEntry::SOF_ALIVE);

		const float maxHitPts = shield->GetMaxHitPoints();
		const float newRelative = maxHitPts != 0.0f ? newHitPts / maxHitPts : 0.0f;
		const float threshold = static_cast<const CEShield*>(shield)->offlineThreshold;
		if (shield->GetRelativeHealth() > threshold)
		{
			crossed = newRelative < threshold;
		}
		else
		{
			crossed = newRelative > threshold;
		}
	}
	return crossed;
}

void EqObj::destroy_collision_group(const CArchGroup* group, DamageEntry::SubObjFate fate, DamageList& damage, bool contents)
{
	// Not a group that is gone already, or destroyed with the same fate.
	if (group->state == 2 || group->state == 3 || (group->GetHitPoints() <= 0.0f && group->fate == fate))
	{
		return;
	}

	if (group->DestroysParent())
	{
		damage.set_destroyed(true);
		return;
	}

	damage_linked_equipment(group, damage);
	if (contents)
	{
		destroy_group_contents(group, damage);
	}
	damage.add_damage_entry(group->GetID(), 0.0f, fate);
}

bool EqObj::damage_collision_group(const CArchGroup* group, float damage, DamageList& damage_list)
{
	if (damage == 0.0f || group->state == 2 || group->state == 3 || group->GetHitPoints() <= 0.0f)
	{
		return false;
	}

	float hitPts = damage_list.get_hit_pts_left(group->GetID());
	if (hitPts < 0.0f)
	{
		hitPts = group->GetHitPoints();
	}

	float newHitPts = hitPts;
	if (damage > 0.0f)
	{
		float scaled = damage;
		CEquip* armor = ceqobj()->equipManager.FindFirst(EQUIP_ARMOR);
		if (armor != nullptr)
		{
			scaled = damage / static_cast<CEArmor*>(armor)->ArmorArch()->hitPtsScale;
		}

		if (csimple()->GetOwnerPlayer() != 0)
		{
			scaled = PlayerScaled(this, scaled / PLAYER_COLLISION_GROUP_HIT_PTS_SCALE);
		}
		newHitPts = hitPts - scaled > 0.0f ? hitPts - scaled : 0.0f;
	}
	else if (damage < 0.0f)
	{
		newHitPts = 0.0f;
	}

	if (ignores_damage(damage_list))
	{
		const float minRelative = 1.0f - get_max_hit_pts_loss();
		const float maxHitPts = group->GetMaxHitPoints();
		if ((maxHitPts != 0.0f ? hitPts / maxHitPts : 0.0f) < minRelative)
		{
			newHitPts = hitPts;
		}
		else if ((maxHitPts != 0.0f ? newHitPts / maxHitPts : 0.0f) < minRelative)
		{
			newHitPts = maxHitPts * minRelative;
		}
	}

	bool destroyed = false;
	if (newHitPts != hitPts)
	{
		// While a death fuse burns, combat does not break the groups off.
		const bool burning = is_fuse_burning() && damage_list.get_cause() < DC_NON_COMBAT;
		if (newHitPts <= 0.0f && !burning)
		{
			destroy_collision_group(group, DamageEntry::SOF_DEBRIS, damage_list, true);
			destroyed = true;
		}
		else
		{
			damage_list.add_damage_entry(group->GetID(), newHitPts, DamageEntry::SOF_ALIVE);
			destroyed = newHitPts <= 0.0f;
		}
	}

	// A group that stands for the hull passes the (unscaled) damage on.
	return (group->IsRootHealthProxy() && damage_hull(damage, damage_list)) || destroyed;
}

void EqObj::damage_linked_equipment(const CArchGroup* group, DamageList& damage)
{
	const unsigned int type = group->LinkedEquipmentType();
	if (type == 0)
	{
		return;
	}

	if (type == EQUIP_SHIELD)
	{
		SERVER_ERROR("%s", "Implement me!  Linked shield damage!");
		return;
	}

	const CEqObj* eqobj = ceqobj();
	CEquipTraverser traverser(type);
	for (const CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr;
		equip = eqobj->equipManager.Traverse(traverser))
	{
		damage_equipment(equip, group->LinkedEquipmentDamage() * equip->GetMaxHitPoints(), damage);
	}
}

void EqObj::destroy_group_contents(const CArchGroup* group, DamageList& damage)
{
	const CEqObj* eqobj = ceqobj();

	// The equipment mounted on the group (but lights and effects).
	CEquipTraverser traverser(EQUIP_GROUP_CONTENTS);
	for (const CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr;
		equip = eqobj->equipManager.Traverse(traverser))
	{
		if (group->IsInstInGroup(static_cast<const CExternalEquip*>(equip)->GetParentConnector(false)))
		{
			const unsigned int type = equip->GetType();
			if (type != EQUIP_LIGHT && type != EQUIP_ATTACHED_FX)
			{
				destroy_equipment(equip, DamageEntry::SOF_DESTROYED, damage);
			}
		}
	}

	// The groups that hang on it.
	CArchGrpTraverser groups;
	for (const CArchGroup* other = eqobj->archGroupManager.Traverse(groups); other != nullptr;
		other = eqobj->archGroupManager.Traverse(groups))
	{
		if (group->GetID() != other->GetID() && group->IsInstInGroup(other->GetRootIndex()))
		{
			destroy_collision_group(other, DamageEntry::SOF_DESTROYED, damage, false);
		}
	}
}

bool EqObj::damage_energy(float damage, DamageList& damage_list)
{
	if (damage == 0.0f)
	{
		return false;
	}

	CEqObj* eqobj = ceqobj();
	if (eqobj->get_max_power() <= 0.0f)
	{
		return false;
	}

	float power = damage_list.get_hit_pts_left(SUBOBJ_ID_POWER);
	if (power < 0.0f)
	{
		power = eqobj->get_power();
	}

	float newPower = power;
	if (damage > 0.0f)
	{
		damage = PlayerScaled(this, damage);
		newPower = power - damage > 0.0f ? power - damage : 0.0f;
	}
	else if (damage < 0.0f)
	{
		newPower = 0.0f;
	}

	if (ignores_damage(damage_list))
	{
		const float maxPower = eqobj->get_max_power();
		const float minRelative = 1.0f - get_max_hit_pts_loss();
		const float scale = 1.0f / maxPower;
		if (power * scale < minRelative)
		{
			newPower = power;
		}
		else if (newPower * scale < minRelative)
		{
			newPower = minRelative * maxPower;
		}
	}

	if (newPower == power)
	{
		return false;
	}
	damage_list.add_damage_entry(SUBOBJ_ID_POWER, newPower, DamageEntry::SOF_ALIVE);
	return newPower <= 0.0f;
}

void EqObj::limit_damage(DamageList& damage, float relative_health)
{
	GameObject::limit_damage(damage, relative_health);

	CEquipTraverser traverser(-1, true);
	for (CEquip* equip = ceqobj()->equipManager.Traverse(traverser); equip != nullptr;
		equip = ceqobj()->equipManager.Traverse(traverser))
	{
		if (equip->IsDestroyed())
		{
			damage.add_damage_entry(equip->GetID(), 0.0f, DamageEntry::SOF_DISAPPEAR);
		}
		else if (equip->GetRelativeHealth() < relative_health)
		{
			damage.add_damage_entry(equip->GetID(), equip->GetHitPoints(), DamageEntry::SOF_ALIVE);
		}
	}

	CArchGrpTraverser groups;
	for (CArchGroup* group = ceqobj()->archGroupManager.Traverse(groups); group != nullptr;
		group = ceqobj()->archGroupManager.Traverse(groups))
	{
		if (group->GetRelativeHealth() < relative_health)
		{
			damage.add_damage_entry(group->GetID(), group->GetHitPoints(), DamageEntry::SOF_ALIVE);
		}
	}
}

void EqObj::apply_damage_list(DamageList& damage)
{
	if (in_damage_callback())
	{
		SERVER_ERROR("ID(0x%X) Arch(%s): Tried to apply damage of type %s within another damage callback.", get_id(),
			cobj->get_archetype()->archID.get_string(), DamageList::DmgCauseToString(damage.get_cause()));
	}

	set_damage_callback(true);

	if (ceqobj()->get_relative_health() > 0.0)
	{
		lastDamageTime = Timing::read();
	}

	if (!damage.damageEntries.empty())
	{
		for (DamageEntry& entry : damage.damageEntries)
		{
			if (entry.subObj == SUBOBJ_ID_ROOT)
			{
				apply_hull_damage(damage, entry);
			}
			else if (entry.subObj == SUBOBJ_ID_POWER)
			{
				apply_energy_damage(damage, entry);
			}
			else if (SubObjectID::IsArchGroupID(entry.subObj))
			{
				apply_group_damage(damage, entry);
			}
			else if (SubObjectID::IsEquipID(entry.subObj))
			{
				apply_equipment_damage(damage, entry);
			}
		}

		// A multiplayer server breaks the destroyed parts off itself (in
		// single player the client does).
		if (!SinglePlayer())
		{
			CEqObj* eqobj = ceqobj();
			eqobj->destroy_sub_objs(damage, false);
			eqobj->equipManager.CleanUp();
		}

		starSystem->damage_applied(this, damage);
	}

	// An object that recovers is not destroyed.
	if (damage.is_destroyed() && !ignores_damage(damage) && (!is_fuse_burning() || damage.get_cause() >= DC_NON_COMBAT) &&
		!is_dead() && !ceqobj()->recovers)
	{
		object_destroyed(FUSE, damage.get_inflictor_id());
	}

	set_damage_callback(false);
}

void EqObj::apply_hull_damage(const DamageList& damage, const DamageEntry& entry)
{
	CEqObj* eqobj = ceqobj();

	DamageMessage message;
	message.system = starSystem->get_id();
	message.inflictor = damage.get_inflictor_id();
	message.object = get_id();
	message.cause = damage.get_cause();
	message.damage = eqobj->get_hit_pts() - entry.health;
	message.relativeDamage = message.damage / eqobj->eqobjarch()->hitPoints;
	message.relativeHealth = entry.health / eqobj->eqobjarch()->hitPoints;
	SendDamage(eqobj, message);

	if (eqobj->get_hit_pts() != entry.health)
	{
		const unsigned int inflictor = damage.get_inflictor_id();
		BurnFuses(eqobj->eqobjarch()->fuseIgnitions, eqobj->get_hit_pts(), entry.health,
			[&](const Archetype::FuseIgnition& fuse) { light_fuse(inflictor, fuse.fuse, SUBOBJ_ID_ROOT, fuse.fuseT, -1.0f); },
			[&](const Archetype::FuseIgnition& fuse) { unlight_fuse(fuse.fuse, SUBOBJ_ID_ROOT, fuse.fuseT); });
	}

	GameObject::apply_damage_entry(entry);
}

void EqObj::apply_equipment_damage(const DamageList& damage, const DamageEntry& entry)
{
	CEqObj* eqobj = ceqobj();
	CEquip* equip = eqobj->equipManager.FindByID(entry.subObj);
	if (equip == nullptr || equip->IsDestroyed())
	{
		return;
	}

	// A launcher notes when it was hit (it recovers from that time on).
	if (equip->GetRelativeHealth() > 0.0 && CELauncher::cast(equip) != nullptr)
	{
		SrvLauncher* launcher = static_cast<SrvLauncher*>(find_server_equip(entry.subObj));
		if (launcher != nullptr)
		{
			launcher->lastDamage = Timing::read();
		}
	}

	DamageMessage message;
	message.system = starSystem->get_id();
	message.inflictor = damage.get_inflictor_id();
	message.object = get_id();
	message.cause = damage.get_cause();
	message.equipType = equip->GetType();
	message.damage = equip->GetHitPoints() - entry.health;
	const float maxHitPts = equip->GetMaxHitPoints();
	message.relativeDamage = maxHitPts != 0.0f ? message.damage / maxHitPts : 0.0f;
	message.relativeHealth = maxHitPts != 0.0f ? entry.health / maxHitPts : 0.0f;
	SendDamage(eqobj, message);

	if (damage.get_cause() == DC_SHIELD_BATTERY)
	{
		static_cast<CEShield*>(equip)->ShieldBatteryBoost(entry.health);
	}
	else if (equip->GetType() == EQUIP_CARGO && static_cast<CECargo*>(equip)->GetCount() > 1 && entry.health == 0.0f)
	{
		// A stack loses one unit.
		static_cast<CECargo*>(equip)->RemoveFromStack(1);
	}
	else
	{
		equip->SetHitPoints(entry.health);
	}
}

void EqObj::apply_group_damage(const DamageList& damage, DamageEntry& entry)
{
	CEqObj* eqobj = ceqobj();
	CArchGroup* group = eqobj->archGroupManager.FindByID(entry.subObj);
	if (entry.fate != DamageEntry::SOF_ALIVE)
	{
		// A group breaking off ends the dockings of the object.
		dockings.clear();
		if (entry.fate == DamageEntry::SOF_LOOT)
		{
			SERVER_WARNING("%s", "Persistent CArchGroups not supported.");
		}
	}

	DamageMessage message;
	message.system = starSystem->get_id();
	message.inflictor = damage.get_inflictor_id();
	message.object = get_id();
	message.groupType = group->GetCollisionGroupType();
	message.cause = damage.get_cause();
	message.damage = group->GetHitPoints() - entry.health;
	const float maxHitPts = group->GetMaxHitPoints();
	message.relativeDamage = maxHitPts != 0.0f ? message.damage / maxHitPts : 0.0f;
	message.relativeHealth = maxHitPts != 0.0f ? entry.health / maxHitPts : 0.0f;
	SendDamage(eqobj, message);

	if (group->GetHitPoints() != entry.health)
	{
		const unsigned int inflictor = damage.get_inflictor_id();
		const unsigned short id = group->GetID();
		BurnFuses(group->FuseIgnitions(), group->GetHitPoints(), entry.health,
			[&](const Archetype::FuseIgnition& fuse) { light_fuse(inflictor, fuse.fuse, id, fuse.fuseT, -1.0f); },
			[&](const Archetype::FuseIgnition& fuse) { unlight_fuse(fuse.fuse, id, fuse.fuseT); });
	}

	// While a death fuse burns, combat does not break the group off.
	if (is_fuse_burning() && damage.get_cause() < DC_NON_COMBAT)
	{
		entry.fate = DamageEntry::SOF_ALIVE;
	}

	group->SetHitPoints(entry.health);
}

void EqObj::apply_energy_damage(const DamageList& damage, const DamageEntry& entry)
{
	CEqObj* eqobj = ceqobj();

	DamageMessage message;
	message.system = starSystem->get_id();
	message.inflictor = damage.get_inflictor_id();
	message.object = get_id();
	message.equipType = EQUIP_POWER;
	message.cause = damage.get_cause();
	message.damage = eqobj->get_power() - entry.health;
	message.relativeDamage = message.damage / eqobj->get_max_power();
	message.relativeHealth = entry.health / eqobj->get_max_power();
	SendDamage(eqobj, message);

	eqobj->set_power(entry.health);
}

//-----------------------------------------------------------------------------
// Loot
//-----------------------------------------------------------------------------

int EqObj::make_loot(const EquipDesc& item, std::vector<LootLaunch>& loot)
{
	Archetype::Equipment* equipment = Archetype::GetEquipment(item.get_arch_id());
	if (equipment == nullptr)
	{
		return 0;
	}

	LootLaunch launch;
	launch.contents = equipment;
	launch.contentsHitPts = item.get_status() * launch.contents->hitPoints;
	launch.crate = equipment->get_loot_appearance();
	launch.hitPts = launch.crate->hitPoints;
	launch.temporary = item.get_temporary();
	launch.orientation = get_orientation();
	launch.position = get_position();

	// Equipment on a hardpoint starts there (cargo: at its pod).
	if (!item.is_internal())
	{
		CEquip* equip = ceqobj()->equipManager.FindByID(item.get_id());
		const CExternalEquip* external = nullptr;
		if (equip != nullptr)
		{
			external = equip->GetType() == EQUIP_CARGO ? static_cast<const CExternalEquip*>(
				static_cast<CECargo*>(equip)->GetContainer()) : CExternalEquip::cast(equip);
		}

		if (external != nullptr)
		{
			external->GetCenterOfMass(launch.position);
		}
		else
		{
			HardpointPosition(get_index(), item.get_hardpoint(), &launch.position, nullptr);
		}
	}

	// One loot object per container's worth of units (at most six unless the
	// item is temporary), thrown off at random.
	CFLIDMaker* ids = CFLIDMaker::GetInstance();
	int count = 0;
	int units = item.get_count();
	const unsigned int perLoot = equipment->unitsPerContainer;
	while (units > 0)
	{
		if (!item.get_temporary() && count >= MAX_LOOT_PER_ITEM)
		{
			break;
		}

		launch.id = ids->AllocateObjectID();
		launch.units = static_cast<unsigned int>(units) <= perLoot ? units : perLoot;

		launch.velocity = get_velocity();
		const double speed = RandomFraction();
		launch.velocity += random_on_unit_sphere() * static_cast<float>(speed + speed) * LOOT_LAUNCH_SPEED;

		const Vector spinI = launch.orientation.get_i() * static_cast<float>(RandomFraction() * 0.8 - 0.4);
		launch.angularVelocity = launch.orientation.get_k() * static_cast<float>(RandomFraction() * 0.8 - 0.4) + spinI;

		loot.push_back(launch);
		count++;
		units -= launch.units;
	}
	return count;
}

bool EqObj::make_equipment_loot(const CEquip* equip, LootLaunch& loot)
{
	const CAttachedEquip* attached = static_cast<const CAttachedEquip*>(equip);

	loot.id = CFLIDMaker::GetInstance()->AllocateObjectID();
	loot.crate = const_cast<Archetype::Equipment*>(equip->EquipArch());
	loot.hitPts = equip->GetHitPoints();
	if (equip->GetType() == EQUIP_CARGO_POD)
	{
		const CECargo* cargo = CECargoPod::cast(equip)->GetContents();
		loot.contents = const_cast<Archetype::Equipment*>(cargo->EquipArch());
		loot.contentsHitPts = cargo->GetHitPoints();
		loot.units = cargo->GetCount();
	}
	else
	{
		loot.contentsHitPts = loot.hitPts;
		loot.contents = loot.crate;
		loot.units = 1;
	}

	// From where the piece is, blown off by the explosive impulse of its
	// mount.
	attached->GetCenterOfMass(loot.position);
	const INSTANCE_INDEX index = attached->GetRootIndex();
	loot.position = DALib::Engine->get_position(index);
	loot.orientation = DALib::Engine->get_orientation(index);

	Vector linear;
	Vector impulse;
	Vector angular;
	ComputeExplosiveImpulses(index, linear, impulse, angular);
	impulse *= attached->AttachedEquipArch()->childImpulse / attached->AttachedEquipArch()->mass;
	impulse *= static_cast<float>(RandomFraction() * 0.5 + 0.75);

	attached->GetVelocity(loot.velocity);
	loot.velocity += impulse;

	// A random spin of 2 to 5 radians a second.
	loot.angularVelocity = Vector(RandomFraction(), RandomFraction(), RandomFraction());
	loot.angularVelocity *= static_cast<float>((RandomFraction() * 3.0 + 2.0) / loot.angularVelocity.magnitude());
	loot.temporary = equip->IsTemporary();
	return true;
}

//-----------------------------------------------------------------------------
// Fuses
//-----------------------------------------------------------------------------

bool EqObj::light_fuse(unsigned int inflictor, const ID_String& fuse, unsigned short sub_obj, float fuse_t, float lifetime)
{
	bool lit = false;
	bool burning = false;

	// A fuse that burns already is lit again at the new point.
	for (ServerFuse& lighted : fuses)
	{
		if (lighted.Name().id == fuse.id)
		{
			lit = true;
			burning = lighted.IgniteAt(inflictor, sub_obj, fuse_t);
			lifetime = -1.0f;
			break;
		}
	}

	if (!lit)
	{
		const ServerFuseDB::FuseMap& known = ServerFuseDB::GetFuses();
		auto found = known.find(fuse.id);
		// (The shipped code read the end of the map for an unknown fuse.)
		ServerFuse* original = found != known.end() ? found->second : nullptr;
		if (original == nullptr)
		{
			SERVER_WARNING("Fuse(%s) not found in FuseDB. Aborting.", fuse.get_string());
		}
		else
		{
			lit = true;
			burning = true;
			fuses.emplace_back(*original);

			ServerFuse& added = fuses.back();
			added.SetOwner(this);
			added.RandomizeActions();
			if (!dying && added.DestroysRoot())
			{
				// A death fuse: a controller may make it burn longer.
				dying = true;

				DeathFuseMessage message;
				message.system = starSystem->get_id();
				message.object = get_id();
				get_type(message.type);
				message.time = 0.0f;
				SendControllerMessage(CONTROLLER_MSG_DEATH_FUSE, &message);

				if (added.Lifetime() < message.time)
				{
					lifetime = message.time;
					added.OverrideLifetime(message.time);
				}
			}
			else if (lifetime != -1.0f)
			{
				added.OverrideLifetime(lifetime);
			}

			added.IgniteAt(inflictor, sub_obj, fuse_t);
		}
	}

	if (starSystem != nullptr && burning)
	{
		FLPACKET_BURNFUSE info;
		info.unknown00 = inflictor;
		info.unknown04 = get_id();
		info.unknown08 = fuse.id;
		info.unknown0C = sub_obj;
		info.unknown10 = fuse_t;
		info.unknown14 = lifetime;
		info.unknown18 = 1;
		starSystem->burn_fuse(info);
	}
	return lit;
}

bool EqObj::unlight_fuse(const ID_String& fuse, unsigned short sub_obj, float fuse_t)
{
	for (ServerFuse& lighted : fuses)
	{
		if (lighted.Name().id == fuse.id)
		{
			if (lighted.UnBurn(sub_obj, fuse_t) && starSystem != nullptr)
			{
				FLPACKET_BURNFUSE info;
				info.unknown04 = get_id();
				info.unknown08 = fuse.id;
				info.unknown0C = sub_obj;
				info.unknown10 = fuse_t;
				info.unknown18 = 0;
				starSystem->burn_fuse(info);
			}
			return true;
		}
	}
	return false;
}

bool EqObj::is_fuse_burning() const
{
	for (const ServerFuse& fuse : fuses)
	{
		if (fuse.IsDeathFuse() && !fuse.IsSpent())
		{
			return true;
		}
	}
	return false;
}

void EqObj::decay_cargo(float delta)
{
	CEqObj* eqobj = ceqobj();

	// Not a solar's, nor while the owner trades.
	if (CObjectCast<CSolar>(eqobj) != nullptr || !eqobj->equipManager.HasDecayingCargo())
	{
		return;
	}
	const unsigned int owner = csimple()->GetOwnerPlayer();
	if (Players.is_valid(owner) && Players[owner].tradeOffer != nullptr)
	{
		return;
	}

	DamageList damage;
	damage.set_cause(DC_DECAY);

	CEquipTraverser traverser(EQUIP_CARGO);
	for (CECargo* cargo = static_cast<CECargo*>(eqobj->equipManager.Traverse(traverser)); cargo != nullptr;
		cargo = static_cast<CECargo*>(eqobj->equipManager.Traverse(traverser)))
	{
		if (cargo->GetCount() == 0)
		{
			continue;
		}

		const float loss = cargo->GetDecayDamagePerSecond() * delta;
		if (loss > 0.0f)
		{
			const float hitPts = cargo->GetHitPoints() - loss > 0.0f ? cargo->GetHitPoints() - loss : 0.0f;
			const DamageEntry::SubObjFate fate = hitPts == 0.0f && cargo->GetCount() == 1 ? DamageEntry::SOF_DESTROYED :
				DamageEntry::SOF_ALIVE;
			damage.add_damage_entry(cargo->GetID(), hitPts, fate);
		}
	}

	if (!damage.damageEntries.empty())
	{
		apply_damage_list(damage);
	}
}
