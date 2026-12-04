#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <algorithm>
#include <list>
#include <memory>

#include <Common/Archetype.h>
#include <Common/CELightEquip.h>
#include <Common/CEScanner.h>
#include <Common/CECargo.h>
#include <Common/CEquipTraverser.h>
#include <Common/CFLIDMaker.h>
#include <Common/CLoot.h>
#include <Common/CmnAsteroid.h>
#include <Common/CShip.h>
#include <Common/CSolar.h>
#include <Common/Geometry.h>
#include <Common/IBehaviorManager.h>
#include <Common/INI_Reader.h>
#include <Common/ISpatialPartition.h>
#include <Common/Loadout.h>
#include <Common/PhySys.h>
#include <Common/Reputation.h>
#include <Common/Universe.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/EqObj.h"
#include "Space/PhantomListener.h"
#include "Space/ProjectileLaunch.h"
#include "Space/Ship.h"
#include "Space/Solar.h"
#include "Space/SpaceDefs.h"

/*
 * pubSpace.cpp
 *
 * The content's API on the objects in space (pub::SpaceObj), the star
 * systems (pub::System), the zones (pub::Zone) and phantoms (pub::Phantom).
 * The functions return 0 when done, -2 when the object is not found, -4 for
 * a bad argument (an id is valid if it has any of its low 30 bits).
 */

namespace
{
	// The parameter of a dock request.
	const unsigned int DOCK_REQUEST_PARAM = 0;

	// The radius find_objects takes for "every object of the types".
	const float EVERYWHERE = -1.0f;

	// The kinds of ActivateEquipment (pub::SpaceObj::EQInfo::type).
	enum EquipmentRequest : int
	{
		EQ_CRUISE = 0,
		EQ_SCAN = 1,
		EQ_CLOAK = 2,
		EQ_LIGHTS = 3,
	};

	// BEHAVIOR_MSG_DOCK: where the leader of the followers docks.
	struct DockMessage
	{
		unsigned int target;				// the dock host
		unsigned int targetType;
		unsigned int ship;
		bool docking;						// false: it stops docking
	};

	// The server object of a living object (null: none).
	GameObject* LiveObject(unsigned int id)
	{
		return static_cast<GameObject*>(GetObjRW(id));
	}

	// The listener of a phantom handle (the end of the list: none).
	std::list<Phantom::Listener*>::iterator FindPhantom(void* handle)
	{
		return std::find(phantoms.begin(), phantoms.end(), handle);
	}
}

//-----------------------------------------------------------------------------
// pub::SpaceObj
//-----------------------------------------------------------------------------

int pub::SpaceObj::Create(unsigned int& ship, const ShipInfo& info)
{
	CFLIDMaker* ids = CFLIDMaker::GetInstance();
	if (ids == nullptr)
	{
		SERVER_ERROR("%s", "Failed to grab instance of global ID maker.\n");
		return -1;
	}

	StarSystem* system = FindStarSystem(info.system);
	if (system == nullptr)
	{
		return -1;
	}

	// (The original did not look whether the archetype and the loadout exist.)
	const Archetype::Ship* archetype = Archetype::GetShip(info.archID);
	const Loadout::Map* loadout = info.loadout != 0 ? Loadout::Get(info.loadout) : nullptr;
	if (archetype == nullptr || (info.loadout != 0 && loadout == nullptr))
	{
		return -4;
	}

	NewShipInfo create;
	create.flag = info.flag;
	create.info.costume = info.costume;
	create.info.voiceID = info.voiceID;
	create.info.vibe = info.vibe;
	create.info.rank = info.rank;
	create.info.groupName = info.groupName;
	create.info.archID = info.archID;
	create.info.pos = info.position;
	create.info.orientation = Quaternion(info.orientation);
	create.info.velocity = info.velocity;
	create.info.angularVelocity = info.angularVelocity;
	create.info.unknown6C = info.loadout;
	create.info.base = info.base;
	create.info.throttle = 0.0f;
	create.info.ownerPlayer = 0;
	create.info.hitPts = info.hitPts;
	archetype->get_undamaged_collision_group_list(create.info.collisionGroups);

	// The cargo pods after the loadout's equipment.
	SubObjectID::EquipIdMaker equipIds;
	if (loadout != nullptr)
	{
		equipIds = loadout->maker;
	}
	AddCargoToLoadout(archetype, equipIds, info.cargo, create.info.equipment);
	create.equipIdMaker = equipIds;

	// Only a controller makes ships.
	if (!IsController(info.controller))
	{
		return -4;
	}

	create.info.id = ids->AllocateObjectID();
	system->create_ship(create);
	if ((create.info.id & ID_MASK) == 0)
	{
		return -1;
	}
	ship = create.info.id;
	return 0;
}

int pub::SpaceObj::CreateSolar(unsigned int& solar, const SolarInfo& info)
{
	StarSystem* system = FindStarSystem(info.system);
	if (system == nullptr || info.nickname[0] == 0)
	{
		return -4;
	}

	// (The original did not look whether the archetype exists.)
	const Archetype::Solar* archetype = Archetype::GetSolar(info.archID);
	if (archetype == nullptr)
	{
		return -4;
	}

	// The id of the solar is the hash of its nickname.
	solar = CreateID(info.nickname);

	NewSolarInfo create;
	create.nickname.id = solar;
	create.info.id = solar;
	create.info.archID = info.archID;
	create.info.hitPts = info.hitPts;
	create.info.base = info.base;
	create.info.costume = info.costume;
	create.info.voiceID = info.voiceID;
	create.info.vibe = info.vibe;
	create.info.pos = info.position;
	create.info.orientation = Quaternion(info.orientation);
	create.info.unknown6C = info.loadout;
	archetype->get_undamaged_collision_group_list(create.info.collisionGroups);
	create.unknownB4 = info.unknown80;
	create.flag = info.flag;
	create.info.dynamic = true;
	create.info.destructible = true;
	return system->create_solar(create) != nullptr ? 0 : -1;
}

