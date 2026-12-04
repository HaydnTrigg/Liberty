#include <bit>

#include <Common/Archetype.h>
#include <Common/CArchGroup.h>
#include <Common/CArchGroupManager.h>
#include <Common/CArchGrpTraverser.h>
#include <Common/CAttachedEquip.h>
#include <Common/CECargo.h>
#include <Common/CEGun.h>
#include <Common/CELauncher.h>
#include <Common/CEShield.h>
#include <Common/CETractor.h>
#include <Common/CEqObj.h>
#include <Common/CEquip.h>
#include <Common/CEquipTraverser.h>
#include <Common/CLoot.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/Common.h>
#include <Common/DamageList.h>
#include <Common/SubObjectID.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>
#include <x86math/3dMath.h>

#include "Interface/KeyMap.h"
#include "network/ServerConnect.h"
#include "nn/Player.h"
#include "space/CliEngine.h"
#include "space/CliEquip.h"
#include "space/CliFuse.h"
#include "space/CliLauncher.h"
#include "space/CliShield.h"
#include "space/CliThruster.h"
#include "space/CliTractor.h"
#include "space/CliTradeLaneEquip.h"
#include "space/ClientEquip.h"
#include "space/ClientHandlers.h"
#include "space/Debris.h"
#include "space/Explosion.h"
#include "space/FLAppearance.h"
#include "space/ObjDB.h"
#include "space/ShipKeyCommand.h"
#include "space/Space.h"

/*
 * space/EquippedObj.cpp
 *
 * The client's objects with equipment (Solar and Ship derive from them):
 * the client objects of the equipment (made when the Common.dll object is,
 * updated each frame), the fuses lit on the object, the guns' targets as the
 * server set them, the cloak's look, and the IObjAffect requests - for the
 * player's ship (client -1 or the player's) carried out and sent to the
 * server, for another client's ship (the server's report) carried out only.
 *
 * An EquippedObj's Common.dll object is always a CEqObj: the casts are not
 * tested.
 */

namespace
{
	// The most launchers whose one-shot sounds a volley plays.
	const unsigned int MAX_VOLLEY = 10;

	CEqObj* GetCEqObj(EquippedObj* object)
	{
		return CEqObj::cast(object);
	}

	// The database's fuse of the name.
	//
	// The shipped code read find()'s result without a test for end() (the
	// fuses the archetypes name exist; BUGS.md); here a missing fuse is null.
	ClientFuse* FindFuse(const ID_String& name)
	{
		const ClientFuseDB::FuseMap& fuses = ClientFuseDB::GetFuses();
		auto found = fuses.find(name.id);
		return found != fuses.end() ? found->second : nullptr;
	}

	// The fuses of the list loaded / let go.
	void LoadFuses(const Archetype::FuseIgnitionList& ignitions, bool load)
	{
		for (const Archetype::FuseIgnition& ignition : ignitions)
		{
			ClientFuse* fuse = FindFuse(ignition.fuse);
			if (fuse != nullptr)
			{
				if (load)
				{
					fuse->Load();
				}
				else
				{
					fuse->UnLoad();
				}
			}
		}
	}

	// The request comes from the player (client -1 or the player's own):
	// carried out and sent to the server.
	bool IsLocal(int client)
	{
		return client == -1 || client == static_cast<int>(Space_GetClientID());
	}
}

EquippedObj::EquippedObj(unsigned int kind) : Simple(kind), unknownB0(false), cloaked(false)
{
}

EquippedObj::~EquippedObj()
{
	release_equipment();

	CEqObj* eqobj = GetCEqObj(this);
	LoadFuses(eqobj->eqobjarch()->fuseIgnitions, false);

	CArchGrpTraverser traverser;
	CArchGroupManager& groups = eqobj->archGroupManager;
	for (CArchGroup* group = groups.Traverse(traverser); group; group = groups.Traverse(traverser))
	{
		LoadFuses(group->FuseIgnitions(), false);
	}
}

void EquippedObj::release_equipment()
{
	for (ClientEquip*& equip : equipment)
	{
		delete equip;
		equip = nullptr;
	}
	equipment.clear();
}

