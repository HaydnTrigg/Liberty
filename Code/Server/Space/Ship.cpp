#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include <Common/Archetype.h>
#include <Common/CArchGroup.h>
#include <Common/CArchGrpTraverser.h>
#include <Common/CECargo.h>
#include <Common/CECargoPod.h>
#include <Common/CEEngine.h>
#include <Common/CEquipTraverser.h>
#include <Common/CFLIDMaker.h>
#include <Common/IBehaviorManager.h>
#include <Common/Universe.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/ProjectileLaunch.h"
#include "Space/Ship.h"
#include "Space/SpaceDefs.h"

/*
 * Ship.cpp
 *
 * The server's object of a ship: its IObjAffect side (to the CShip, told to
 * the observers and the controllers), the jettisoned cargo, the damage of
 * zones, the ids of new equipment and the time after a jump.
 */

namespace
{
	// The zone damage starts this long after the ship came into space, and
	// is applied once it is a hundredth of the hit points.
	const float ZONE_DAMAGE_DELAY = 1.0f;
	const float ZONE_DAMAGE_MINIMUM = 0.01f;

	// Tells the AI of the followers that are no players that their leader dies.
	void TellFollowers(const std::vector<Watcher<IObjRW>>& followers, unsigned int leader)
	{
		for (const Watcher<IObjRW>& watcher : followers)
		{
			IObjRW* follower = watcher.get();
			if (follower == nullptr || follower->is_player())
			{
				continue;
			}

			IBehaviorManager* behavior = CObjectCast<CShip>(const_cast<CObject*>(follower->cobject()))->get_behavior_interface();
			if (behavior != nullptr)
			{
				IBehaviorManager::Message message;
				message.type = BEHAVIOR_MSG_DYING;
				message.data = &leader;
				behavior->receive(message);
			}
		}
	}
}

Ship::Ship() : jumpGate(0), jumpTimer(0.0f), requestPending(false), requestCallback(nullptr), jettisonTimer(0.0f),
	openBays(0), data(nullptr), launchInvulnerable(false), pendingZoneDamage(0.0f), zoneTime(0.0f)
{
}

Ship::~Ship()
{
	RemoveJumpedShip(this);
	kill();
}

bool Ship::instantiate_cobject(Archetype::Root* archetype)
{
	cobj = CObject::Alloc(CObject::CSHIP_OBJECT);
	archetype->create_instance(cobj);
	DALib::Engine->update_instance(cobj->index, 0, 0.0f);
	advise(true);
	cobj->open(archetype);
	return cobj != nullptr;
}

bool Ship::set_cobject(const unsigned int& id)
{
	cobj = CObject::Find(id, CObject::CSHIP_OBJECT);
	advise(true);
	return cobj != nullptr;
}

void Ship::init_equip_ids(const SubObjectID::EquipIdMaker& maker, const void* ship_data)
{
	init_equipment();
	equipIdMaker = maker;
	data = ship_data;
}

void Ship::set_launch_invulnerable()
{
	if (launchInvulnerable)
	{
		return;
	}
	launchInvulnerable = true;

	Invulnerability invulnerability;
	invulnerability.id = INVULNERABLE_LAUNCH;
	invulnerability.invulnerable = true;
	invulnerability.playerProof = true;
	invulnerability.maxHitPtsLoss = 0.0f;
	set_invulnerability(invulnerability);
}

void Ship::update_zone_damage(float delta)
{
	if (is_invulnerable())
	{
		return;
	}

	CShip* ship = cship();
	if (ship->currentDamageZone != nullptr)
	{
		const float damage = ship->currentDamageZone->get_damage();
		if (damage > 0.0f)
		{
			pendingZoneDamage += damage * ship->zoneDamageScale * delta;
		}
	}

	zoneTime += delta;
	if (pendingZoneDamage != 0.0f && zoneTime > ZONE_DAMAGE_DELAY)
	{
		const float fraction = pendingZoneDamage / ship->get_total_max_hit_pts();
		if (fraction > ZONE_DAMAGE_MINIMUM)
		{
			DamageList damage;
			damage.set_cause(DC_SUICIDE);
			damage_relative(fraction, damage);
			apply_damage_list(damage);
			pendingZoneDamage = 0.0f;
		}
	}
}