int pub::SpaceObj::CreateLoot(unsigned int& loot, const LootInfo& info)
{
	StarSystem* system = FindStarSystem(info.system);
	if (system == nullptr)
	{
		return -4;
	}

	// (The original did not look whether the equipment exists.)
	LootLaunch launch;
	launch.contents = Archetype::GetEquipment(info.archID);
	if (launch.contents == nullptr || launch.contents->get_loot_appearance() == nullptr)
	{
		return -4;
	}

	loot = CFLIDMaker::GetInstance()->AllocateObjectID();
	launch.id = loot;
	launch.contentsHitPts = launch.contents->hitPoints;
	launch.units = info.count;
	launch.crate = launch.contents->get_loot_appearance();
	launch.hitPts = launch.crate->hitPoints * info.hitPtsPercentage;
	launch.infocard = info.infocard;
	launch.velocity = info.velocity;
	launch.position = info.position;
	launch.orientation = info.orientation;
	launch.angularVelocity = info.angularVelocity;
	launch.canAITractor = info.canAITractor;
	launch.temporary = info.isMissionLoot;
	launch.flag = info.flag;
	system->create_loot(info.owner, LOOT_CONTENT, &launch, 1);
	return 0;
}

int pub::SpaceObj::Destroy(unsigned int object, DestroyType type)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found;
	StarSystem* system;
	if (!FindLiveObject(object, found, system))
	{
		return -2;
	}

	// As shipped: an object in no system is deleted, but -2 is returned.
	if (system == nullptr)
	{
		DestroyHomelessObject(found);
		return -2;
	}

	found->object_destroyed(type, 0);
	return 0;
}

int pub::SpaceObj::SetInvincible(unsigned int object, bool invincible, bool from_players, float min_health)
{
	if (invincible)
	{
		return SetInvincible2(object, true, !from_players, min_health);
	}
	return SetInvincible2(object, false, false, 1.0f);
}

int pub::SpaceObj::SetInvincible2(unsigned int object, bool invincible, bool from_players, float min_health)
{
	if (object == 0)
	{
		return -4;
	}

	GameObject* found;
	StarSystem* system;
	if (!FindLiveObject(object, found, system) || system == nullptr)
	{
		return -2;
	}

	Invulnerability invulnerability;
	invulnerability.id = 3;
	invulnerability.playerProof = from_players;
	invulnerability.invulnerable = invincible;
	invulnerability.maxHitPtsLoss = min_health;
	found->set_invulnerability(invulnerability);
	return 0;
}

int pub::SpaceObj::ExistsAndAlive(unsigned int object)
{
	return (object & ID_MASK) != 0 && GetObjRW(object) != nullptr ? 0 : -2;
}

int pub::SpaceObj::GetInvincible(unsigned int object, bool& player_proof, bool& invincible, float& max_loss)
{
	if (object == 0)
	{
		return -4;
	}

	GameObject* found = nullptr;
	StarSystem* system = nullptr;
	if (!FindLiveObject(object, found, system) || system == nullptr)
	{
		return -2;
	}

	player_proof = found->is_player_proof();
	invincible = found->is_invulnerable();
	max_loss = found->get_max_hit_pts_loss();
	return 0;
}

int pub::SpaceObj::DrainShields(unsigned int object)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}
	if (CObjectCast<CEqObj>(found) == nullptr)
	{
		return -1;
	}

	EqObj* eqobj = static_cast<EqObj*>(found);
	DamageList damage;
	damage.set_cause(DC_DRAIN_SHIELDS);
	eqobj->destroy_shields(damage);
	eqobj->apply_damage_list(damage);
	return 0;
}

int pub::SpaceObj::GetLocation(unsigned int object, Vector& position, Matrix& orientation)
{
	position = Vector(0.0f, 0.0f, 0.0f);
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(object);
	if (found == nullptr)
	{
		return -2;
	}
	position = found->get_position();
	orientation = found->get_orientation();
	return 0;
}

int pub::SpaceObj::GetMotion(unsigned int object, Vector& velocity, Vector& angular_velocity)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(object);
	if (found == nullptr)
	{
		return -2;
	}
	velocity = found->get_velocity();
	angular_velocity = found->get_angular_velocity();
	return 0;
}

int pub::SpaceObj::GetRep(unsigned int object, int& vibe)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	CEqObj* eqobj = CObjectCast<CEqObj>(found);
	if (eqobj == nullptr)
	{
		return -1;
	}
	vibe = eqobj->vibe;
	return 0;
}

int pub::SpaceObj::GetSolarRep(unsigned int solar, int& vibe)
{
	// As shipped: the id is taken as the reputation itself.
	if (!::Reputation::Vibe::Verify(solar))
	{
		return -2;
	}
	vibe = solar;
	return 0;
}

int pub::SpaceObj::GetSolarArchetypeID(unsigned int solar, unsigned int& arch_id)
{
	arch_id = 0;
	if ((solar & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(solar);
	if (found == nullptr)
	{
		return -2;
	}

	CEqObj* eqobj = CObjectCast<CEqObj>(found);
	if (eqobj == nullptr)
	{
		return -1;
	}
	arch_id = eqobj->archetype->get_id();
	return 0;
}

int pub::SpaceObj::GetSolarArchetypeNickname(char* nickname, int size, unsigned int arch_id)
{
	const Archetype::Solar* archetype = Archetype::GetSolar(arch_id);
	if (archetype == nullptr)
	{
		return -2;
	}

	// As shipped: the buffer must be one longer than the name needs.
	const char* name = archetype->archID.get_string();
	if (static_cast<unsigned int>(size) <= strlen(name) + 1)
	{
		return -1;
	}
	strcpy(nickname, name);
	return 0;
}

int pub::SpaceObj::GetSolarParent(const unsigned int& solar, unsigned int& parent)
{
	parent = 0;
	if (solar == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(solar);
	if (found == nullptr)
	{
		return -2;
	}

	const CSolar* csolar = CObjectCast<CSolar>(found->cobject());
	if (csolar == nullptr)
	{
		return -1;
	}

	const ID_String& nickname = csolar->GetParentNickname();
	if (nickname.IsEmpty())
	{
		return -3;
	}

	IObjRW* parentObject = GetObjRW(nickname.id);
	if (parentObject == nullptr)
	{
		return -3;
	}
	parent = parentObject->get_id();
	return 0;
}

int pub::SpaceObj::GetType(unsigned int object, unsigned int& type)
{
	type = 0;
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	CSimple* simple = CObjectCast<CSimple>(found);
	if (simple != nullptr)
	{
		type = simple->get_type();
	}
	return 0;
}

int pub::SpaceObj::GetSystem(unsigned int object, unsigned int& system)
{
	system = 0;
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = nullptr;
	StarSystem* starSystem = nullptr;
	if (!FindLiveObject(object, found, starSystem))
	{
		return -2;
	}
	system = starSystem != nullptr ? starSystem->get_id() : 0;
	return 0;
}

int pub::SpaceObj::GetHardpoint(const unsigned int& object, const char* name, Vector* position, Matrix* orientation)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(object);
	if (found == nullptr)
	{
		return -2;
	}
	return HardpointPosition(found->get_index(), name, position, orientation) ? 0 : -3;
}

int pub::SpaceObj::GetRadius(const unsigned int& object, float& radius, Vector& center)
{
	radius = 0.0f;
	center = Vector(0.0f, 0.0f, 0.0f);
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(object);
	if (found == nullptr)
	{
		return -2;
	}
	found->get_physical_radius(radius, center);
	return 0;
}

int pub::SpaceObj::GetBurnRadius(const unsigned int& object, float& radius, Vector& center)
{
	radius = 0.0f;
	center = Vector(0.0f, 0.0f, 0.0f);
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(object);
	if (found == nullptr)
	{
		return -2;
	}
	center = found->get_position();
	found->get_atmosphere_range(radius);
	return 0;
}

int pub::SpaceObj::GetMass(const unsigned int& object, float& mass)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(object);
	if (found == nullptr)
	{
		return -2;
	}
	mass = found->get_mass();
	return 0;
}

int pub::SpaceObj::GetCenterOfMass(const unsigned int& object, Vector& center)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}
	center = found->csimple()->get_center_of_mass();
	return 0;
}

