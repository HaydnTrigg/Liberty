#include <vector>

#include <Common/AIOps.h>
#include <Common/Archetype.h>
#include <Common/BehaviorTypes.h>
#include <Common/CArchGroup.h>
#include <Common/CECargo.h>
#include <Common/CEqObj.h>
#include <Common/CEquip.h>
#include <Common/CGuided.h>
#include <Common/CLoot.h>
#include <Common/CMine.h>
#include <Common/CCounterMeasure.h>
#include <Common/CObject.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/CSolar.h>
#include <Common/Common.h>
#include <Common/CostumeHint.h>
#include <Common/DamageEntry.h>
#include <Common/DamageList.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/EquipDescVector.h>
#include <Common/FmtStr.h>
#include <Common/IBehaviorManager.h>
#include <Common/ID_String.h>
#include <Common/Loadout.h>
#include <Common/ObjectType.h>
#include <Common/PhySys.h>
#include <Common/Reputation.h>
#include <Common/SubObjectID.h>
#include <Common/TString.h>
#include <Core/TempStr.h>
#include <Server/FLNetTypes.h>
#include <x86math/3dMath.h>

#include "cmn/ShapeDB.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "gf/ScriptSequence.h"
#include "nn/NN_Chat.h"
#include "nn/NN_Messaging.h"
#include "nn/NN_MissionMessage.h"
#include "nn/NN_NavMap.h"
#include "nn/NN_StoryStar.h"
#include "nn/Player.h"
#include "nn/PlayerStats.h"
#include "space/ClientHandlers.h"
#include "space/CliLauncher.h"
#include "space/CliTractor.h"
#include "space/CounterMeasure.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/HUD_Comm.h"
#include "space/IClientImpl.h"
#include "space/Loot.h"
#include "space/Mine.h"
#include "space/Munition.h"
#include "space/ObjDB.h"
#include "space/Solar.h"
#include "space/Space.h"
#include "space/StarSys.h"
#include "space/TradeLane.h"
#include "space/WeaponGroups.h"
#include "space/radio.h"

/*
 * space/IClientS.cpp
 *
 * The space-side handlers of the client interface (IClientPlayer.cpp has the
 * player-side ones): the objects of space made, updated, damaged and
 * destroyed as the server reports them, the ships' weapons, tractors, trade
 * lanes, docking, launching and system switches, the comm messages, the AI
 * directives for the player's ship - and the small packets that are passed
 * on to the neural net's windows, the HUD or the player's state.
 *
 * In single player the server's objects live in the same Common.dll: the
 * client finds the server's object by its id and puts its own on top. In a
 * multiplayer game the client makes the Common.dll object itself from the
 * packet, and PhySys's remote control moves it as the server's updates come.
 */

namespace
{
	// The behaviour manager's event of a ship leaving the system through a
	// solar (BehaviorEvent: "an object is gone"); its data.
	const int BEHAVIOR_EVENT_SWITCH_OUT = 3;

	struct SwitchOutEvent
	{
		unsigned int gate;				// the solar the ship leaves through
		unsigned int gateType;			// its object type
		unsigned int ship;
	};

	// FLPACKET_CREATELOOT::unknown04: the loot was jettisoned by its owner.
	const unsigned int LOOT_JETTISONED = 1;

	// BaseHint::type of a CostumeHint.
	const unsigned int HINT_COSTUME = 1;

	// FLPACKET_SETDIRECTIVE::kind.
	enum DirectiveKind
	{
		DIRECTIVE_CANCEL = 0,
		DIRECTIVE_DELAY = 1,
		DIRECTIVE_DOCK = 2,
		DIRECTIVE_FOLLOW = 3,
		DIRECTIVE_GOTO = 4,
		DIRECTIVE_IDLE = 5,
	};

	// IDirectiveInfo::kind: no directive / a behaviour picked for it.
	const int DIRECTIVE_INFO_NONE = 0;
	const int DIRECTIVE_INFO_BEHAVIOR = 1;

	// How far along its direction a launcher shown firing for another
	// object aims.
	const float LAUNCH_AIM_DISTANCE = 1e10f;

	// The equipment of a ship or solar: its loadout's, then the packet's
	// items.
	EquipDescVector EquipmentOf(const CEqObjCreateInfo& info)
	{
		EquipDescVector equipment;
		if (info.unknown6C)
		{
			equipment = Loadout::Get(info.unknown6C)->equipment;
		}
		for (const EquipDesc& item : info.equipment.equip)
		{
			equipment.equip.push_back(item);
		}
		return equipment;
	}

	// The launcher of another object than the player's ship that dropped or
	// launched a projectile shows the shot, aimed far along the direction.
	void ShowLaunch(unsigned int owner, unsigned short launcher, const Vector& position, const Vector& direction)
	{
		if (owner == 0 || Space_IsPlayerShip(owner))
		{
			return;
		}

		GameObject* object = ObjDB_FindByID(owner, OBJDB_ANY);
		if (CEqObj::cast(object) == nullptr)
		{
			return;
		}

		CliLauncher* dropper = static_cast<CliLauncher*>(static_cast<EquippedObj*>(object)->get_client_equip(launcher));
		if (dropper != nullptr && dropper->equip != nullptr)
		{
			dropper->fired(direction * LAUNCH_AIM_DISTANCE + position);
		}
	}

	// The player's behaviour manager hears the event (when there is a player's
	// ship with one).
	void TellPlayerBehavior(int type, const void* data)
	{
		GameObject* player = Space_GetPlayer();
		if (player == nullptr)
		{
			return;
		}

		IBehaviorManager* behavior = CEqObj::cast(player)->get_behavior_interface();
		if (behavior != nullptr)
		{
			IBehaviorManager::Message message;
			message.type = type;
			message.data = data;
			behavior->receive(message);
		}
	}
}

// ---- Objects made -----------------------------------------------------------