bool Ship::damage_relative(float fraction, DamageList& damage)
{
	CShip* ship = cship();
	if (fraction > 1.0f)
	{
		damage_hull(ceqobj()->get_hit_pts(), damage);
		damage.set_destroyed(true);
		return true;
	}

	bool destroyed = damage_hull(ship->get_max_hit_pts() * fraction, damage);

	if (!damage.is_destroyed())
	{
		CEquipTraverser traverser(EQUIP_ATTACHED_NO_SHIELD);
		for (CEquip* equip = ship->equipManager.Traverse(traverser); equip != nullptr; equip = ship->equipManager.Traverse(traverser))
		{
			if (damage_equipment(equip, equip->GetMaxHitPoints() * fraction, damage))
			{
				destroyed = true;
			}
		}
	}

	if (!damage.is_destroyed())
	{
		CArchGrpTraverser traverser;
		for (CArchGroup* group = ship->archGroupManager.Traverse(traverser); group != nullptr;
			group = ship->archGroupManager.Traverse(traverser))
		{
			if (damage_collision_group(group, group->GetMaxHitPoints() * fraction, damage))
			{
				destroyed = true;
			}
		}
	}
	return destroyed;
}

bool Ship::update(float delta)
{
	if (!EqObj::update(delta))
	{
		return false;
	}

	if (jumpGate == 0)
	{
		// An AI ship flies itself; a multiplayer server follows a player's
		// (single player: the client updates it).
		if (csimple()->GetOwnerPlayer() == 0)
		{
			cobj->update(delta, CObject::NO_SCANNER);
		}
		else if (!SinglePlayer())
		{
			cobj->update(delta, CObject::UPDATE_DUMB);
		}

		update_jettison(delta);
		update_zone_damage(delta);
		return true;
	}

	// The ship went into a jump gate or hole: it is through once the client
	// cleared it (single player), or after a while with its collisions off
	// (an AI ship of a multiplayer server).
	if (SinglePlayer())
	{
		if (cship()->launchClear)
		{
			AddJumpedShip(this);
			jumpGate = 0;
		}
	}
	else if (!cship()->player)
	{
		jumpTimer -= delta;
		if (jumpTimer <= 0.0f)
		{
			cobj->enable_collisions_r(true);
			AddJumpedShip(this);
			jumpTimer = 0.0f;
			jumpGate = 0;
		}
	}
	return true;
}

void Ship::update_jettison(float delta)
{
	if (jettisoned.empty())
	{
		// All out: the bay closes when the last item is clear.
		if (jettisonTimer != 0.0f)
		{
			jettisonTimer -= delta;
			if (jettisonTimer <= 0.0f)
			{
				for (; openBays > 0; openBays--)
				{
					cship()->close_bay();
				}
				jettisonTimer = 0.0f;
			}
		}
		return;
	}

	if (jettisonTimer != 0.0f)
	{
		jettisonTimer -= delta;
		if (jettisonTimer <= 0.0f)
		{
			jettisonTimer = 0.0f;
		}
	}

	// The next item leaves when the last one is clear and the bay is open.
	if (jettisonTimer != 0.0f || cship()->bayState != 2)
	{
		return;
	}

	EquipDesc& item = jettisoned.front();

	LootLaunch loot;
	loot.id = CFLIDMaker::GetInstance()->AllocateObjectID();
	loot.contents = Archetype::GetEquipment(item.get_arch_id());
	loot.contentsHitPts = item.get_status() * loot.contents->hitPoints;
	loot.crate = loot.contents->get_loot_appearance();
	if (loot.crate->get_id() != loot.contents->get_id())
	{
		loot.hitPts = loot.crate->hitPoints;
	}
	else
	{
		loot.hitPts = loot.contentsHitPts;
	}

	const int count = item.get_count();
	loot.units = count;
	get_jettison_launch(loot.position, loot.orientation, loot.velocity);

	const Vector spinI = loot.orientation.get_i() * static_cast<float>(RandomFraction() * 0.8 - 0.4);
	loot.angularVelocity = loot.orientation.get_k() * static_cast<float>(RandomFraction() * 0.8 - 0.4) + spinI;

	starSystem->create_loot(get_id(), LOOT_JETTISONED, &loot, 1);
	item.set_count(count - loot.units);
	if (item.get_count() == 0)
	{
		openBays++;
		jettisoned.pop_front();
	}
	jettisonTimer = CShip::JETTISON_CLEARANCE_TIME;
}