int pub::SpaceObj::AddImpulse(const unsigned int& object, const Vector& impulse, const Vector& point)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	CSimple* simple = found->csimple();
	if (simple->physical != nullptr)
	{
		PhySys::AddImpulseAtPoint(simple, impulse, point);
	}
	return 0;
}

int pub::SpaceObj::GetTarget(const unsigned int& object, unsigned int& target)
{
	target = 0;
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	// (The original took any object for a ship.)
	CShip* ship = CObjectCast<CShip>(found);
	if (ship == nullptr)
	{
		return -1;
	}

	IObjRW* shipTarget = ship->get_target();
	target = shipTarget != nullptr ? shipTarget->get_id() : 0;
	return 0;
}

int pub::SpaceObj::GetVoiceID(const unsigned int& object, unsigned int& voice)
{
	if (object == 0)
	{
		return -4;
	}

	GameObject* found;
	StarSystem* system;
	if (!FindObject(object, found, system) || system == nullptr)
	{
		return -2;
	}

	// As shipped: a dying object is -3, an object without a voice -4.
	GameObject* live = LiveObject(object);
	if (live == nullptr)
	{
		return -3;
	}

	CEqObj* eqobj = CObjectCast<CEqObj>(live);
	if (eqobj == nullptr)
	{
		return -4;
	}
	voice = eqobj->voiceID;
	return 0;
}

int pub::SpaceObj::SendComm(unsigned int sender, unsigned int receiver, unsigned int voice, const Costume* costume,
	unsigned int name, unsigned int* lines, int line_count, unsigned int type, float delay, bool global)
{
	if (lines == nullptr || line_count <= 0)
	{
		return -4;
	}

	// The star system of the receiver, or of the sender.
	StarSystem* system = nullptr;
	if ((receiver & ID_MASK) != 0)
	{
		system = FindObjectSystem(receiver);
	}
	if (system == nullptr && (sender & ID_MASK) != 0)
	{
		system = FindObjectSystem(sender);
	}
	if (system == nullptr)
	{
		return -4;
	}

	// The sender's own voice and costume unless others are given.
	unsigned int voiceID = voice;
	const Costume* comm = costume;
	unsigned int costumeName = name;
	if ((sender & ID_MASK) != 0)
	{
		GameObject* from = LiveObject(sender);
		CEqObj* eqobj = from != nullptr ? CObjectCast<CEqObj>(from) : nullptr;
		if (eqobj != nullptr)
		{
			if (voiceID == 0)
			{
				voiceID = eqobj->voiceID;
			}
			if (costume == nullptr)
			{
				comm = &eqobj->commCostume;
			}
			costumeName = 0;
		}
	}

	if (comm == nullptr)
	{
		return -2;
	}

	system->send_comm(sender, receiver, voiceID, *comm, costumeName, lines, line_count, type, delay, global);
	return 0;
}

int pub::SpaceObj::JettisonEquipment(const unsigned int& object, const unsigned short& id, const int& count)
{
	GameObject* found = FindGameObject(object);
	if (found == nullptr)
	{
		return -2;
	}
	return found->jettison_cargo(id, count, 0) != -2 ? 0 : -3;
}

EQUIPMENT_RTYPE pub::SpaceObj::ActivateEquipment(const unsigned int& object, EQInfo* info)
{
	if ((object & ID_MASK) == 0)
	{
		return static_cast<EQUIPMENT_RTYPE>(-5);
	}

	GameObject* found = FindGameObject(object);
	if (found == nullptr)
	{
		return static_cast<EQUIPMENT_RTYPE>(-1);
	}

	switch (info->type)
	{
	case EQ_CRUISE:
		if (info->unknown08 == 1)
		{
			return static_cast<EQUIPMENT_RTYPE>(found->toggle_cruise(true, true, 0) != 0 ? -5 : 0);
		}
		break;

	case EQ_SCAN:
		{
			EQScanInfo* scan = static_cast<EQScanInfo*>(info);
			if (scan->target != 0)
			{
				IObjRW* target = GetObjRW(scan->target);
				if (target == nullptr)
				{
					return static_cast<EQUIPMENT_RTYPE>(-5);
				}
				return static_cast<EQUIPMENT_RTYPE>(found->scan_cargo(target, scan->cargo) != 0 ? -5 : 0);
			}
		}
		break;

	case EQ_CLOAK:
		{
			CEqObj* eqobj = CObjectCast<CEqObj>(found);
			if (eqobj == nullptr)
			{
				return static_cast<EQUIPMENT_RTYPE>(-1);
			}

			CEquip* equip = eqobj->equipManager.FindFirst(EQUIP_CLOAK);
			if (equip == nullptr)
			{
				return static_cast<EQUIPMENT_RTYPE>(-2);
			}
			found->toggle_item(equip->GetID(), info->activate, 0);
			return static_cast<EQUIPMENT_RTYPE>(0);
		}

	case EQ_LIGHTS:
		{
			// The docking lights.
			CEqObj* eqobj = CObjectCast<CEqObj>(found);
			if (eqobj == nullptr)
			{
				return static_cast<EQUIPMENT_RTYPE>(-1);
			}

			CEquipTraverser traverser(EQUIP_LIGHT);
			for (CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr; equip = eqobj->equipManager.Traverse(traverser))
			{
				if (static_cast<CELightEquip*>(equip)->LightArch()->dockingLight)
				{
					found->toggle_item(equip->GetID(), info->activate, 0);
				}
			}
			return static_cast<EQUIPMENT_RTYPE>(0);
		}
	}
	return static_cast<EQUIPMENT_RTYPE>(-1);
}