ClientEquip* EquippedObj::get_client_equip(unsigned short sub_obj)
{
	CEquip* equip = GetCEqObj(this)->equipManager.FindByID(sub_obj);
	for (ClientEquip* client : equipment)
	{
		if (client->equip == equip)
		{
			return client;
		}
	}
	return nullptr;
}

// The client object of the equipment, by its type.
void EquippedObj::create_client_equip(unsigned int id)
{
	CEquip* equip = GetCEqObj(this)->equipManager.FindByID(id);
	ClientEquip* client = nullptr;
	switch (equip->GetType())
	{
	case CEquip::ENGINE_TYPE:
		client = new CliEngine(equip, this);
		break;
	case CEquip::LIGHT_TYPE:
		client = new CliRunningLight(equip, this);
		break;
	case CEquip::GUN_TYPE:
		client = new CliGun(equip, this);
		break;
	case CEquip::MINE_DROPPER_TYPE:
		client = new CliMineDropper(equip, this);
		break;
	case CEquip::COUNTERMEASURE_DROPPER_TYPE:
		client = new CliCounterMeasureDropper(equip, this);
		break;
	case CEquip::TRACTOR_TYPE:
		client = new CliTractor(equip, this);
		break;
	case CEquip::THRUSTER_TYPE:
		client = new CliThruster(equip, this);
		break;
	case CEquip::SHIELD_TYPE:
		client = new CliShield(equip, this);
		break;
	case CEquip::SHIELD_GENERATOR_TYPE:
		client = new CliShieldGenerator(equip, this);
		break;
	case CEquip::ATTACHED_FX_TYPE:
		client = new CliAttachedFX(equip, this);
		break;
	case CEquip::INTERNAL_FX_TYPE:
		client = new CliInternalFX(equip, this);
		break;
	case CEquip::TRADE_LANE_EQUIP_TYPE:
		client = new CliTradeLaneEquip(equip, this);
		break;
	case CEquip::CLOAKING_DEVICE_TYPE:
		client = new CliCloakingDevice(equip, this);
		break;
	case CEquip::REPAIR_DROID_TYPE:
		client = new CliRepairDroid(equip, this);
		break;
	default:
		return;
	}
	equipment.push_back(client);
}

// Fully cloaked, it is not seen.
ObjectLod EquippedObj::get_lod(ICamera* camera, const ObjectLod* forced)
{
	if (GetCEqObj(this)->cloakPercentage >= 1.0f)
	{
		return ObjectLod(1, -1);
	}
	return GameObject::get_lod(camera, forced);
}

void EquippedObj::pre_draw()
{
	GameObject::pre_draw();
}

// Cloaking: its look faded (drawn with the cloak's material, a nomad keeps its
// own); its own look back once the cloak is off.
ObjectLod EquippedObj::draw(ICamera* camera, ObjectLod lod, const Transform* modifier, IMaterial* appearance)
{
	const float cloak = GetCEqObj(this)->cloakPercentage;
	if (cloak > 0.0f)
	{
		const float opacity = static_cast<float>(1.0 - cloak);
		cloaked = true;
		Appearance_SetValue(get_index(), std::bit_cast<U32>(opacity));
		CEqObj* eqobj = CEqObj::cast(cobj);
		if (eqobj)
		{
			const Archetype::EqObj* arch = static_cast<const Archetype::EqObj*>(eqobj->archetype);
			if (arch && !arch->nomad)
			{
				Appearance_GetMaterial(APPEARANCE_CLOAK, &appearance);
			}
		}
	}
	else if (cloaked)
	{
		cloaked = false;
		const INSTANCE_INDEX index = get_index();
		if (index != -1)
		{
			Appearance_Restore(index);
		}
	}
	return GameObject::draw(camera, lod, modifier, appearance);
}

bool Appearance_SetValue(INSTANCE_INDEX instance, uintptr_t value)
{
	COMPTR<IFLAppearance> appearance;
	if (DALib::Engine->QueryInterface(IID_IFLAppearance, appearance) >= GR_OK)
	{
		return appearance->set_value(instance, value) >= GR_OK;
	}
	return false;
}