void Ship::get_jettison_launch(Vector& position, Matrix& orientation, Vector& velocity)
{
	// Out of the bay (from the bay's surface towards its outside), or out of
	// the bottom of a ship without one.
	const Archetype::Ship* archetype = static_cast<const Archetype::Ship*>(cobj->archetype);
	INSTANCE_INDEX surface;
	INSTANCE_INDEX external;
	if (FindHardpoint(get_index(), archetype->hpBaySurface, surface) && FindHardpoint(get_index(), archetype->hpBayExternal, external))
	{
		HardpointPosition(surface, archetype->hpBaySurface, &position, &orientation);
		Vector outside;
		HardpointPosition(external, archetype->hpBayExternal, &outside, nullptr);
		velocity = outside - position;
	}
	else
	{
		position = cobj->get_position();
		orientation = cobj->get_orientation();
		velocity = -orientation.get_j();
	}

	velocity.resize(static_cast<float>((RandomFraction() * 0.5 + 0.75) * JETTISONED_CARGO_VELOCITY));
	velocity += get_velocity();
}

void Ship::apply_damage_list(DamageList& damage)
{
	// A cruise disruptor ends an AI ship's cruise.
	if (damage.get_cause() == DC_CRUISE_DISRUPTOR && csimple()->GetOwnerPlayer() == 0)
	{
		toggle_cruise(false, true, 0);
	}

	EqObj::apply_damage_list(damage);
}

void Ship::connect(StarSystem* system, const PhySys::CreateParms* parms)
{
	EqObj::connect(system, parms);
	jumpGate = 0;
}

bool Ship::light_fuse(unsigned int inflictor, const ID_String& fuse, unsigned short sub_obj, float fuse_t, float lifetime)
{
	const bool lit = EqObj::light_fuse(inflictor, fuse, sub_obj, fuse_t, lifetime);
	if (lit && fuse.id == DEATH_COMM_FUSE.id)
	{
		CShip* ship = cship();
		TellFollowers(ship->formationFollowers, get_id());
		TellFollowers(ship->followers, get_id());
	}
	return lit;
}

unsigned short Ship::allocate_equip_id()
{
	if (csimple()->GetOwnerPlayer() == 0)
	{
		return equipIdMaker.CreateEquipID();
	}

	SERVER_ERROR("%s", "Ship::allocate_equip_id (): Player tried to allocate id!");
	return SUBOBJ_ID_NONE;
}

void Ship::get_loot(EquipDescVector& loot)
{
	EqObj::get_loot(loot);
	for (const EquipDesc& item : jettisoned)
	{
		loot.equip.push_back(item);
	}
}

void Ship::request_response(unsigned int type, unsigned int response, unsigned int param)
{
	if (requestCallback != nullptr)
	{
		if (!requestCallback->response(type, response, param))
		{
			requestCallback = nullptr;
			requestPending = false;
		}
		return;
	}

	// A player's request: the client gets the answer. A dock request that is
	// queued (3) stays pending.
	const unsigned int client = csimple()->GetOwnerPlayer();
	pClient->Send_FLPACKET_SERVER_REQUEST_RETURNED(client, get_id(), type, response, param);
	requestPending = type == REQUEST_DOCK && response == 3;
}