int pub::SpaceObj::EnumerateCargo(const unsigned int& object, CargoEnumerator& enumerator)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	const CEqObj* eqobj = CObjectCast<CEqObj>(found);
	if (eqobj == nullptr)
	{
		return -2;
	}

	CEquipTraverser traverser(EQUIP_CARGO);
	for (const CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr; equip = eqobj->equipManager.Traverse(traverser))
	{
		const unsigned int good = Arch2Good(equip->EquipArch()->get_id());
		if (good != 0)
		{
			enumerator.cargo(good, static_cast<const CECargo*>(equip)->GetCount(), equip->GetID());
		}
	}
	return 0;
}

int pub::SpaceObj::GetCargoSpaceOccupied(const unsigned int& object, unsigned int& volume)
{
	volume = 0;
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	// (The original took any object for a ship.)
	CShip* ship = CObjectCast<CShip>(found);
	if (ship == nullptr)
	{
		return -1;
	}
	volume = static_cast<unsigned int>(ship->shiparch()->holdSize - ship->get_cargo_hold_remaining());
	return 0;
}

int pub::SpaceObj::GetScannerRange(unsigned int object, int& radar, int& cargo_scan)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	const CShip* ship = CObjectCast<CShip>(found);
	if (ship == nullptr)
	{
		return -1;
	}

	// As shipped: a ship without a scanner is -2.
	const CEScanner* scanner = static_cast<const CEScanner*>(ship->equipManager.FindFirst(EQUIP_SCANNER));
	if (scanner == nullptr)
	{
		return -2;
	}
	if (scanner->IsDestroyed())
	{
		return -3;
	}

	radar = static_cast<int>(scanner->GetRadarRange());
	cargo_scan = static_cast<int>(scanner->GetCargoScanRange());
	return 0;
}

int pub::SpaceObj::GetAtmosphereRange(const unsigned int& object, float& range)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	// A solar's atmosphere above its surface; 0 for anything else.
	CSolar* solar = CObjectCast<CSolar>(found);
	if (solar == nullptr)
	{
		range = 0.0f;
		return 0;
	}

	range = solar->atmosphereRange;
	if (range > 0.0f)
	{
		range -= solar->get_radius();
	}
	return 0;
}

int pub::SpaceObj::GetDockingTarget(const unsigned int& object, unsigned int& target)
{
	target = 0;
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	// The dock target, else the base.
	CEqObj* eqobj = CObjectCast<CEqObj>(found);
	if (eqobj != nullptr)
	{
		target = eqobj->dockTarget;
		if ((target & ID_MASK) == 0)
		{
			target = eqobj->base;
		}
	}
	return 0;
}

int pub::SpaceObj::GetTerminalInfo(const unsigned int& object, int index, TerminalInfo& info)
{
	if ((object & ID_MASK) == 0)
	{
		return -2;
	}

	GameObject* found = LiveObject(object);
	CEqObj* eqobj = found != nullptr ? CObjectCast<CEqObj>(found) : nullptr;
	if (eqobj == nullptr)
	{
		return -2;
	}

	const Archetype::EqObj* archetype = eqobj->eqobjarch();
	if (static_cast<unsigned int>(index) >= archetype->dockInfo.size())
	{
		return -3;
	}

	const Archetype::DockHardpointInfo& dock = archetype->dockInfo[index];
	CopyTruncated(info.hardpoint, sizeof(info.hardpoint), dock.hardpoint);
	info.type = dock.type;
	return 0;
}

int pub::SpaceObj::GetGoodID(const unsigned int& object, unsigned int& good)
{
	if ((object & ID_MASK) == 0)
	{
		return -2;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	CLoot* loot = CObjectCast<CLoot>(found);
	if (loot == nullptr)
	{
		return -1;
	}
	good = Arch2Good(loot->contentsArch->get_id());
	return 0;
}

int pub::SpaceObj::GetArchetypeID(const unsigned int& good, unsigned int& arch_id)
{
	arch_id = Good2Arch(good);
	return arch_id != 0 ? 0 : -2;
}

int pub::SpaceObj::GetJumpTarget(const unsigned int& object, unsigned int& system, unsigned int& object_id)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	// A jump gate, hole or airlock.
	CSolar* solar = CObjectCast<CSolar>(found);
	if (solar == nullptr || solar->type != (solar->type & OBJ_GATES))
	{
		return -1;
	}
	system = solar->jumpSystem;
	object_id = solar->jumpObject;
	return 0;
}

int pub::SpaceObj::Activate(const unsigned int& object, bool active, int index)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found;
	StarSystem* system;
	if (!FindLiveObject(object, found, system))
	{
		return -2;
	}

	// An airlock is not deactivated.
	unsigned int type;
	found->get_type(type);
	if (!active && (type & OBJ_AIRLOCK_GATE) != 0)
	{
		return 0;
	}
	return system->activate(found, active, index) ? 0 : -3;
}

int pub::SpaceObj::RequestSpaceScript(const unsigned int& object, const Vector& position, const int& kind, unsigned int client,
	const char* script)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	FLPACKET_REQUESTSPACESCRIPT info;
	info.unknown000 = object;
	info.unknown108 = position;
	info.unknown114 = kind;
	CopyTruncated(info.script, sizeof(info.script), script);
	pClient->Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(client, info);
	return 0;
}