bool Appearance_GetMaterial(int type, IMaterial** material)
{
	COMPTR<IFLAppearance> appearance;
	if (DALib::Engine->QueryInterface(IID_IFLAppearance, appearance) >= GR_OK)
	{
		return appearance->get_material(type, material) >= GR_OK;
	}
	return false;
}

// (Multiplayer) the server's damage: the hit points of the root, the power,
// the equipment and the collision groups; then the dead sub-objects
// destroyed.
void EquippedObj::apply_damage(const DamageList* damage)
{
	CEqObj* eqobj = GetCEqObj(this);
	if (!SinglePlayer())
	{
		for (const DamageEntry& entry : damage->damageEntries)
		{
			if (entry.subObj == SUBOBJ_ID_ROOT)
			{
				eqobj->set_hit_pts(entry.health);
			}
			else if (entry.subObj == SUBOBJ_ID_POWER)
			{
				eqobj->set_power(entry.health);
			}
			else if (SubObjectID::IsEquipID(entry.subObj))
			{
				CEquip* equip = eqobj->equipManager.FindByID(entry.subObj);
				if (equip)
				{
					if (damage->cause == DC_SHIELD_BATTERY)
					{
						static_cast<CEShield*>(equip)->ShieldBatteryBoost(entry.health);
					}
					else if (equip->GetType() == CEquip::CARGO_TYPE && static_cast<CECargo*>(equip)->GetCount() > 1 &&
						entry.health == 0.0f)
					{
						static_cast<CECargo*>(equip)->RemoveFromStack(1);
					}
					else
					{
						equip->SetHitPoints(entry.health);
					}
				}
			}
			else
			{
				eqobj->set_sub_obj_hit_pts(entry.subObj, entry.health);
			}
		}
	}

	eqobj->destroy_sub_objs(*damage, true);
	eqobj->equipManager.CleanUp();
}

// It goes: its equipment destroyed (the attached ones but the shield break off
// as debris) and its collision groups killed.
void EquippedObj::explode(const Vector* position)
{
	CEqObj* eqobj = GetCEqObj(this);

	CEquipTraverser traverser;
	while (CEquip* equip = eqobj->equipManager.Traverse(traverser))
	{
		if (CAttachedEquip::cast(equip) && equip->GetType() != CEquip::SHIELD_TYPE)
		{
			static_cast<CAttachedEquip*>(equip)->SetFate(DamageEntry::SOF_DEBRIS);
		}
		equip->Destroy();
	}

	CArchGrpTraverser groups;
	while (CArchGroup* group = eqobj->archGroupManager.Traverse(groups))
	{
		if (!group->IsDestroyed())
		{
			group->Kill(DamageEntry::SOF_DESTROYED);
		}
	}
	eqobj->archGroupManager.DestroyDeadGroups();

	GameObject::explode(position);
}

// The part's debris (of its type, else the default one) takes the part's
// effects; the explosion goes off at it.
void EquippedObj::make_debris(CObject* part, const ID_String& debris_type, const ID_String* explosion)
{
	DebrisArch* arch = Debris_FindArch(debris_type.id);
	if (!arch)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
			"%s(%d) : *** WARNING: ID(0x%X) Exploding: Couldn't find debris_type[%s] with archetype[%s], using default.",
			__FILE__, __LINE__, get_id(), debris_type.get_string(), part->get_archetype()->archID.get_string());
		arch = Debris_DefaultArch();
	}

	GameObject* debris = Debris_Create(part, arch);
	effects.transfer(part->index, debris);

	if (explosion && !explosion->IsEmpty())
	{
		Archetype::Explosion* explosionArch = Archetype::GetExplosion(*explosion);
		if (explosionArch)
		{
			debris->actions.add(Explosion_CreateAction(explosionArch, debris, get_position()));
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
				"%s(%d) : *** WARNING: Couldn't find separation_explosion[%s], skipping.", __FILE__, __LINE__,
				explosion->get_string());
		}
	}
}