//-----------------------------------------------------------------------------
// IObjAffect
//-----------------------------------------------------------------------------

int Ship::set_throttle(float throttle)
{
	cship()->set_throttle(throttle);
	return 0;
}

int Ship::set_axis_throttle(const Vector& throttle)
{
	cship()->steering.SetAxisThrottle(throttle);
	return 0;
}

int Ship::set_nudge_vec(const Vector& nudge)
{
	cship()->set_nudge_vec(nudge);
	return 0;
}

int Ship::set_strafe_dir(StrafeDir direction)
{
	if (cship()->get_strafe_dir() != direction)
	{
		// Strafing needs the engine on.
		CEquipTraverser tr(EQUIP_ENGINE);
		while (auto engine = CEEngine::cast(cship()->equipManager.Traverse(tr)))
		{
			if (!engine->IsActive())
			{
				toggle_item(engine->GetID(), true, 0);
			}
		}
		cship()->set_strafe_dir(direction);
	}
	return 0;
}

int Ship::instant_dock(unsigned int base)
{
	// The client reports the launch complete: the launch invulnerability ends.
	if (launchInvulnerable)
	{
		launchInvulnerable = false;

		Invulnerability invulnerability;
		invulnerability.id = INVULNERABLE_LAUNCH;
		invulnerability.invulnerable = false;
		invulnerability.playerProof = false;
		invulnerability.maxHitPtsLoss = 1.0f;
		set_invulnerability(invulnerability);

		ShipEventMessage message;
		message.param = base;
		message.ship = get_id();
		SendControllerMessage(CONTROLLER_MSG_LAUNCH_COMPLETE, &message);
	}
	return 0;
}

int Ship::send_message(unsigned int message)
{
	// The client reports the jump in complete: the jump's invulnerability ends.
	ShipEventMessage event;
	event.param = message;
	event.ship = get_id();
	SendControllerMessage(CONTROLLER_MSG_JUMP_IN_COMPLETE, &event);

	Invulnerability invulnerability;
	invulnerability.id = INVULNERABLE_DOCKING;
	invulnerability.invulnerable = false;
	invulnerability.playerProof = false;
	invulnerability.maxHitPtsLoss = 1.0f;
	set_invulnerability(invulnerability);
	return 0;
}

int Ship::jettison_cargo(unsigned short id, unsigned int count, unsigned int)
{
	if (starSystem == nullptr || is_dead())
	{
		return -5;
	}

	CECargo* cargo = CECargo::cast(cship()->equipManager.FindByID(id));
	if (cargo == nullptr)
	{
		return -2;
	}

	const unsigned int units = count < cargo->GetCount() ? count : cargo->GetCount();

	JettisonMessage message;
	message.ship = get_id();
	message.id = id;
	message.good = Arch2Good(cargo->EquipArch()->get_id());
	message.count = units;
	SendControllerMessage(CONTROLLER_MSG_JETTISON, &message);

	const CECargoPod* container = cargo->GetContainer();
	if (container != nullptr)
	{
		// A pod is cast off as a whole.
		DamageList damage;
		damage.set_cause(DC_TRACTOR);
		damage.set_inflictor_id(get_id());
		damage.set_inflictor_owner_player(csimple()->GetOwnerPlayer());
		destroy_equipment(container, DamageEntry::SOF_LOOT, damage);
		apply_damage_list(damage);
		return 0;
	}

	// Cargo of the hold leaves through the bay (update_jettison).
	EquipDesc item;
	if (!cargo->GetEquipDesc(item))
	{
		return -5;
	}
	item.set_count(units);
	jettisoned.push_back(item);
	cship()->open_bay();
	if (!SinglePlayer())
	{
		cargo->RemoveFromStack(units);
	}
	starSystem->jettison_cargo(this, id, units);
	return 0;
}