int pub::SpaceObj::GetEmptyPos(const unsigned int& system, const Transform& transform, const float& radius, const float& range,
	const PosSelectionType& type, Vector& position)
{
	if (radius < 0.0f || range < 0.0f)
	{
		return -4;
	}

	// Random points on a circle (or in a box) of the radius around the
	// transform, doubled until one is 'range' away from every object near.
	int result = -4;
	float distance = radius;
	bool found;
	do
	{
		unsigned int ids[1024];
		unsigned int count = 0;
		StarSystem* starSystem = FindStarSystem(system);
		if (starSystem != nullptr)
		{
			count = starSystem->find_objects(ids, 1024, transform.translation, distance, OBJ_ALL);
		}
		if (count == 0)
		{
			// None near: the planets of the system, wherever they are.
			starSystem = FindStarSystem(system);
			if (starSystem != nullptr)
			{
				count = starSystem->find_objects(ids, 1024, transform.translation, EVERYWHERE, OBJ_PLANET);
			}
		}

		found = false;
		for (int tries = 0; tries < 10 && !found; tries++)
		{
			Vector offset;
			switch (type)
			{
			case 0:
				{
					const double angle = rand() * (1.0f / 32768.0f) * (2.0 * PI);
					offset = Vector(static_cast<float>(cos(angle) * distance), static_cast<float>(sin(angle) * distance), 0.0f);
				}
				break;

			case 1:
				{
					const double angle = rand() * (1.0f / 32768.0f) * (2.0 * PI);
					offset = Vector(0.0f, static_cast<float>(cos(angle) * distance), static_cast<float>(sin(angle) * distance));
				}
				break;

			case 2:
				{
					const double angle = rand() * (1.0f / 32768.0f) * (2.0 * PI);
					offset = Vector(static_cast<float>(cos(angle) * distance), 0.0f, static_cast<float>(sin(angle) * distance));
				}
				break;

			case 3:
				{
					const double z = rand() * (1.0f / 32768.0f);
					const double y = rand() * (1.0f / 32768.0f);
					const double x = rand() * (1.0f / 32768.0f);
					offset = Vector(static_cast<float>(distance * x), static_cast<float>(distance * y), static_cast<float>(distance * z));
				}
				break;

			default:
				return result;
			}

			position = transform * offset;
			found = true;
			result = 0;

			// Clear of every object (a planet: of its atmosphere).
			for (unsigned int i = 0; i < count; i++)
			{
				unsigned int objectType;
				float objectRadius;
				Vector center;
				GetType(ids[i], objectType);
				if ((objectType & OBJ_PLANET) != 0)
				{
					GetBurnRadius(ids[i], objectRadius, center);
				}
				else
				{
					GetRadius(ids[i], objectRadius, center);
				}

				if ((position - center).magnitude() - objectRadius - range <= 0.0f)
				{
					found = false;
					result = -1;
					break;
				}
			}
		}

		distance += distance;
	}
	while (!found);

	return result;
}

int pub::SpaceObj::IsPosEmpty(const unsigned int& system, const Vector& position, const float& radius, bool& empty)
{
	// Empty if no object is within the radius, and the position is out of the
	// planets' atmospheres.
	empty = true;
	StarSystem* starSystem = FindStarSystem(system);
	if (starSystem == nullptr)
	{
		return -1;
	}

	unsigned int ids[1024];
	if (starSystem->find_objects(ids, 1024, position, radius, OBJ_ALL) != 0)
	{
		empty = false;
		return 0;
	}

	const unsigned int count = starSystem->find_objects(ids, 1024, position, EVERYWHERE, OBJ_PLANET);
	for (unsigned int i = 0; i < count; i++)
	{
		float objectRadius;
		Vector center;
		GetBurnRadius(ids[i], objectRadius, center);
		if ((position - center).magnitude() - objectRadius <= 0.0f)
		{
			empty = false;
			break;
		}
	}
	return 0;
}