// Its Common.dll object is there: its equipment's client objects made, its
// fuses loaded (those its hit points have reached lit).
void EquippedObj::on_created()
{
	release_equipment();

	CEqObj* eqobj = GetCEqObj(this);

	CEquipTraverser traverser;
	while (CEquip* equip = eqobj->equipManager.Traverse(traverser))
	{
		create_client_equip(equip->GetID());
	}

	const Archetype::EqObj* arch = static_cast<const Archetype::EqObj*>(eqobj->archetype);
	for (const Archetype::FuseIgnition& ignition : arch->fuseIgnitions)
	{
		if (eqobj->get_hit_pts() <= ignition.hitPts)
		{
			light_fuse(0, ignition.fuse, SUBOBJ_ID_ROOT, ignition.fuseT, -1.0f);
		}
		ClientFuse* fuse = FindFuse(ignition.fuse);
		if (fuse)
		{
			fuse->Load();
		}
	}

	CArchGrpTraverser groups;
	CArchGroupManager& manager = eqobj->archGroupManager;
	for (CArchGroup* group = manager.Traverse(groups); group; group = manager.Traverse(groups))
	{
		for (const Archetype::FuseIgnition& ignition : group->FuseIgnitions())
		{
			if (group->GetHitPoints() <= ignition.hitPts)
			{
				light_fuse(0, ignition.fuse, group->group->id, ignition.fuseT, -1.0f);
			}
			ClientFuse* fuse = FindFuse(ignition.fuse);
			if (fuse)
			{
				fuse->Load();
			}
		}
	}

	GameObject::on_created();
}

// Each frame: its equipment's client objects updated (those disconnected
// deleted), its fuses burnt.
void EquippedObj::update(float dt)
{
	GameObject::update(dt);

	for (auto it = equipment.begin(); it != equipment.end();)
	{
		if ((*it)->update(dt))
		{
			++it;
		}
		else
		{
			delete *it;
			it = equipment.erase(it);
		}
	}

	for (ClientFuse& fuse : fuses)
	{
		fuse.Burn(dt);
	}
}

// (The other object of a collision) a collision with its shield goes to the
// shield's client object.
void EquippedObj::hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
	unsigned short other_sub_obj)
{
	if (SubObjectID::IsShieldEquipID(sub_obj))
	{
		ClientEquip* shield = get_client_equip(sub_obj);
		if (shield && shield->equip->GetType() == CEquip::SHIELD_TYPE)
		{
			static_cast<CliShield*>(shield)->hit(info, other, other_sub_obj);
			return;
		}
	}
	GameObject::hit_by_object(info, sub_obj, other, other_sub_obj);
}

// A munition's hit on its shield goes to the shield's client object.
void EquippedObj::hit_by_munition(const CollisionInfo& info, unsigned short sub_obj, GameObject* munition)
{
	if (SubObjectID::IsShieldEquipID(sub_obj))
	{
		ClientEquip* shield = get_client_equip(sub_obj);
		if (shield && shield->equip->GetType() == CEquip::SHIELD_TYPE)
		{
			static_cast<CliShield*>(shield)->hit_by_munition(info, munition);
			return;
		}
	}
	GameObject::hit_by_munition(info, sub_obj, munition);
}

// (BURNFUSE) a fuse burning already lit again, else a copy of the database's
// fuse added and lit.
bool EquippedObj::light_fuse(unsigned int inflictor, const ID_String& fuse, unsigned short sub_obj, float fuse_t,
	float lifetime)
{
	for (ClientFuse& burning : fuses)
	{
		if (burning.Name().id == fuse.id)
		{
			burning.IgniteAt(inflictor, sub_obj, fuse_t);
			return true;
		}
	}

	ClientFuse* proto = FindFuse(fuse);
	if (!proto)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Fuse(%s) not found in FuseDB. Aborting.",
			__FILE__, __LINE__, fuse.get_string());
		return false;
	}

	fuses.push_back(ClientFuse(*proto));
	ClientFuse& lit = fuses.back();
	lit.SetOwner(this);
	lit.RandomizeActions();
	if (lifetime != -1.0f)
	{
		lit.OverrideLifetime(lifetime);
	}
	lit.IgniteAt(inflictor, sub_obj, fuse_t);
	return true;
}