void IClientImpl::Send_FLPACKET_SERVER_CREATESOLAR(unsigned int client, CSolarCreateInfo& info)
{
	// A solar made while physics runs. Single player: the server's object
	// found by id; multiplayer: the archetype's object made and set up from
	// the packet.
	if (!PhySys::AnyActive())
	{
		return;
	}

	Solar* solar = new Solar;
	EquipDescVector equipment = EquipmentOf(info);

	if (SinglePlayer())
	{
		if (!solar->find_cobject(info.id))
		{
			GENERAL_WARNING(TEMPSTR("SolarCreate - CObject %d not found.", info.id));
			delete solar;
			return;
		}
	}
	else
	{
		Archetype::Solar* arch = Archetype::GetSolar(info.archID);
		arch->load();
		solar->make_cobject(arch);
		arch->Release();

		CSolar::CreateParms parms;
		parms.id = info.id;
		parms.objectDB = clientObjDB;
		parms.hitPts = static_cast<float>(info.hitPts);
		parms.base = info.base;
		parms.dockBase = info.base;
		parms.ownerPlayer = 0;
		parms.position = info.pos;
		parms.orientation = Matrix(info.orientation);
		parms.vibe = info.vibe;
		parms.voiceID = info.voiceID;
		parms.costume = info.costume;
		parms.equipment = equipment;
		parms.collisionGroups = info.collisionGroups;
		parms.destructible = info.destructible;
		parms.dynamic = true;
		parms.nickname.id = parms.id;
		CSolar::cast(solar)->init(parms);
	}

	CSolar* csolar = CSolar::cast(solar);
	csolar->get_archetype()->cliObj->load(true);
	ShapeDB_LoadEquipment(equipment, true);
	ShapeDB_HookUpInstanceMaterials(csolar->get_index());
	solar->on_created();
	solar->set_listed(clientID, info.flagged);
	ObjDB_Add(solar, false);
	csolar->enable_collisions_r(true);

	// On line, a solar made where the player's ship is moves the ship out
	// above or below it, the two physical radii apart.
	GameObject* player = Space_GetPlayer();
	if (SinglePlayer() || player == nullptr)
	{
		return;
	}

	Vector solarCenter = solar->get_position();
	float solarRadius = 0.0f;
	solar->get_physical_radius(solarRadius, solarCenter);
	Vector playerCenter = player->get_position();
	float playerRadius = 0.0f;
	player->get_physical_radius(playerRadius, playerCenter);

	const float distance = playerRadius + solarRadius;
	if ((solarCenter - playerCenter).magnitude_squared() < distance * distance)
	{
		Vector position = solarCenter;
		if (solarCenter.y < playerCenter.y)
		{
			position.y = solarCenter.y + playerRadius + solarRadius;
		}
		else
		{
			position.y = solarCenter.y - distance;
		}

		CShip* ship = CShip::cast(player->cobj);
		if (ship != nullptr)
		{
			ship->beam_object(position, player->get_orientation(), false);
		}
	}
}

void IClientImpl::Send_FLPACKET_SERVER_CREATESHIP(unsigned int client, CShipCreateInfo& info)
{
	// A ship made while physics runs. Single player: the server's object
	// found by id; multiplayer: the archetype's object made, set up from the
	// packet and moved by PhySys's remote control.
	if (!PhySys::AnyActive())
	{
		return;
	}

	Ship* ship = new Ship;
	EquipDescVector equipment = EquipmentOf(info);

	if (SinglePlayer())
	{
		if (!ship->find_cobject(info.id))
		{
			GENERAL_WARNING(TEMPSTR("ShipCreate - CObject %d not found.", info.id));
			delete ship;
			return;
		}

		// As shipped: a flagged ship is listed here and once more below.
		if (info.flagged)
		{
			ship->set_listed(clientID, 1);
		}
	}
	else
	{
		Archetype::Ship* arch = Archetype::GetShip(info.archID);
		arch->load();
		ship->make_cobject(arch);
		arch->Release();

		CShip::CreateParms parms;
		parms.id = info.id;
		parms.objectDB = clientObjDB;
		parms.ownerPlayer = info.ownerPlayer;
		parms.hitPts = static_cast<float>(info.hitPts);
		parms.position = info.pos;
		parms.orientation = Matrix(info.orientation);
		parms.velocity = info.velocity;
		parms.angularVelocity = info.angularVelocity;
		parms.vibe = info.vibe;
		parms.rank = info.rank;
		parms.voiceID = info.voiceID;
		parms.costume = info.costume;
		parms.equipment = equipment;
		parms.collisionGroups = info.collisionGroups;
		parms.groupName = info.groupName;
		parms.base = info.base;
		if (info.flagged)
		{
			parms.flaggedFor = clientID;
		}
		parms.usingTradelane = info.usingTradelane;

		CShip* cship = CShip::cast(ship);
		cship->init(parms);
		cship->groupID = info.groupID;
		PhySys::RCBegin(cship, info.pos, info.velocity, info.orientation, info.angularVelocity);
	}

	CShip* cship = CShip::cast(ship);
	cship->get_archetype()->cliObj->load(true);
	ShapeDB_LoadEquipment(equipment, true);
	ShapeDB_HookUpInstanceMaterials(cship->get_index());
	ship->on_created();
	ship->set_listed(clientID, info.flagged);
	ObjDB_Add(ship, false);

	// On line a reputation with a second name but no name of its own gets the
	// text of that name.
	if (!SinglePlayer())
	{
		FmtStr firstName;
		FmtStr secondName;
		const unsigned short* name = nullptr;
		Reputation::Vibe::GetName(info.vibe, firstName, secondName, name);
		if (secondName.strid)
		{
			unsigned short buffer[24];
			secondName.sprintf(buffer, 24);
			Reputation::Vibe::SetName(info.vibe, firstName, secondName, buffer);
		}
	}
}