int pub::SpaceObj::JumpIn(const unsigned int& ship, const unsigned int& gate)
{
	// The ship comes out of the gate (into the gate's system).
	if ((ship & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* object;
	StarSystem* system;
	if (!FindLiveObject(ship, object, system))
	{
		return -2;
	}

	GameObject* gateObject;
	StarSystem* gateSystem;
	if (!FindLiveObject(gate, gateObject, gateSystem))
	{
		return -3;
	}

	PhySys::CreateParms parms;
	if (system == nullptr)
	{
		TakeHomelessObject(object, parms);
	}
	else if (gateSystem != system)
	{
		system->remove_ship(object, &parms);
	}

	Vector position;
	Matrix orientation;
	static_cast<Solar*>(gateObject)->get_arrival_point(object, position, orientation);

	if (gateSystem != system)
	{
		gateSystem->add_ship(object, &parms, position, orientation);
	}
	gateSystem->jump_in(object, gateObject, position, orientation);
	return 0;
}

int pub::SpaceObj::Relocate(const unsigned int& object, const unsigned int& system, const Vector& position, const Matrix& orientation)
{
	// Into another system (or none: the object waits for one), or to
	// another place of its own.
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found;
	StarSystem* from;
	if (!FindLiveObject(object, found, from))
	{
		return -2;
	}

	StarSystem* to = (system & ID_MASK) != 0 ? FindStarSystem(system) : nullptr;

	PhySys::CreateParms parms;
	if (from == nullptr)
	{
		TakeHomelessObject(found, parms);
	}
	else if (to != from)
	{
		from->remove_ship(found, &parms);
	}

	if (to == nullptr)
	{
		AddHomelessObject(found, parms);
	}
	else if (to != from)
	{
		to->add_ship(found, &parms, position, orientation);
		CShip* ship = CObjectCast<CShip>(found);
		if (ship != nullptr)
		{
			ship->set_control_exclusion(0);
		}
	}
	else
	{
		found->cobj->beam_object(position, orientation, false);
	}
	return 0;
}

int pub::SpaceObj::Launch(const unsigned int& ship, const unsigned int& from, int dock)
{
	if ((ship & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* object;
	StarSystem* system;
	if (!FindLiveObject(ship, object, system))
	{
		return -2;
	}

	GameObject* base;
	StarSystem* baseSystem;
	if (!FindLiveObject(from, base, baseSystem))
	{
		return -3;
	}

	// Into the system of the dock first. (The original did not look for an
	// object in no system.)
	if (baseSystem != system)
	{
		PhySys::CreateParms parms;
		if (system == nullptr)
		{
			TakeHomelessObject(object, parms);
		}
		else
		{
			system->remove_ship(object, &parms);
		}

		Matrix orientation;
		orientation.set_identity();
		baseSystem->add_ship(object, &parms, Vector(0.0f, 0.0f, 0.0f), orientation);
	}

	baseSystem->launch(dynamic_cast<Ship*>(object), dynamic_cast<EqObj*>(base), dock);
	return 0;
}

int pub::SpaceObj::DockRequest(const unsigned int& ship, const unsigned int& target)
{
	IObjRW* object = GetObjRW(ship);
	if (object == nullptr)
	{
		return 0;
	}
	return object->request_event(REQUEST_DOCK, target, DOCK_REQUEST_PARAM, 1, nullptr);
}

int pub::SpaceObj::Dock(const unsigned int& ship, const unsigned int& target, int dock, DOCK_HOST_RESPONSE response)
{
	// A controller's answer to a dock request: the ship's requester hears of
	// it, the docking lights go on (or off), the ship's followers are told and
	// the host watches the ship on its way to the dock (-1: no longer). 3:
	// queued - nothing changes yet.
	if ((ship & ID_MASK) == 0)
	{
		return -4;
	}

	int result = -2;
	GameObject* object = LiveObject(ship);
	if (object != nullptr)
	{
		// (The original took any object for a ship.)
		Ship* shipObject = dynamic_cast<Ship*>(object);
		if (shipObject != nullptr && shipObject->requestPending)
		{
			shipObject->request_response(REQUEST_DOCK, response, dock);
			result = 0;
		}

		EQInfo lights;
		lights.type = EQ_LIGHTS;
		lights.activate = response == 4 || response == 3;
		lights.unknown08 = 0;
		ActivateEquipment(ship, &lights);

		if (response == 3)
		{
			return result;
		}

		CShip* cship = CObjectCast<CShip>(object);
		if (cship != nullptr)
		{
			for (const Watcher<IObjRW>& watcher : cship->followers)
			{
				IObjRW* follower = watcher.get();
				IBehaviorManager* behavior = follower != nullptr ? GetBehaviorManager(follower) : nullptr;
				IObjRW* host = behavior != nullptr ? GetObjRW(target) : nullptr;
				if (host != nullptr)
				{
					DockMessage message;
					message.ship = ship;
					message.target = target;
					host->get_type(message.targetType);
					message.docking = dock != -1;

					IBehaviorManager::Message notify;
					notify.type = BEHAVIOR_MSG_DOCK;
					notify.data = &message;
					behavior->receive(notify);
				}
			}
		}
	}

	if (response == 3)
	{
		return result;
	}

	// (The original took any object for one with docks.)
	EqObj* host = dynamic_cast<EqObj*>(LiveObject(target));
	if (host == nullptr)
	{
		return -3;
	}

	if (dock >= 0)
	{
		host->add_docking(dock, ship);
	}
	else
	{
		host->remove_docking(dock, ship);
	}
	return 0;
}

int pub::SpaceObj::InstantDock(const unsigned int& ship, const unsigned int& target, int dock)
{
	// The ship is at the dock at once: through a gate, or it lands (moors).
	// As shipped: -2 whether it docked or not.
	if ((ship & ID_MASK) == 0 || (target & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* object = LiveObject(ship);
	if (object == nullptr)
	{
		return -2;
	}

	// (The original took any object for a ship.)
	Ship* shipObject = dynamic_cast<Ship*>(object);
	if (shipObject == nullptr)
	{
		return -2;
	}

	GameObject* hostObject = nullptr;
	StarSystem* system = nullptr;
	FindLiveObject(target, hostObject, system);

	EqObj* host = dynamic_cast<EqObj*>(hostObject);
	if (host == nullptr)
	{
		return -2;
	}

	const unsigned int type = host->get_object_type();
	if (type == (type & OBJ_GATES))
	{
		system->jump_out(shipObject, host);
		return -2;
	}

	CEqObj* eqobj = host->ceqobj();
	const int dockType = eqobj->eqobjarch()->dockInfo[dock].type;
	const bool lands = !(dockType == 3 || dockType == 4 || dockType == 5);
	system->queue_dock(shipObject, host, eqobj->dockTarget, lands);
	return -2;
}

int pub::SpaceObj::FormationResponse(const unsigned int& ship, FORMATION_RTYPE response)
{
	if ((ship & ID_MASK) == 0)
	{
		return -4;
	}

	// (The original took any object for a ship.)
	Ship* object = dynamic_cast<Ship*>(LiveObject(ship));
	if (object == nullptr)
	{
		return -2;
	}
	object->request_response(REQUEST_FORMATION, response, 0);
	return 0;
}

int pub::SpaceObj::LaneResponse(const unsigned int& ship, int response)
{
	if ((ship & ID_MASK) == 0)
	{
		return -4;
	}

	// (The original took any object for a ship.)
	Ship* object = dynamic_cast<Ship*>(LiveObject(ship));
	if (object == nullptr)
	{
		return -2;
	}
	object->request_response(REQUEST_LANE, response, 0);
	return 0;
}

int pub::SpaceObj::GetRelativeHealth(const unsigned int& object, float& health)
{
	health = 0.0f;
	if (object == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(object);
	if (found == nullptr)
	{
		return -2;
	}
	found->get_status(health);
	return 0;
}

int pub::SpaceObj::SetRelativeHealth(const unsigned int& object, float health)
{
	if (health < 0.0f || health > 1.0f || object == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}
	found->set_relative_health(health);
	return 0;
}

int pub::SpaceObj::GetHealth(const unsigned int& object, float& hit_pts, float& max_hit_pts)
{
	max_hit_pts = 0.0f;
	hit_pts = 0.0f;
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(object);
	if (found == nullptr)
	{
		return -2;
	}
	found->get_status(hit_pts, max_hit_pts);
	return 0;
}

int pub::SpaceObj::GetShieldHealth(const unsigned int& object, float& health, float& max_health, bool& online)
{
	if ((object & ID_MASK) == 0)
	{
		return -4;
	}

	IObjRW* found = GetObjRW(object);
	if (found == nullptr)
	{
		return -2;
	}
	found->get_shield_status(health, max_health, online);
	return 0;
}

int pub::SpaceObj::GetTradelaneNextAndPrev(const unsigned int& ring, unsigned int& next, unsigned int& prev)
{
	if ((ring & ID_MASK) == 0)
	{
		return -4;
	}

	GameObject* found = LiveObject(ring);
	if (found == nullptr)
	{
		return -2;
	}

	CSolar* solar = CObjectCast<CSolar>(found);
	if (solar == nullptr)
	{
		return -1;
	}
	next = solar->nextRing;
	prev = solar->prevRing;
	return 0;
}

int pub::SpaceObj::LightFuse(const unsigned int& object, const char* fuse, float delay)
{
	if (object == 0)
	{
		return -4;
	}

	// (As shipped: any object is taken for one with fuses.)
	EqObj* found = static_cast<EqObj*>(LiveObject(object));
	if (found == nullptr)
	{
		return -2;
	}
	return found->light_fuse(0, ID_String(fuse), SUBOBJ_ID_NONE, delay, -1.0f) ? 0 : -4;
}

//-----------------------------------------------------------------------------
// pub::System
//-----------------------------------------------------------------------------

int pub::System::LoadSystem(const unsigned int& system)
{
	StarSystem* starSystem = FindStarSystem(system);
	if (starSystem == nullptr)
	{
		return -1;
	}

	// Loads its objects (no player comes in).
	starSystem->enter(0);
	return 0;
}

int pub::System::ScanObjects(const unsigned int& system, unsigned int* const objects, unsigned int max_objects, const Vector& position,
	float radius, unsigned int types, unsigned int& count)
{
	count = 0;
	StarSystem* starSystem = FindStarSystem(system);
	if (starSystem == nullptr)
	{
		return -2;
	}
	count = starSystem->find_objects(objects, max_objects, position, radius, types);
	return 0;
}

int pub::System::EnumerateZones(const unsigned int& system, ZoneEnumerator& enumerator)
{
	// Each zone with the system file's reader at the zone's section.
	const Universe::ISystem* universeSystem = Universe::get_system(system);
	if (universeSystem == nullptr)
	{
		return -2;
	}

	char file[MAX_PATH];
	Universe::get_filename(file, universeSystem->get_file());
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return -2;
	}

	for (const Universe::ISystem::Zone& zone : *universeSystem->get_zones())
	{
		ini.set_state(zone.state);
		enumerator.zone(zone.zone->get_id(), ini);
	}
	return 0;
}

int pub::System::EnumerateConnections(const unsigned int& system, ConnectionEnumerator& enumerator, ConnectionType type)
{
	// The jump gates (type 1), the jump holes (2) or both (0). (At most the
	// ten the enumerator holds; the original wrote past them.)
	const Universe::ISystem* universeSystem = Universe::get_system(system);
	if (universeSystem == nullptr)
	{
		return -2;
	}

	const int count = universeSystem->get_connection_count();
	for (int i = 0; i < count; i++)
	{
		Universe::ISystem::Connection connection;
		universeSystem->get_connection(i, connection);
		if (type != 0 && (type > 2 || connection.type != static_cast<int>(type)))
		{
			continue;
		}
		if (enumerator.count >= sizeof(enumerator.object) / sizeof(enumerator.object[0]))
		{
			break;
		}

		enumerator.system[enumerator.count] = connection.object;
		enumerator.destination[enumerator.count] = connection.destination;
		enumerator.object[enumerator.count] = connection.gate;
		enumerator.position[enumerator.count] = connection.position;
		enumerator.count++;
	}
	return 0;
}

int pub::System::Find(const unsigned int& system, const char* nickname, unsigned int& object)
{
	if (nickname == nullptr || nickname[0] == 0 || (system & ID_MASK) == 0)
	{
		return -4;
	}

	StarSystem* starSystem = FindStarSystem(system);
	if (starSystem == nullptr)
	{
		return -2;
	}

	GameObject* found = starSystem->find_solar(CreateID(nickname));
	if (found == nullptr)
	{
		return -3;
	}
	object = found->get_id();
	return 0;
}

int pub::System::EnumerateObjects(const unsigned int& system, SysObjEnumerator& enumerator)
{
	// The objects of the system file, until the enumerator says stop.
	const Universe::ISystem* universeSystem = Universe::get_system(system);
	if (universeSystem == nullptr)
	{
		return -2;
	}

	const int count = universeSystem->get_object_count();
	for (int i = 0; i < count; i++)
	{
		Universe::ISystem::Object object;
		universeSystem->get_object(i, object);

		SysObj info;
		strncpy(info.nickname, object.nickname.data, sizeof(info.nickname));
		info.position = object.position;
		info.archID = object.archID;
		info.idsName = object.idsName;
		info.idsInfo = object.idsInfo;
		strncpy(info.reputation, object.reputation.data, sizeof(info.reputation));
		info.dockWith = object.dockWith;
		info.gotoSystem = object.gotoSystem;
		info.system = system;
		if (!enumerator(info))
		{
			break;
		}
	}
	return 0;
}

int pub::System::InZones(unsigned int system, const Vector& position, float radius, unsigned int* const zones, unsigned int max_zones,
	unsigned int& count)
{
	count = 0;
	if (radius < 0.0f)
	{
		return -4;
	}

	const Universe::ISystem* universeSystem = Universe::get_system(system);
	if (universeSystem == nullptr)
	{
		return -2;
	}

	const Geometry::Sphere sphere(position, radius);
	auto found = std::make_unique<ISpatialPartition::Result<0x800>>();
	universeSystem->get_zone_tree()->query(sphere, *found);
	for (unsigned int i = 0; i < found->count && count < max_zones; i++)
	{
		const Universe::IZone* zone = reinterpret_cast<const Universe::IZone*>((*found)[i]);
		if (!SphereCull(sphere, zone))
		{
			zones[count++] = zone->get_id();
		}
	}
	return 0;
}

int pub::System::InZones(unsigned int system, const Transform& eye, float fov, float near_plane, float far_plane, unsigned int* const zones,
	unsigned int max_zones, unsigned int& count)
{
	count = 0;
	const Universe::ISystem* universeSystem = Universe::get_system(system);
	if (universeSystem == nullptr)
	{
		return -2;
	}

	const Geometry::Frustum frustum(eye, fov, near_plane, far_plane);
	auto found = std::make_unique<ISpatialPartition::Result<0x800>>();
	universeSystem->get_zone_tree()->query(frustum, *found);
	for (unsigned int i = 0; i < found->count && count < max_zones; i++)
	{
		const Universe::IZone* zone = reinterpret_cast<const Universe::IZone*>((*found)[i]);
		if (!FrustumCull(frustum, zone))
		{
			zones[count++] = zone->get_id();
		}
	}
	return 0;
}

int pub::System::GetNestedProperties(const unsigned int& system, const Vector& position, unsigned long& properties)
{
	const Universe::ISystem* universeSystem = Universe::get_system(system);
	if (universeSystem == nullptr)
	{
		return -2;
	}
	properties = universeSystem->get_nested_properties(Geometry::Sphere(position, 0.0f));
	return 0;
}

int pub::System::GetName(unsigned int system, unsigned int& name)
{
	name = 0;
	const Universe::ISystem* universeSystem = Universe::get_system(system);
	if (universeSystem == nullptr)
	{
		return -2;
	}
	name = universeSystem->get_name();
	return 0;
}

//-----------------------------------------------------------------------------
// pub::Zone
//-----------------------------------------------------------------------------

bool pub::Zone::VerifyId(unsigned int zone)
{
	return Universe::get_zone(zone) != nullptr;
}

unsigned int pub::Zone::GetId(unsigned int system, const char* nickname)
{
	const Universe::IZone* zone = Universe::get_zone(system, nickname);
	return zone != nullptr ? zone->get_id() : 0;
}

unsigned int pub::Zone::GetSystem(unsigned int zone)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	return found != nullptr ? found->get_system() : 0;
}

int pub::Zone::GetPopulation(unsigned int zone, const weighted_vector<unsigned int>*& population)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	if (found == nullptr)
	{
		population = nullptr;
		return -2;
	}
	population = found->get_population();
	return 0;
}

Vector pub::Zone::GetPos(unsigned int zone)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	return found != nullptr ? found->get_position() : Vector(0.0f, 0.0f, 0.0f);
}

int pub::Zone::GetOrientation(const unsigned int& zone, Matrix& orientation)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	if (found == nullptr)
	{
		return -2;
	}
	orientation = found->get_orientation();
	return 0;
}

float pub::Zone::GetRadius(unsigned int zone)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	return found != nullptr ? found->get_radius() : 0.0f;
}

int pub::Zone::GetSize(unsigned int zone, Vector& size)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	if (found == nullptr)
	{
		return -2;
	}
	size = found->get_size();
	return 0;
}