int Ship::set_target(IObjRW* target, unsigned short sub_obj, int client)
{
	if (starSystem == nullptr || is_dead())
	{
		return -5;
	}

	if (client == -1)
	{
		client = 0;
	}

	bool changed = false;
	if (!SinglePlayer() || client == 0)
	{
		CShip* ship = cship();
		if (ship->get_target() != target || ship->get_sub_target() != sub_obj)
		{
			changed = true;
			ship->set_target(target);
			ship->set_sub_target(sub_obj);
		}
	}

	if (client != 0 || changed)
	{
		starSystem->set_gun_target(get_id(), SUBOBJ_ID_NONE, target, sub_obj, client);
	}
	return 0;
}

int Ship::toggle_cruise(bool on, bool disrupted, int client)
{
	if (starSystem == nullptr || is_dead())
	{
		return -5;
	}

	if (client == -1)
	{
		client = 0;
	}

	bool changed = false;
	if (!SinglePlayer() || client == 0)
	{
		CEquipTraverser tr(EQUIP_ENGINE);
		while (auto engine = CEEngine::cast(cship()->equipManager.Traverse(tr)))
		{
			if (engine->IsCruiseEngaged() == on)
			{
				continue;
			}

			changed = true;
			if (on && client == 0)
			{
				toggle_thrusters(false, 0);
			}
			engine->EngageCruise(on, disrupted);
		}
	}

	if (client != 0 || changed)
	{
		starSystem->toggle_cruise(get_id(), on, disrupted, client);
	}
	return 0;
}

int Ship::toggle_thrusters(bool on, int client)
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
		// Not while an engine cruises; the engines are switched on first.
		bool cruise = false;
		CEquipTraverser tr(EQUIP_ENGINE);
		while (const CEEngine* const engine = CEEngine::cast(cship()->equipManager.Traverse(tr)))
		{
			cruise = cruise || engine->IsCruiseEngaged();
		}
		if (client == 0 && on && cruise)
		{
			result = -5;
		}
		else
		{
			if (client == 0 && on)
			{
				tr = CEquipTraverser(EQUIP_ENGINE);
				while (CEquip* const engine = cship()->equipManager.Traverse(tr))
				{
					if (!engine->IsActive())
					{
						toggle_item(engine->GetID(), true, 0);
					}
				}
			}

			CEquipTraverser traverser(EQUIP_THRUSTER);
			while (CEquip* const thruster = cship()->equipManager.Traverse(traverser))
			{
				if (thruster->IsActive() != on)
				{
					changed = true;
					thruster->Activate(on);
				}
			}
		}
	}

	if (client != 0 || changed)
	{
		starSystem->toggle_thrusters(get_id(), on, client);
	}
	return result;
}

int Ship::request_event(unsigned int type, const unsigned int& target, const unsigned int& param, unsigned int unknown,
	RequestCB* callback)
{
	// One request at a time; the controllers answer it (request_response).
	if (requestPending)
	{
		return 0;
	}

	requestCallback = callback;
	requestPending = true;
	switch (type)
	{
	case REQUEST_DOCK:
		{
			DockRequestMessage message;
			message.ship = get_id();
			message.target = target;
			message.system = starSystem->get_id();
			message.unknown0C = unknown == 1;
			SendControllerMessage(CONTROLLER_MSG_DOCK_REQUEST, &message);
		}
		break;

	case REQUEST_FORMATION:
		{
			ShipRequestMessage message;
			message.ship = get_id();
			message.target = target;
			message.system = starSystem->get_id();
			SendControllerMessage(CONTROLLER_MSG_FORMATION_REQUEST, &message);
		}
		break;

	case REQUEST_LANE:
		{
			LaneRequestMessage message;
			message.ship = get_id();
			message.target = target;
			message.param = param;
			message.system = starSystem->get_id();
			SendControllerMessage(CONTROLLER_MSG_LANE_REQUEST, &message);
		}
		break;

	default:
		requestPending = false;
		break;
	}
	return 0;
}