void IClientImpl::Send_FLPACKET_SERVER_CREATELOOT(unsigned int client, FLPACKET_CREATELOOT& info)
{
	// Loot made while physics runs, one for each of the packet's items.
	if (!PhySys::AnyActive())
	{
		return;
	}

	for (unsigned char i = 0; i < info.count; i++)
	{
		const FLPACKET_CREATELOOT_ITEM& item = info.items[i];
		Loot* loot = new Loot;
		if (SinglePlayer())
		{
			if (!loot->find_cobject(item.id))
			{
				GENERAL_WARNING("LootCreate - CObject not found.");
				delete loot;
				continue;
			}
		}
		else
		{
			Archetype::Equipment* arch = Archetype::GetEquipment(item.archID);
			arch->load();
			loot->make_cobject(arch);
			arch->Release();

			CLoot::CreateParms parms;
			parms.id = item.id;
			parms.objectDB = clientObjDB;
			parms.ownerPlayer = 0;
			parms.hitPts = item.hitPts;
			parms.position = item.position;
			parms.orientation = Matrix(item.orientation);
			parms.velocity = item.velocity;
			parms.owner = info.ownerID;
			parms.idsName = item.name;
			parms.contents = Archetype::GetEquipment(item.contentsArchID);
			parms.units = item.units;
			parms.contentsHitPts = item.contentsHitPts;
			parms.canAITractor = true;
			parms.temporary = item.temporary;

			CLoot* cloot = CLoot::cast(loot);
			cloot->init(parms);
			PhySys::RCBegin(cloot, item.position, item.velocity, item.orientation, Vector(0.0f, 0.0f, 0.0f));
		}

		CLoot::cast(loot)->get_archetype()->cliObj->load(true);
		ShapeDB_HookUpInstanceMaterials(loot->get_index());
		loot->on_created();
		loot->set_listed(clientID, item.flagged);
		ObjDB_Add(loot, false);
	}

	// Loot jettisoned: the bay of the ship it came from.
	if (info.unknown04 == LOOT_JETTISONED)
	{
		GameObject* object = ObjDB_FindByID(info.ownerID, OBJDB_SHIP);
		if (object != nullptr)
		{
			static_cast<Ship*>(object)->play_jettison_sound();
		}
	}
}

void IClientImpl::Send_FLPACKET_SERVER_CREATEMINE(unsigned int client, FLPACKET_CREATEMINE& info)
{
	// A mine dropped while physics runs (the server's object found, or made
	// from the packet); another object's dropper shows the shot along the
	// mine's velocity.
	if (!PhySys::AnyActive())
	{
		return;
	}

	Mine* mine = new Mine;
	bool found = true;
	if (SinglePlayer())
	{
		if (!mine->find_cobject(info.id))
		{
			delete mine;
			found = false;
		}
	}
	else
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(info.archID);
		arch->load();
		mine->make_cobject(arch);
		arch->Release();

		CProjectile::CreateParms parms;
		parms.id = info.id;
		parms.objectDB = clientObjDB;
		parms.ownerPlayer = info.unknown44;
		parms.position = info.position;
		parms.orientation = Matrix(info.orientation);
		parms.velocity = info.velocity;
		parms.angularVelocity = info.angularVelocity;
		parms.owner = info.ownerID;

		CMine* cmine = CMine::cast(mine);
		cmine->init(parms);
		PhySys::RCBegin(cmine, info.position, info.velocity, info.orientation, info.angularVelocity);
	}

	if (found)
	{
		CMine* cmine = CMine::cast(mine);
		cmine->get_archetype()->cliObj->load(true);
		ShapeDB_HookUpInstanceMaterials(cmine->get_index());
		mine->on_created();
		ObjDB_Add(mine, false);
	}

	ShowLaunch(info.ownerID, info.launcherID, info.position, info.velocity);
}

void IClientImpl::Send_FLPACKET_SERVER_CREATECOUNTER(const unsigned int& client, FLPACKET_CREATECOUNTER& info)
{
	// A countermeasure dropped: as a mine.
	if (!PhySys::AnyActive())
	{
		return;
	}

	CounterMeasure* counter = new CounterMeasure;
	bool found = true;
	if (SinglePlayer())
	{
		if (!counter->find_cobject(info.id))
		{
			delete counter;
			found = false;
		}
	}
	else
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(info.archID);
		arch->load();
		counter->make_cobject(arch);
		arch->Release();

		CProjectile::CreateParms parms;
		parms.id = info.id;
		parms.objectDB = clientObjDB;
		parms.ownerPlayer = info.unknown44;
		parms.position = info.position;
		parms.orientation = Matrix(info.orientation);
		parms.velocity = info.velocity;
		parms.angularVelocity = info.angularVelocity;
		parms.owner = info.ownerID;

		CCounterMeasure* ccounter = CCounterMeasure::cast(counter);
		ccounter->init(parms);
		PhySys::RCBegin(ccounter, info.position, info.velocity, info.orientation, info.angularVelocity);
	}

	if (found)
	{
		CCounterMeasure* ccounter = CCounterMeasure::cast(counter);
		ccounter->get_archetype()->cliObj->load(true);
		ShapeDB_HookUpInstanceMaterials(ccounter->get_index());
		counter->on_created();
		ObjDB_Add(counter, false);
	}

	ShowLaunch(info.ownerID, info.launcherID, info.position, info.velocity);
}

void IClientImpl::Send_FLPACKET_SERVER_CREATEGUIDED(const unsigned int& client, FLPACKET_CREATEGUIDED& info)
{
	// A guided missile launched: as a mine, made still, with its target; the
	// launcher of another object shows the shot ahead of the missile.
	if (!PhySys::AnyActive())
	{
		return;
	}

	Guided* guided = new Guided;
	bool found = true;
	if (SinglePlayer())
	{
		if (!guided->find_cobject(info.id))
		{
			delete guided;
			found = false;
		}
	}
	else
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(info.archID);
		arch->load();
		guided->make_cobject(arch);
		arch->Release();

		CGuided::CreateParms parms;
		parms.id = info.id;
		parms.objectDB = clientObjDB;
		parms.ownerPlayer = info.unknown2C;
		parms.position = info.position;
		parms.orientation = Matrix(info.orientation);
		parms.velocity = Vector(0.0f, 0.0f, 0.0f);
		parms.angularVelocity = Vector(0.0f, 0.0f, 0.0f);
		parms.owner = info.ownerID;
		parms.target = ObjDB_FindByID(info.targetID, OBJDB_ANY);
		parms.subTarget = info.targetSubObj;

		CGuided* cguided = CGuided::cast(guided);
		cguided->init(parms);
		PhySys::RCBegin(cguided, info.position, parms.velocity, info.orientation, parms.angularVelocity);
	}

	if (found)
	{
		CGuided::cast(guided)->get_archetype()->cliObj->load(true);
		ShapeDB_HookUpInstanceMaterials(guided->get_index());
		guided->on_created();
		ObjDB_Add(guided, false);
	}

	ShowLaunch(info.ownerID, info.launcherID, info.position, -Matrix(info.orientation).get_k());
}

// ---- Objects changed ----------------------------------------------------------