// (BURNFUSE) a fuse put out.
bool EquippedObj::unlight_fuse(const ID_String& fuse, unsigned short sub_obj, float fuse_t)
{
	for (ClientFuse& burning : fuses)
	{
		if (burning.Name().id == fuse.id)
		{
			burning.UnBurn(sub_obj, fuse_t);
			return true;
		}
	}
	return false;
}

// A death fuse burns.
bool EquippedObj::is_fuse_burning() const
{
	for (const ClientFuse& fuse : fuses)
	{
		if (fuse.IsDeathFuse() && !fuse.IsSpent())
		{
			return true;
		}
	}
	return false;
}

// A command of the keys: fire (one gun or all, at the point), or an equipment
// switched off / on / over, alone of its type on, or all of its type as it
// is. True: it fired.
bool EquippedObj::key_command(const ShipKeyCommand& command)
{
	bool fired = false;
	switch (command.event)
	{
	case USER_USE_ITEM:
	{
		const Vector target(command.position.x, command.position.y, command.position.z);
		if (command.target == 0)
		{
			fire_weapons(nullptr, 0, &target, clientID);
		}
		else
		{
			const unsigned short gun = static_cast<unsigned short>(command.target);
			fire_weapons(&gun, 1, &target, clientID);
		}
		fired = true;
		break;
	}

	case USER_ACTIVATE_ITEM:
	{
		CEquipManager& manager = GetCEqObj(this)->equipManager;
		CEquip* equip = manager.FindByID(command.target);
		if (!equip || equip->IsDestroyed())
		{
			break;
		}

		switch (command.subTarget)
		{
		case ACTIVATE_OFF:
			toggle_item(equip->GetID(), false, clientID);
			break;

		case ACTIVATE_ON:
			toggle_item(equip->GetID(), true, clientID);
			break;

		case ACTIVATE_TOGGLE:
			toggle_item(equip->GetID(), !equip->IsActive(), clientID);
			break;

		case ACTIVATE_ALONE:
		{
			CEquipTraverser traverser(equip->GetType());
			while (CEquip* other = manager.Traverse(traverser))
			{
				if (other != equip)
				{
					if (other->IsActive())
					{
						toggle_item(other->GetID(), false, clientID);
					}
				}
				else if (!other->IsActive())
				{
					toggle_item(other->GetID(), true, clientID);
				}
			}
			break;
		}

		case ACTIVATE_ALL_ALIKE:
		{
			const bool active = equip->IsActive();
			CEquipTraverser traverser(equip->GetType());
			while (CEquip* other = manager.Traverse(traverser))
			{
				if (other->IsActive() != active)
				{
					toggle_item(other->GetID(), active, clientID);
				}
			}
			break;
		}

		default:
			break;
		}
		break;
	}

	default:
		break;
	}
	return fired;
}

// Its equipment's and collision groups' events: the debris of a broken off
// attachment / collision group, the effects of one taken away.
void EquippedObj::notify(INotify::Event event, void* data)
{
	switch (event)
	{
	case EQUIP_DEBRIS:
	{
		CAttachedEquip* equip = static_cast<CAttachedEquip*>(data);
		CObject* part = equip->RetrieveDebrisObject();
		const Archetype::AttachedEquipment* arch = equip->AttachedEquipArch();
		make_debris(part, arch->debrisType, is_fused() ? nullptr : &arch->separationExplosion);
		break;
	}

	case EQUIP_DETACHED:
		effects.transfer(static_cast<CAttachedEquip*>(data)->GetRootIndex(), nullptr);
		break;

	case ARCH_GROUP_DETACHED:
	{
		CArchGroup* group = static_cast<CArchGroup*>(data);
		CObject* part = group->RetreiveDestroyedObj();
		make_debris(part, group->DebrisTypeName(), is_fused() ? nullptr : &group->ExplosionTypeName());
		break;
	}

	case ARCH_GROUP_VANISHED:
		effects.transfer(static_cast<CArchGroup*>(data)->GetRootIndex(), nullptr);
		break;

	default:
		break;
	}
}