int Ship::request_cancel(unsigned int type, const unsigned int& target, unsigned int param)
{
	requestCallback = nullptr;
	requestPending = false;

	ShipRequestMessage message;
	message.ship = get_id();
	message.target = target;
	switch (type)
	{
	case REQUEST_DOCK:
		message.system = param;
		SendControllerMessage(CONTROLLER_MSG_DOCK_CANCEL, &message);
		break;

	case REQUEST_FORMATION:
		message.system = starSystem->get_id();
		SendControllerMessage(CONTROLLER_MSG_FORMATION_CANCEL, &message);
		break;

	case REQUEST_LANE:
		message.system = starSystem->get_id();
		SendControllerMessage(CONTROLLER_MSG_LANE_CANCEL, &message);
		break;
	}

	Invulnerability invulnerability;
	invulnerability.id = INVULNERABLE_DOCKING;
	invulnerability.invulnerable = false;
	invulnerability.playerProof = false;
	invulnerability.maxHitPtsLoss = 1.0f;
	set_invulnerability(invulnerability);
	return 0;
}

int Ship::stop_tradelane()
{
	cship()->stop_tradelane();
	CShip* ship = cship();
	starSystem->stop_tradelane(get_id(), ship->get_tradelane_entrance_ring(), ship->get_tradelane_exit_ring());
	return 0;
}

int Ship::go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, bool instant, float position)
{
	if (cship()->go_tradelane(entrance, exit, this, instant, position) != 0)
	{
		return -5;
	}
	starSystem->go_tradelane(get_id(), entrance->get_id(), exit != nullptr ? exit->get_id() : 0, instant, position);
	return 0;
}

FORMATION_RTYPE Ship::set_formation_offset(const Vector& offset)
{
	cship()->formationOffset = offset;

	const unsigned int client = csimple()->GetOwnerPlayer();
	if (client != 0)
	{
		IObjRW* leader = nullptr;
		get_formation_leader(leader);
		Vector sent = offset;
		pClient->Send_FLPACKET_SERVER_FORMATION_UPDATE(client, leader != nullptr ? leader->get_id() : 0, sent);
	}
	return static_cast<FORMATION_RTYPE>(0);
}

FORMATION_RTYPE Ship::set_formation_leader(IObjRW* leader)
{
	cship()->formationLeader = leader;

	const unsigned int client = csimple()->GetOwnerPlayer();
	if (client != 0)
	{
		Vector offset;
		get_formation_offset(offset);
		pClient->Send_FLPACKET_SERVER_FORMATION_UPDATE(client, leader != nullptr ? leader->get_id() : 0, offset);
	}
	return static_cast<FORMATION_RTYPE>(0);
}

FORMATION_RTYPE Ship::add_formation_follower(IObjRW* follower)
{
	return cship()->add_formation_follower(follower);
}

FORMATION_RTYPE Ship::remove_formation_follower(IObjRW* follower)
{
	return cship()->remove_formation_follower(follower);
}

int Ship::get_formation_follower_count()
{
	return cship()->get_formation_follower_count();
}

FORMATION_RTYPE Ship::set_follow_offset(const Vector& offset)
{
	cship()->set_follow_offset(offset);
	return static_cast<FORMATION_RTYPE>(0);
}

FORMATION_RTYPE Ship::set_follow_leader(IObjRW* leader)
{
	cship()->set_follow_leader(leader);
	return static_cast<FORMATION_RTYPE>(0);
}

FORMATION_RTYPE Ship::add_follow_follower(IObjRW* follower)
{
	return cship()->add_follow_follower(follower);
}

FORMATION_RTYPE Ship::remove_follow_follower(IObjRW* follower)
{
	return cship()->remove_follow_follower(follower);
}

int Ship::get_data(const void*& ship_data) const
{
	ship_data = data;
	return 0;
}