int pub::Zone::GetShape(unsigned int zone, ZoneShape& shape)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	if (found == nullptr)
	{
		shape = static_cast<ZoneShape>(0);
		return -2;
	}
	shape = found->get_shape();
	return 0;
}

float pub::Zone::ClassifyPoint(unsigned int zone, const Vector& position)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	return found != nullptr ? found->classify_point(position) : 1.0f;
}

bool pub::Zone::InZone(unsigned int zone, const Vector& position, float radius)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	return found != nullptr && found->in_zone(position, radius);
}

float pub::Zone::GetDistance(unsigned int zone, const Vector& position)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	return found != nullptr ? found->get_distance(position) : 0.0f;
}

bool pub::Zone::Intersect(unsigned int zone, const Vector& from, const Vector& to, Vector& intersection)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	return found != nullptr && found->intersect(from, to, intersection);
}

int pub::Zone::GetProperties(unsigned int zone, unsigned long& properties)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	if (found == nullptr)
	{
		return -2;
	}
	properties = found->get_properties();
	return 0;
}

int pub::Zone::GetLootableInfo(unsigned int zone, ID_String& loot, ID_String& crate, int& difficulty, int& min_count, int& max_count)
{
	loot.clear();
	crate.clear();
	max_count = 0;
	min_count = 0;
	difficulty = 0;

	const Universe::IZone* found = Universe::get_zone(zone);
	if (found == nullptr)
	{
		return -2;
	}

	const CmnAsteroid::LootableZone* lootable = found->get_lootable();
	if (lootable != nullptr)
	{
		loot = lootable->asteroidLootCommodity;
		crate = lootable->dynamicLootCommodity;
		difficulty = lootable->asteroidLootDifficulty;
		min_count = lootable->asteroidLootCountMin;
		max_count = lootable->asteroidLootCountMax;
	}
	return 0;
}