// Dying while a death fuse burns.
bool EquippedObj::is_dying() const
{
	return is_fuse_burning();
}

// Guns fired. The player's: each launcher fires (at the point, or ahead), the
// server is told of those aimed. Another client's (the server's report): each
// launcher shows its shot (at the point turned into the gun's target's frame).
// The fired launchers' one-shot sounds play once for each sound, at their
// barrels' middle.
//
// The report's target is expected to be there.
int EquippedObj::fire_weapons(const unsigned short* guns, unsigned int count, const Vector* target, int client)
{
	CliLauncher* fired[MAX_VOLLEY];
	unsigned int firedCount = 0;

	if (IsLocal(client))
	{
		XFireWeaponInfo info;
		info.object = get_id();
		if (target)
		{
			info.target = *target;
		}

		// One launcher fired: at the target (unless the projectile is fired
		// along the gun), else straight ahead.
		auto fire = [&](CliLauncher* launcher, CELauncher* cel, unsigned short id)
		{
			bool ok;
			if (target && !cel->ProjectileArch()->forceGunOri)
			{
				ok = launcher->fire(*target);
				if (ok)
				{
					info.hpIds.push_back(id);
				}
			}
			else
			{
				ok = launcher->fire_ahead();
			}

			if (ok && firedCount < MAX_VOLLEY)
			{
				fired[firedCount++] = launcher;
			}
		};

		if (count > 0)
		{
			for (unsigned int i = 0; i < count; i++)
			{
				CliLauncher* launcher = static_cast<CliLauncher*>(get_client_equip(guns[i]));
				if (launcher && launcher->equip)
				{
					fire(launcher, CELauncher::cast(launcher->equip), guns[i]);
				}
			}
		}
		else
		{
			for (ClientEquip* equip : equipment)
			{
				CELauncher* cel = CELauncher::cast(equip->equip);
				if (cel && cel->IsActive())
				{
					fire(static_cast<CliLauncher*>(equip), cel, cel->GetID());
				}
			}
		}

		if (!info.hpIds.empty())
		{
			g_pServer->FireWeapon(clientID, info);
		}
	}
	else
	{
		// The first unguided gun's target turns the point into its frame
		// (multiplayer).
		bool transformed = false;
		Vector position = *target;
		for (unsigned int i = 0; i < count; i++)
		{
			CliLauncher* launcher = static_cast<CliLauncher*>(get_client_equip(guns[i]));
			if (!launcher || !launcher->equip)
			{
				continue;
			}
			CEquip* gunEquip = launcher->equip;

			if (!SinglePlayer())
			{
				static_cast<EquippedObj*>(launcher->owner)->apply_remote_gun_target(gunEquip->GetID());
				if (!transformed)
				{
					CEGun* gun = CEGun::cast(gunEquip);
					if (gun && gun->MunitionArch()->seeker == Archetype::Munition::SeekerType::None)
					{
						CSimple* gunTarget;
						unsigned short gunSubTarget;
						gun->GetTarget(gunTarget, gunSubTarget);
						if (gunTarget)
						{
							Transform transform = gunTarget->get_transform();
							position = transform.rotate_translate(*target);
						}
						transformed = true;
					}
				}
			}
			launcher->fired(transformed ? position : *target);

			if (firedCount < MAX_VOLLEY)
			{
				fired[firedCount++] = launcher;
			}
		}
	}

	for (unsigned int i = 0; i < firedCount; i++)
	{
		CliLauncher* launcher = fired[i];
		if (!launcher)
		{
			continue;
		}

		CELauncher* cel = launcher->launcher();
		int projectiles = cel->GetProjectilesPerFire();
		int launchers = 1;
		Vector position = cel->GetBarrelPosWS(0);
		const ID_String sound = launcher->one_shot_sound();
		for (unsigned int j = i + 1; j < firedCount; j++)
		{
			CliLauncher* other = fired[j];
			if (other && sound.id == other->one_shot_sound().id)
			{
				CELauncher* otherLauncher = other->launcher();
				projectiles += otherLauncher->GetProjectilesPerFire();
				position += otherLauncher->GetBarrelPosWS(0);
				launchers++;
				fired[j] = nullptr;
			}
		}
		position *= 1.0f / static_cast<float>(launchers);
		launcher->play_one_shot(position, projectiles);
	}
	return 0;
}