void IClientImpl::Send_FLPACKET_SERVER_DESTROYOBJECT(unsigned int client, FLPACKET_DESTROYOBJECT& info)
{
	// The player's own ship: its hull to 0 when it explodes, and the death
	// view; any other object the client takes over for its end. In a
	// multiplayer game a vanished object is deleted at once.
	GameObject* object = ObjDB_FindByID(info.unknown00, OBJDB_ANY);
	if (object == nullptr)
	{
		return;
	}

	if (Space_IsPlayerShip(info.unknown00))
	{
		if (info.unknown04 == FUSE)
		{
			Player_ReqHullStatus(0.0f);
		}
		Space_StartDeathView();
	}
	else
	{
		object->set_owner_player(Space_GetClientID());
		CSimple::cast(object)->connect(clientObjDB);
	}

	object->destroy(static_cast<DestroyType>(info.unknown04));
	if (!SinglePlayer() && info.unknown04 == VANISH)
	{
		ObjDB_Remove(object);
		delete object;
	}
}

void IClientImpl::Send_FLPACKET_COMMON_UPDATEOBJECT(unsigned int client, SSPObjUpdateInfoSimple& info)
{
	// An object's place from the server (PhySys's remote control); a ship's
	// throttle and behaviour too.
	GameObject* object = ObjDB_FindByID(info.objID, OBJDB_ANY);
	if (object == nullptr)
	{
		return;
	}

	PhySys::RCSet(CSimple::cast(object), info.pos, info.dir, info.timestamp);
	CShip* ship = CShip::cast(object);
	if (ship != nullptr)
	{
		ship->set_throttle(info.throttle);
		ship->behaviorID = static_cast<unsigned char>(info.state);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_DAMAGEOBJECT(unsigned int client, unsigned int object, DamageList& damage)
{
	// Damage to an object; for the player's ship the hold follows each part:
	// equipment (alive: its state from the ship's equipment, else removed), a
	// collision group's health, the hull's.
	GameObject* target = ObjDB_FindByID(object, OBJDB_ANY);
	if (target == nullptr)
	{
		return;
	}

	target->apply_damage(&damage);
	if (!Space_IsPlayerShip(object))
	{
		return;
	}

	CEqObj* eqobj = CEqObj::cast(target);
	for (const DamageEntry& entry : damage.damageEntries)
	{
		if (SubObjectID::IsEquipID(entry.subObj))
		{
			CEquip* equip = entry.fate == DamageEntry::SOF_ALIVE ? eqobj->equipManager.FindByID(entry.subObj) : nullptr;
			EquipDesc desc;
			if (equip == nullptr)
			{
				Player_RemoveItem(0, entry.subObj, -1);
			}
			else if (equip->GetEquipDesc(desc))
			{
				Player_ModifyItem(desc.get_id(), desc.get_hardpoint(), desc.get_count(), desc.get_status(),
					desc.is_equipped());
			}
		}
		else if (SubObjectID::IsArchGroupID(entry.subObj))
		{
			CArchGroup* group = eqobj->archGroupManager.FindByID(entry.subObj);
			if (group != nullptr)
			{
				Player_SetCollisionGroupHealth(entry.subObj, group->GetRelativeHealth());
			}
		}
		else if (entry.subObj == SUBOBJ_ID_ROOT)
		{
			Player_SetHullStatus(eqobj->get_relative_health());
		}
	}
}

void IClientImpl::Send_FLPACKET_SERVER_ACTIVATEOBJECT(unsigned int client, FLPACKET_ACTIVATEOBJECT& info)
{
	// A solar's animation started or stopped.
	GameObject* object = ObjDB_FindByID(info.id, OBJDB_ANY);
	if (object == nullptr)
	{
		GENERAL_WARNING("SPObjActivate failed... probably jump-gate in old system closing?\n");
		return;
	}

	if (object->kind == OBJDB_SOLAR)
	{
		static_cast<Solar*>(object)->activate_object(info.active, info.index);
	}
	else if (object->kind == OBJDB_SHIP)
	{
		GENERAL_ERROR("Combat mode no longer supported! (Ignorable)");
	}
}

void IClientImpl::Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(unsigned int client, FLPACKET_EXPLODEASTEROIDMINE& info)
{
	// An asteroid mine's explosion, offset from the asteroid's position.
	GameObject* object = ObjDB_FindByID(info.id, OBJDB_ASTEROID);
	if (object != nullptr)
	{
		const Vector position = object->cobj->get_position() + info.position;
		object->explode(&position);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETGUIDEDTARGET(unsigned int client, unsigned int arg1, unsigned int arg2, unsigned short arg3)
{
}

void IClientImpl::Send_FLPACKET_SERVER_BURNFUSE(const unsigned int& client, FLPACKET_BURNFUSE& info)
{
	// A fuse lit (or put out) on an equipped object.
	GameObject* object = ObjDB_FindByID(info.unknown04, OBJDB_ANY);
	if (CEqObj::cast(object) == nullptr)
	{
		return;
	}

	ID_String fuse;
	fuse.id = info.unknown08;
	EquippedObj* eqobj = static_cast<EquippedObj*>(object);
	if (info.unknown18)
	{
		eqobj->light_fuse(info.unknown00, fuse, info.unknown0C, info.unknown10, info.unknown14);
	}
	else
	{
		eqobj->unlight_fuse(fuse, info.unknown0C, info.unknown10);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(const unsigned int& client, unsigned int ship_id, EquipDescVector& cargo,
	unsigned char arg3)
{
	// A ship's cargo from the server.
	GameObject* object = ObjDB_FindByID(ship_id, OBJDB_ANY);
	if (object == nullptr)
	{
		return;
	}

	CShip* ship = CShip::cast(object->cobj);
	if (ship != nullptr)
	{
		ship->sync_cargo(EquipDescList(cargo));
	}
}

void IClientImpl::Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(const unsigned int& client, unsigned int object,
	const EquipDesc& item)
{
	// An object's cargo item changed: (multiplayer) its count and health on
	// the object's cargo, or the item added; the player's own hold follows for
	// the player's ship.
	if (!SinglePlayer())
	{
		CEqObj* eqobj = CEqObj::cast(ObjDB_FindByID(object, OBJDB_ANY));
		if (eqobj != nullptr)
		{
			CEquip* equip = eqobj->equipManager.FindByID(item.get_id());
			if (equip == nullptr)
			{
				eqobj->add_item(item);
			}
			else if (CECargo* cargo = CECargo::cast(equip))
			{
				cargo->SetCount(item.get_count());
				cargo->SetHitPoints(item.get_status() * cargo->EquipArch()->hitPoints);
			}
		}
	}

	if (!Space_IsPlayerShip(object))
	{
		return;
	}

	if (Player_FindEquipment(item.get_id()) == nullptr)
	{
		Player_AddItem(0, item);
	}
	else if (item.get_count() > 0)
	{
		Player_ModifyItem(item.get_id(), item.get_hardpoint(), item.get_count(), item.get_status(), false);
	}
	else
	{
		Player_RemoveItem(0, item.get_id(), -1);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_6(unsigned int client, unsigned int ship_id, unsigned int group_id)
{
	// A ship's player group.
	GameObject* object = ObjDB_FindByID(ship_id, OBJDB_ANY);
	if (object == nullptr)
	{
		return;
	}

	CShip* ship = CShip::cast(object->cobj);
	if (ship != nullptr)
	{
		ship->groupID = group_id;
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_2(unsigned int client, unsigned int ship_id, unsigned int affiliation)
{
	// An object's affiliation; the player's own reputation's for the player's
	// ship when the object is not known.
	GameObject* object = ObjDB_FindByID(ship_id, OBJDB_ANY);
	if (object != nullptr)
	{
		CEqObj* eqobj = CEqObj::cast(object->cobj);
		if (eqobj != nullptr)
		{
			Reputation::Vibe::SetAffiliation(eqobj->vibe, affiliation, true);
		}
	}
	else if (playerShip == ship_id)
	{
		Reputation::Vibe::SetAffiliation(Player_GetReputation(), affiliation, true);
	}
}

// ---- Weapons and equipment ----------------------------------------------------

void IClientImpl::Send_FLPACKET_COMMON_FIREWEAPON(unsigned int client, XFireWeaponInfo& info)
{
	// An object fires its guns at the target.
	GameObject* object = ObjDB_FindByID(info.object, OBJDB_ANY);
	if (object != nullptr)
	{
		object->fire_weapons(info.hpIds.data(), static_cast<unsigned int>(info.hpIds.size()), &info.target, 0);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_ACTIVATEEQUIP(unsigned int client, XActivateEquip& info)
{
	GameObject* object = ObjDB_FindByID(info.ship, OBJDB_ANY);
	if (object != nullptr)
	{
		object->toggle_item(info.id, info.activate, 0);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_ACTIVATECRUISE(unsigned int client, XActivateCruise& info)
{
	GameObject* object = ObjDB_FindByID(info.ship, OBJDB_SHIP);
	if (object != nullptr)
	{
		object->toggle_cruise(info.activate, info.unknown05, 0);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(unsigned int client, XActivateThrusters& info)
{
	GameObject* object = ObjDB_FindByID(info.ship, OBJDB_SHIP);
	if (object != nullptr)
	{
		object->toggle_thrusters(info.activate, 0);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_SETTARGET(unsigned int client, XSetTarget& info)
{
	// A ship's target (or one gun's); in a multiplayer game the ship hears it
	// as the server's first.
	GameObject* object = ObjDB_FindByID(info.ship, OBJDB_ANY);
	if (object == nullptr)
	{
		return;
	}

	if (!SinglePlayer())
	{
		object->set_remote_gun_target(info.slot, info.target, info.subObjID);
	}

	GameObject* target = ObjDB_FindByID(info.target, OBJDB_ANY);
	if (info.slot == SUBOBJ_ID_NONE)
	{
		object->set_target(target, info.subObjID, 0);
	}
	else
	{
		object->set_gun_target(info.slot, target, info.subObjID, 0);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_TRACTOROBJECTS(unsigned int client, XTractorObjects& info)
{
	// A ship's tractor reaches for the objects (those the client knows).
	GameObject* ship = ObjDB_FindByID(info.ship, OBJDB_ANY);
	if (ship == nullptr)
	{
		return;
	}

	std::vector<IObjRW*> objects;
	for (unsigned int id : info.objects)
	{
		GameObject* object = ObjDB_FindByID(id, OBJDB_ANY);
		if (object != nullptr)
		{
			objects.push_back(object);
		}
	}

	if (!objects.empty())
	{
		ship->tractor_objects(info.unknown04, objects, 0);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_ITEMTRACTORED(unsigned int client, FLPACKET_ITEMTRACTORED& info)
{
	// An item pulled in by a ship's tractor: the tractor hears it; in a
	// multiplayer game the loot's count goes down.
	GameObject* ship = ObjDB_FindByID(info.ship, OBJDB_SHIP);
	if (ship != nullptr)
	{
		CliTractor* tractor = static_cast<CliTractor*>(static_cast<EquippedObj*>(ship)->get_client_equip(info.tractor));
		if (tractor != nullptr)
		{
			tractor->item_tractored(info.loot, info.count);
		}
	}

	if (!SinglePlayer())
	{
		CLoot* loot = CLoot::cast(ObjDB_FindByID(info.loot, OBJDB_LOOT));
		if (loot != nullptr)
		{
			loot->units -= info.count;
		}
	}
}

void IClientImpl::Send_FLPACKET_SERVER_USE_ITEM(unsigned int client, FLPACKET_USEITEM& info)
{
	// An item used: (multiplayer) its count off the ship's cargo, and off the
	// player's own hold.
	if (!SinglePlayer())
	{
		CEqObj* eqobj = CEqObj::cast(ObjDB_FindByID(info.unknown00, OBJDB_ANY));
		if (eqobj != nullptr)
		{
			CECargo* cargo = CECargo::cast(eqobj->equipManager.FindByID(info.unknown04));
			if (cargo != nullptr)
			{
				cargo->RemoveFromStack(info.unknown06);
			}
		}
	}

	if (Space_IsPlayerShip(info.unknown00))
	{
		EquipDesc* desc = Player_FindEquipment(info.unknown04);
		if (desc != nullptr)
		{
			Player_RemoveItem(desc->count > info.unknown06 ? 1 : 0, desc->id, info.unknown06);
		}
	}
}

void IClientImpl::Send_FLPACKET_COMMON_JETTISONCARGO(unsigned int client, XJettisonCargo& info)
{
	// Cargo jettisoned; the player's own is gone from the hold.
	GameObject* object = ObjDB_FindByID(info.ship, OBJDB_ANY);
	if (object != nullptr)
	{
		object->jettison_cargo(info.slot, info.count, 0);
	}

	if (Space_IsPlayerShip(info.ship))
	{
		Player_RemoveItem(0, info.slot, info.count);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_SET_WEAPON_GROUP(unsigned int client, const std::string& groups)
{
	weaponGroups.set(groups);
}

// ---- Trade lanes, docking, launching, system switches ---------------------------

void IClientImpl::Send_FLPACKET_COMMON_GOTRADELANE(unsigned int client, XGoTradelane& info)
{
	// A ship enters a trade lane between two rings: the player's behaviour
	// manager hears it, the ship uses the lane, and the lane moves it when the
	// ship and both rings are known.
	TradelaneEvent data;
	data.ring1 = info.ring1;
	data.ring2 = info.ring2;
	data.ship = info.ship;
	data.instant = info.instant;
	data.enter = true;
	TellPlayerBehavior(BEHAVIOR_EVENT_TRADELANE, &data);

	GameObject* object = ObjDB_FindByID(info.ship, OBJDB_SHIP);
	CShip* ship = CShip::cast(object);
	if (ship != nullptr)
	{
		ship->use_tradelane(true);
	}

	GameObject* ring1 = ObjDB_FindByID(info.ring1, OBJDB_SOLAR);
	GameObject* ring2 = ObjDB_FindByID(info.ring2, OBJDB_SOLAR);
	if (object != nullptr && ring1 != nullptr && ring2 != nullptr)
	{
		Tradelane_StartTravel(ring1, ring2, object, info.instant);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_STOPTRADELANE(unsigned int client, unsigned int ship, unsigned int ring1,
	unsigned int ring2)
{
	// A ship leaves a trade lane: the player's behaviour manager hears it,
	// the ship stops using the lane and the lane lets it go.
	TradelaneEvent data;
	data.ship = ship;
	data.ring1 = ring1;
	TellPlayerBehavior(BEHAVIOR_EVENT_TRADELANE, &data);

	GameObject* object = ObjDB_FindByID(ship, OBJDB_SHIP);
	if (object == nullptr)
	{
		return;
	}

	CShip* cship = CShip::cast(object);
	if (cship != nullptr)
	{
		cship->use_tradelane(false);
	}
	Tradelane_StopTravel(object);
}

void IClientImpl::Send_FLPACKET_SERVER_REQUEST_RETURNED(const unsigned int& client, unsigned int ship, unsigned int type,
	int response, int param)
{
	// The server's answer to a ship's request.
	GameObject* object = ObjDB_FindByID(ship, OBJDB_SHIP);
	if (object != nullptr)
	{
		static_cast<Ship*>(object)->request_returned(type, response, param);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(unsigned int client, FLPACKET_SYSTEM_SWITCH_OUT& info)
{
	// A ship leaves the system through a solar: the player's behaviour
	// manager hears it, another player's ship goes to the client, and the ship
	// jumps (a jump gate or hole) or goes through the solar.
	GameObject* ship = ObjDB_FindByID(info.unknown00, OBJDB_SHIP);
	if (ship == nullptr)
	{
		return;
	}

	GameObject* gate = ObjDB_FindByID(info.unknown04, OBJDB_SOLAR);
	if (gate == nullptr)
	{
		GENERAL_ERROR("No facilitator found for SystemSwitchOut");
		return;
	}
	if (gate->kind != OBJDB_SOLAR)
	{
		GENERAL_WARNING("SystemSwitchOut, obj is not a Solar?");
	}

	unsigned int type;
	gate->get_type(type);

	SwitchOutEvent data;
	data.ship = info.unknown00;
	data.gate = info.unknown04;
	data.gateType = type;
	TellPlayerBehavior(BEHAVIOR_EVENT_SWITCH_OUT, &data);

	if (ship != Space_GetPlayer())
	{
		ship->set_owner_player(Space_GetClientID());
		CEqObj::cast(ship)->set_control_exclusion(CEqObj::EXCLUDE_BEHAVIOR);
	}

	if (type & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE))
	{
		static_cast<Ship*>(ship)->jump_out(gate);
	}
	else
	{
		static_cast<Ship*>(ship)->leave_through(gate);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(unsigned int client, FLPACKET_SYSTEM_SWITCH_IN& info)
{
	// A ship comes into the system: through a jump gate or hole, else out of
	// an airlock.
	GameObject* object = ObjDB_FindByID(info.unknown00, OBJDB_SHIP);
	if (object == nullptr)
	{
		return;
	}

	Ship* ship = static_cast<Ship*>(object);
	if (info.unknown04 & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE))
	{
		ship->arrive_through_gate(info.unknown08, Matrix(info.unknown14));
	}
	else
	{
		ship->arrive_from_airlock(info.unknown08, Matrix(info.unknown14));
	}
}

void IClientImpl::Send_FLPACKET_SERVER_LAND(unsigned int client, FLPACKET_LAND& info)
{
	// A ship lands: the player's own enters the solar's base, another the
	// client takes over; the remote control ends and the ship docks.
	GameObject* object = ObjDB_FindByID(info.unknown00, OBJDB_SHIP);
	if (object == nullptr)
	{
		return;
	}

	GameObject* target = ObjDB_FindByID(info.unknown04, OBJDB_ANY);
	if (target != nullptr)
	{
		if (object == Space_GetPlayer())
		{
			Space_Landed(CSolar::cast(target)->get_dock_target());
		}
		else
		{
			object->set_owner_player(Space_GetClientID());
		}
	}

	if (!SinglePlayer())
	{
		PhySys::RCEnd(CSimple::cast(object->cobj));
	}
	static_cast<Ship*>(object)->land(target, info.unknown08);
}

void IClientImpl::Send_FLPACKET_SERVER_LAUNCH(unsigned int client, FLPACKET_LAUNCH& info)
{
	// A ship launched from an object (in a multiplayer game beamed to the
	// packet's place first), or placed in space without one.
	GameObject* ship = ObjDB_FindByID(info.unknown00, OBJDB_SHIP);
	if (ship == nullptr)
	{
		GENERAL_WARNING(TEMPSTR("Launch (): launching object %d not found.", info.unknown00));
		return;
	}

	if (info.unknown04 == 0 || !SinglePlayer())
	{
		ship->cobj->beam_object(info.unknown1C, Matrix(info.unknown0C), false);
	}
	if (info.unknown04 != 0)
	{
		static_cast<Ship*>(ship)->launch(ObjDB_FindByID(info.unknown04, OBJDB_ANY), info.unknown08);
	}
	shipLaunched = true;
}

void IClientImpl::Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(unsigned int client, bool response, unsigned int ship)
{
	createShipAnswered = true;
	createShipResponse = response;
	playerShip = ship;
}

void IClientImpl::Send_FLPACKET_SERVER_FORMATION_UPDATE(unsigned int client, unsigned int ship, Vector& offset)
{
	// The player's ship's formation: its leader and its offset.
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
	{
		player->set_formation_leader(ObjDB_FindByID(ship, OBJDB_ANY));
		player->set_formation_offset(offset);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETDIRECTIVE(const unsigned int& client, FLPACKET_SETDIRECTIVE& info)
{
	// A directive for the player's ship: its behaviour manager's current
	// directive with the packet's operation of the kind; idle also takes the
	// throttle to 0 and the cruise off.
	CShip* ship = CShip::cast(Space_GetPlayer());
	IBehaviorManager* behavior = ship != nullptr ? ship->get_behavior_interface() : nullptr;
	if (behavior == nullptr)
	{
		return;
	}

	IDirectiveInfo directive;
	directive.kind = DIRECTIVE_INFO_BEHAVIOR;
	directive.fireWeapons = 0;
	switch (info.kind)
	{
	case DIRECTIVE_IDLE:
		directive.behavior = BEHAVIOR_IDLE;
		behavior->set_current_directive(directive, nullptr);
		behavior->update_current_behavior_throttle(0.0f);
		behavior->update_current_behavior_cruise(false);
		break;

	case DIRECTIVE_DELAY:
		{
			directive.behavior = BEHAVIOR_DELAY;
			pub::AI::DirectiveDelayOp op;
			op.time = info.unknown0C;
			behavior->set_current_directive(directive, &op);
		}
		break;

	case DIRECTIVE_DOCK:
		{
			directive.behavior = BEHAVIOR_DOCK;
			pub::AI::DirectiveDockOp op;
			op.target = info.unknown10;
			op.directionRing = info.unknown14;
			op.useIndex = info.unknown08;
			op.index = info.unknown18;
			op.paceObject = info.unknown1C;
			op.paceNearDistance = info.unknown20;
			op.paceFarDistance = info.unknown24;
			behavior->set_current_directive(directive, &op);
		}
		break;

	case DIRECTIVE_GOTO:
		{
			directive.behavior = BEHAVIOR_GOTO;
			pub::AI::DirectiveGotoOp op;
			op.gotoType = info.unknown40;
			op.position = info.unknown44;
			op.target = info.unknown50;
			op.spline.points[0] = info.unknown54;
			op.spline.points[1] = info.unknown60;
			op.spline.points[2] = info.unknown6C;
			op.spline.points[3] = info.unknown78;
			op.range = info.unknown84;
			op.thrust = info.unknown88;
			op.keepMoving = info.unknown8C;
			op.unknown59 = info.unknown8D;
			op.forceCruise = info.unknown8E;
			op.noCruise = info.unknown8F;
			op.paceObject = info.unknown1C;
			op.paceNearDistance = info.unknown20;
			op.paceFarDistance = info.unknown24;
			op.noAvoidance = info.unknown90;
			behavior->set_current_directive(directive, &op);
		}
		break;

	case DIRECTIVE_CANCEL:
		{
			directive.kind = DIRECTIVE_INFO_NONE;
			directive.behavior = BEHAVIOR_NONE;
			pub::AI::DirectiveCancelOp op;
			behavior->set_current_directive(directive, &op);
		}
		break;

	case DIRECTIVE_FOLLOW:
		{
			directive.behavior = BEHAVIOR_FOLLOW;
			pub::AI::DirectiveFollowOp op;
			op.target = info.unknown28;
			op.distance = info.unknown2C;
			op.offset = info.unknown30;
			op.maxRange = info.unknown3C;
			behavior->set_current_directive(directive, &op);
		}
		break;
	}
}

// ---- Cameras, comm, sound -----------------------------------------------------

void IClientImpl::Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(unsigned int client, FLPACKET_REQUESTSPACESCRIPT& info)
{
	// A space script's camera on an object (mode 2: offset by the packet's
	// position).
	GameObject* object = ObjDB_FindByID(info.unknown000, OBJDB_ANY);
	if (object == nullptr)
	{
		return;
	}

	if (info.unknown114 == 1)
	{
		Space_SetScriptCamera(object, nullptr, info.script);
	}
	else if (info.unknown114 == 2)
	{
		const Transform transform(info.unknown108);
		Space_SetScriptCamera(object, &transform, info.script);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SET_CAMERA(const unsigned int& client, FLPACKET_SETCAMERA& info)
{
	// The static camera's place.
	Space_SetStaticCamera(Transform(Matrix(info.unknown0C), info.unknown00));
}

void IClientImpl::Send_FLPACKET_SERVER_REVERT_CAMERA(const unsigned int& client)
{
	Space_SetCamera("player");
}

void IClientImpl::Send_FLPACKET_SERVER_SENDCOMM(unsigned int client, unsigned int sender, unsigned int receiver,
	unsigned int voice, Costume costume, unsigned int name, unsigned int* lines, int line_count, unsigned int type,
	float radio_silence, bool global)
{
	// A comm message into an inbox: the player's when the player's ship sends
	// or receives it, else the others'. (global is not read.)
	RadioMessage message;
	if (line_count > 16)
	{
		line_count = 16;
	}
	message.sender = sender;
	message.receiver = receiver;
	message.voice = voice;
	message.costume = costume;
	message.name = name;
	for (int i = 0; i < line_count; i++)
	{
		message.lines[i] = lines[i];
	}
	message.lineCount = line_count;
	message.type = type;
	message.radioSilence = radio_silence;

	GameObject* player = Space_GetPlayer();
	if (player != nullptr && (player->get_id() == message.sender || player->get_id() == message.receiver))
	{
		radioInboxPlayer.push(message);
	}
	else
	{
		radioInboxOther.push(message);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SENDNNMESSAGE(unsigned int client, unsigned int message)
{
	Messaging_Say(message, false);
}

void IClientImpl::Send_FLPACKET_SERVER_LOADHINT(const unsigned int& client, const CostumeHint& hint)
{
	// A costume hint: the comm head of the costume loaded ahead.
	if (hint.type == HINT_COSTUME)
	{
		HUD_Comm_PreloadHead(hint.costume);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(unsigned int client, unsigned int sound)
{
	// A sound played (its archetype's id).
	ID_String id;
	id.id = sound;
	Sound_Play(SoundArch_Find(id), nullptr, nullptr, false);
}

void IClientImpl::Send_FLPACKET_SERVER_SET_MUSIC(unsigned int client, unsigned int space_music, unsigned int danger_music, unsigned int battle_music,
	unsigned int override_music, bool play_once, float cross_fade_duration)
{
	StarSys_SetMusicOverride(space_music, danger_music, battle_music, override_music, cross_fade_duration, play_once);
}

void IClientImpl::Send_FLPACKET_SERVER_CANCEL_MUSIC(unsigned int client)
{
	StarSys_ClearMusicOverride();
}

// ---- The player's state and the neural net --------------------------------------

void IClientImpl::Send_FLPACKET_COMMON_SET_VISITED_STATE(unsigned int client, const std::vector<VisitEntry>& visits)
{
	for (const VisitEntry& visit : visits)
	{
		Player_SetVisitedState(visit.id, visit.flags, false);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_REQUEST_BEST_PATH(unsigned int client, const BestPath& path)
{
	// The best path the server found: the player's waypoints, the last one
	// to the player's destination (failed: the map shows "No best path.").
	bestPathFailed = path.failed;
	Player_ClearWaypoints();
	const size_t count = path.waypoints.size();
	for (size_t i = 0; i < count; i++)
	{
		const BestPathWaypoint& waypoint = path.waypoints[i];
		const unsigned int object = i == count - 1 ? Player_GetBestPathObject() : waypoint.object;
		Player_AddWaypoint(waypoint.position, waypoint.system, object);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(unsigned int client, const PlayerStats& stats)
{
	PlayerInfo_SetStats(stats);
}

void IClientImpl::Send_FLPACKET_COMMON_POP_UP_DIALOG(unsigned int client, const FmtStr& title, const FmtStr& text, unsigned int buttons)
{
	MissionMessage_ShowPopUp(title, text, buttons);
}

void IClientImpl::Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(unsigned int client, const std::vector<GroupPosition>& positions)
{
	NavMap_SetGroupPositions(positions);
}

void IClientImpl::Send_FLPACKET_COMMON_SET_MISSION_LOG(unsigned int client, const MissionLogData& log)
{
	StoryStar_SetMissionLog(log);
}

void IClientImpl::Send_FLPACKET_COMMON_SET_INTERFACE_STATE(unsigned int client, int state)
{
	HUD_SetInterfaceState(state);
}

void IClientImpl::Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(unsigned int client, int level)
{
	Player_SetRankLevel(level);
}

void IClientImpl::Send_FLPACKET_SERVER_SETGROUPFEELINGS(unsigned int client, FLPACKET_SETGROUPFEELINGS& info)
{
	// A group's feelings towards the others.
	std::vector<Reputation::Relation> relations(info.relationCount);
	for (unsigned int i = 0; i < info.relationCount; i++)
	{
		relations[i].group = info.relations[i].group;
		relations[i].feelings = info.relations[i].feeling;
	}
	Reputation::set(TString<16>(info.name), relations.data(), info.relationCount);
}

void IClientImpl::Send_FLPACKET_SERVER_SCANNOTIFY(unsigned int client, unsigned int scanner, unsigned int good)
{
	if (Space_GetPlayer() != nullptr)
	{
		MissionMessage_ScanNotify(scanner, good);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_4(unsigned int client, unsigned int player, unsigned int group_id)
{
	Chat_SetMemberValue(player, group_id);
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_3(unsigned int client, unsigned int player, unsigned int rank)
{
	// A player's rank (and the player's own reputation's, when it is the
	// player's).
	Chat_SetMemberRank(player, rank);
	if (client == player)
	{
		Reputation::Vibe::SetRank(Player_GetReputation(), rank);
	}
	if (SinglePlayer())
	{
		StoryStar_SetNewRank(rank);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_5(unsigned int client, unsigned int player, unsigned int system)
{
	Chat_SetMemberSystem(player, system);
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_7(unsigned int client, unsigned int mission, unsigned int set_by)
{
	// A group mission offered: its leader; an open offer closes.
	groupMissionOffer = mission;
	groupMissionLeader = set_by;
	if (groupMissionSequence != nullptr)
	{
		groupMissionSequence->close_offer();
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE(unsigned int client, const std::wstring& text)
{
	Chat_SetMotd(reinterpret_cast<const unsigned short*>(text.c_str()));
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_8(unsigned int client, std::vector<unsigned int>& list)
{
	// (Multiplayer) the ships of the player's formation.
	if (SinglePlayer())
	{
		return;
	}

	Player_ClearFormation();
	for (unsigned int ship : list)
	{
		Player_AddFormationShip(ship);
	}
}

// ---- Not used by the client -----------------------------------------------------

void IClientImpl::Send_FLPACKET_SERVER_REPAIROBJECT(unsigned int client, FLPACKET_REPAIROBJECT& info)
{
}

void IClientImpl::Send_FLPACKET_SERVER_SET_STORY_CUE(const unsigned int& client, const unsigned int& cue)
{
}

void IClientImpl::Send_FLPACKET_SERVER_SETCARGO(unsigned int client, EquipDescVector& cargo)
{
}

void IClientImpl::Send_FLPACKET_SERVER_PLAYERLIST_2(unsigned int client)
{
}

void IClientImpl::SendPacket(unsigned int client, CDAPacket* packet)
{
}

bool IClientImpl::Startup(unsigned int, unsigned int)
{
	return true;
}

void IClientImpl::Shutdown()
{
}

int IClientImpl::DispatchMsgs()
{
	return 1;
}

unsigned int IClientImpl::CDPClientProxy__GetSendQSize(unsigned int client)
{
	return 0;
}

unsigned int IClientImpl::CDPClientProxy__GetSendQBytes(unsigned int client)
{
	return 0;
}

double IClientImpl::CDPClientProxy__GetLinkSaturation(unsigned int client)
{
	return 0.0;
}

void IClientImpl::DumpPacketStats(const char* file_name)
{
}