int pub::Zone::GetName(unsigned int zone, unsigned int& name)
{
	const Universe::IZone* found = Universe::get_zone(zone);
	if (found == nullptr)
	{
		return -2;
	}
	name = found->get_name();
	return 0;
}

//-----------------------------------------------------------------------------
// pub::Phantom
//-----------------------------------------------------------------------------
//
// A phantom is a volume of a system that reports the objects of its types
// that come in and go out (to the controllers, once a frame). Its handle is
// its listener. While the messages are being sent the phantoms do not
// change (-5).

int pub::Phantom::Create(unsigned int system, const Vector& size, const Vector& position, const Matrix& orientation, unsigned int types,
	void*& phantom)
{
	if (phantomsUpdating)
	{
		return -5;
	}
	if (size.x <= 0.0f || size.y <= 0.0f || size.z <= 0.0f || (system & ID_MASK) == 0)
	{
		return -4;
	}

	::Phantom::Listener* listener = new ::Phantom::Listener;
	PhySys::PhantomParms parms;
	parms.position = position;
	parms.system = system;
	parms.unmoveable = true;
	parms.orientation = orientation;
	parms.callback = listener;
	listener->types = types;
	listener->system = system;
	PhySys::CreatePhantom(parms, size, listener->phantom);
	phantom = listener;
	phantoms.push_back(listener);
	return 0;
}

int pub::Phantom::Create(unsigned int system, float radius, const Vector& position, unsigned int types, void*& phantom)
{
	if (phantomsUpdating)
	{
		return -5;
	}
	if (radius <= 0.0f || (system & ID_MASK) == 0)
	{
		return -4;
	}

	::Phantom::Listener* listener = new ::Phantom::Listener;
	PhySys::PhantomParms parms;
	parms.position = position;
	parms.system = system;
	parms.unmoveable = true;
	parms.callback = listener;
	listener->types = types;
	listener->system = system;
	PhySys::CreatePhantom(parms, radius, listener->phantom);
	phantom = listener;
	phantoms.push_back(listener);
	return 0;
}

int pub::Phantom::Destroy(void* phantom)
{
	if (phantomsUpdating)
	{
		return -5;
	}

	auto it = FindPhantom(phantom);
	if (it == phantoms.end())
	{
		return -2;
	}

	PhySys::DestroyPhantom((*it)->phantom);
	delete *it;
	phantoms.erase(it);
	return 0;
}

int pub::Phantom::SetActive(void* phantom, bool active)
{
	if (phantomsUpdating)
	{
		return -5;
	}

	auto it = FindPhantom(phantom);
	if (it == phantoms.end())
	{
		return -2;
	}
	PhySys::SetCollisionStatePhantom((*it)->phantom, active);
	return 0;
}

int pub::Phantom::Attach(const unsigned int& object, void* phantom)
{
	if (phantomsUpdating)
	{
		return -5;
	}

	GameObject* found = LiveObject(object);
	if (found == nullptr)
	{
		return -2;
	}

	auto it = FindPhantom(phantom);
	if (it == phantoms.end())
	{
		return -3;
	}
	return PhySys::AttachPhantom(found->cobj, (*it)->phantom) == 0 ? 0 : -1;
}

int pub::Phantom::Detach(void* phantom)
{
	if (phantomsUpdating)
	{
		return -5;
	}

	auto it = FindPhantom(phantom);
	if (it == phantoms.end())
	{
		return -2;
	}
	return PhySys::DetachPhantom((*it)->phantom) == 0 ? 0 : -1;
}