// The object tractored in (the player's: the server told).
int EquippedObj::tractor_single(const unsigned short& tractor, IObjRW* object, int client)
{
	const bool local = IsLocal(client);
	if (SinglePlayer() && !local)
	{
		return -5;
	}
	if (!object)
	{
		return -4;
	}

	CEquip* equip = GetCEqObj(this)->equipManager.FindByID(tractor);
	if (!equip)
	{
		return -2;
	}

	int result = -5;
	const TractorFailureCode failure =
		static_cast<CETractor*>(equip)->AddTarget(CLoot::cast(const_cast<CObject*>(object->cobject())));
	if (!failure)
	{
		result = 0;
		if (local)
		{
			XTractorObjects info;
			info.ship = get_id();
			info.unknown04 = tractor;
			info.objects.push_back(object->get_id());
			g_pServer->TractorObjects(clientID, info);
		}
	}
	return result;
}

// The objects tractored in (the player's: the server told).
int EquippedObj::tractor_objects(const unsigned short& tractor, const std::vector<IObjRW*>& objects, int client)
{
	const bool local = IsLocal(client);
	if (SinglePlayer() && !local)
	{
		return -5;
	}

	CEquip* equip = GetCEqObj(this)->equipManager.FindByID(tractor);
	if (!equip)
	{
		return -2;
	}

	int count = 0;
	for (IObjRW* object : objects)
	{
		const TractorFailureCode failure =
			static_cast<CETractor*>(equip)->AddTarget(CLoot::cast(const_cast<CObject*>(object->cobject())));
		if (!failure)
		{
			count++;
		}
	}
	if (count == 0)
	{
		return -4;
	}

	if (local)
	{
		XTractorObjects info;
		info.ship = get_id();
		info.unknown04 = tractor;
		for (IObjRW* object : objects)
		{
			info.objects.push_back(object->get_id());
		}
		g_pServer->TractorObjects(clientID, info);
	}
	return 0;
}

// A gun's target (the player's: the server told once it is set).
int EquippedObj::set_gun_target(const unsigned short& gun, IObjRW* target, unsigned short sub_obj, int client)
{
	int result = 0;
	const bool local = IsLocal(client);
	bool set = false;
	if (!SinglePlayer() || local)
	{
		CEquip* equip = CEqObj::cast(cobj)->equipManager.FindByID(gun);
		if (equip && !equip->IsDestroyed())
		{
			CEGun* cegun = CEGun::cast(equip);
			if (cegun)
			{
				set = cegun->SetTarget(target ? CSimple::cast(const_cast<CObject*>(target->cobject())) : nullptr,
					sub_obj);
			}
			else
			{
				result = -3;
			}
		}
		else
		{
			result = -2;
		}
	}

	if (set && local)
	{
		XSetTarget info;
		info.ship = get_id();
		info.slot = gun;
		info.target = target ? target->get_id() : 0;
		info.subObjID = sub_obj;
		g_pServer->SetTarget(clientID, info);
	}
	return result;
}

// An equipment switched on / off (an engine not off while the ship strafes or
// thrusts; the player's: the server told).
int EquippedObj::toggle_item(const unsigned short& id, bool on, int client)
{
	const bool local = IsLocal(client);
	if (SinglePlayer() && !local)
	{
		return 0;
	}

	CEquip* equip = GetCEqObj(this)->equipManager.FindByID(id);
	if (!equip || equip->IsDestroyed())
	{
		return 0;
	}
	if (!on && equip->GetType() == CEquip::ENGINE_TYPE)
	{
		CShip* ship = CShip::cast(cobj);
		if (ship->get_strafe_dir() || ship->any_thrusters_on())
		{
			return 0;
		}
	}
	if (equip->IsActive() == on)
	{
		return 0;
	}

	equip->Activate(on);
	if (local)
	{
		XActivateEquip info;
		info.ship = get_id();
		info.id = id;
		info.activate = on;
		g_pServer->ActivateEquip(clientID, info);
	}
	return 0;
}

// An item of its cargo used - a repair kit while it is damaged, a shield
// battery while a shield is (the player's: the server asked).
int EquippedObj::use_item(unsigned short id, unsigned int count, int client)
{
	if (!IsLocal(client))
	{
		return -5;
	}

	CEqObj* eqobj = GetCEqObj(this);
	CECargo* cargo = CECargo::cast(eqobj->equipManager.FindByID(id));
	if (!cargo)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
			"EqObj::use_item() couldn't find target item on Client request.");
		return -2;
	}

	const unsigned int used = cargo->GetCount() < count ? cargo->GetCount() : count;

	bool use = false;
	switch (cargo->EquipArch()->get_class_type())
	{
	case Archetype::REPAIR_KIT:
		use = eqobj->get_relative_health() < 1.0f;
		break;

	case Archetype::SHIELD_BATTERY:
	{
		CEquipTraverser traverser(CEquip::SHIELD_TYPE);
		while (CEquip* shield = eqobj->equipManager.Traverse(traverser))
		{
			if (shield->GetRelativeHealth() < 1.0f && shield->GetMaxHitPoints() > 0.0f)
			{
				use = true;
				break;
			}
		}
		break;
	}

	default:
		break;
	}

	if (use)
	{
		SSPUseItem info;
		info.unknown00 = get_id();
		info.unknown04 = id;
		info.unknown06 = static_cast<unsigned short>(used);
		g_pServer->SPRequestUseItem(info, clientID);
	}
	return 0;
}

// Scanned: the player's ship's cargo scan told the server.
int EquippedObj::scan_cargo(IObjRW* scanner, EquipDescVector& cargo) const
{
	const int result = IObjInspectImpl::scan_cargo(scanner, cargo);
	if (Space_IsPlayerShip(get_id()))
	{
		g_pServer->SPScanCargo(get_id(), scanner->get_id(), clientID);
	}
	return result;
}

// (Multiplayer) a gun's target as the server set it.
void EquippedObj::set_remote_gun_target(unsigned short gun, unsigned int target, unsigned short sub_target)
{
	GunTarget& entry = targets[gun];
	entry.target = target;
	entry.subObj = sub_target;
}

// (Multiplayer) the gun's target as the server set it, where it differs (the
// slot SUBOBJ_ID_NONE: the ship's own target).
void EquippedObj::apply_remote_gun_target(unsigned short gun)
{
	const GunTarget& entry = targets[gun];
	if (!entry.target)
	{
		return;
	}
	GameObject* object = ObjDB_FindByID(entry.target, OBJDB_ANY);
	if (!object)
	{
		return;
	}

	if (gun == SUBOBJ_ID_NONE)
	{
		IObjRW* current = nullptr;
		unsigned short subObj = SUBOBJ_ID_NONE;
		get_target(current);
		get_subtarget(subObj);
		if (current && current->get_id() == object->get_id() && subObj == entry.subObj)
		{
			return;
		}
	}
	else
	{
		CEquip* equip = CEqObj::cast(cobj)->equipManager.FindByID(gun);
		if (!equip)
		{
			return;
		}
		CEGun* cegun = CEGun::cast(equip);
		if (!cegun)
		{
			return;
		}
		CSimple* current = nullptr;
		unsigned short subObj = SUBOBJ_ID_NONE;
		cegun->GetTarget(current, subObj);
		if (current && current->get_id() == object->get_id() && subObj == entry.subObj)
		{
			return;
		}
	}
	set_gun_target(gun, object, entry.subObj, 0);
}
