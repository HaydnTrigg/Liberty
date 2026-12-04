#include <math.h>
#include <string.h>

#include <algorithm>
#include <list>
#include <set>
#include <vector>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include <Common/Archetype.h>
#include <Common/CArchGroup.h>
#include <Common/CArchGroupManager.h>
#include <Common/CBeam.h>
#include <Common/CCounterMeasure.h>
#include <Common/CECargo.h>
#include <Common/CEGun.h>
#include <Common/CEShield.h>
#include <Common/CETractor.h>
#include <Common/CEquipTraverser.h>
#include <Common/CFLIDMaker.h>
#include <Common/CGuided.h>
#include <Common/CLoot.h>
#include <Common/CMine.h>
#include <Common/CMunition.h>
#include <Common/CShip.h>
#include <Common/CSolar.h>
#include <Common/CmnAsteroid.h>
#include <Common/IBehaviorManager.h>
#include <Common/INI_Reader.h>
#include <Common/ISpatialPartition.h>
#include <Common/Loadout.h>
#include <Common/PhySys.h>
#include <Common/Reputation.h>
#include <Common/Universe.h>

#include "ServerInternal.h"
#include "SrvAsteroid.h"
#include "StarSystem.h"
#include "Space/CounterMeasure.h"
#include "Space/Guided.h"
#include "Space/Loot.h"
#include "Space/MedAsteroid.h"
#include "Space/MedMine.h"
#include "Space/Mine.h"
#include "Space/Observer.h"
#include "Space/ProjectileLaunch.h"
#include "Space/Ship.h"
#include "Space/Solar.h"
#include "Space/SpaceDefs.h"
#include "Space/SpaceMessages.h"
#include "SysDB.h"

/*
 * StarSys.cpp
 *
 * The server side of a star system: its objects made, updated and destroyed;
 * damage, explosions and collisions; the players coming and going and what
 * their observers are told; the docking and jumping traffic.
 */

namespace
{
	// How long a multiplayer AI ship that went into a jump gate or hole is
	// left without collisions before it counts as through.
	const float JUMP_TIME = 12.0f;
	const float NO_JUMP_TIME = 0.0f;

	// The update steps of a multiplayer server are at most this long.
	const float MAX_STEP = 0.2f;

	// How far around a player's ship the solars and the objects with docking
	// ships are updated.
	float activeRange = 10000.0f;

	// What the AI of the ships hears of the trade lane traffic (Common.dll
	// reads it as its TradelaneEvent, BehaviorEvents.h).
	struct TradelaneEvent
	{
		bool enter;
		bool exitLane;
		bool instant;
		float position;
		int unknown08;
		unsigned int ship;
		unsigned int ring1;
		unsigned int ring2;
	};

	// The physics of a multiplayer server test two objects against each other
	// only if one is a munition (or a phantom): the clients do the rest.
	IVP_BOOL CollisionFilter(IVP_Real_Object* a, IVP_Real_Object* b)
	{
		if (SinglePlayer() || a == nullptr || b == nullptr)
		{
			return IVP_TRUE;
		}

		CObject* objectA = static_cast<CObject*>(a->client_data);
		CObject* objectB = static_cast<CObject*>(b->client_data);
		if ((objectA == nullptr && a->get_controller_phantom() != nullptr) || (objectB == nullptr && b->get_controller_phantom() != nullptr))
		{
			return IVP_TRUE;
		}

		return CObjectCast<CMunition>(objectA) != nullptr || CObjectCast<CMunition>(objectB) != nullptr ? IVP_TRUE : IVP_FALSE;
	}

	// The next object of the types in one list (filtered: by the object's
	// type), from the iterator's node; null at the end of the list.
	IObjRW* TraverseList(unsigned int types, ObjectList* objects, void*& node, void*& list, bool filtered)
	{
		if (list != nullptr && list != objects)
		{
			return nullptr;
		}

		MetaNode<GameObject>* current = static_cast<MetaNode<GameObject>*>(node);
		GameObject* object = nullptr;
		while (objects->traverse(current))
		{
			unsigned int type;
			if (!filtered || (current->data->get_type(type) == 0 && (types & type) != 0))
			{
				object = current->data;
				break;
			}
		}

		if (object != nullptr)
		{
			node = current;
			list = objects;
		}
		else
		{
			node = nullptr;
			list = nullptr;
		}
		return object;
	}

	// Takes the next copy of each object out of the list and closes the gaps;
	// the new count. As shipped: of an object in the list three times, two
	// copies stay (it is updated twice).
	unsigned int RemoveDuplicates(IObjRW** objects, unsigned int count)
	{
		unsigned int kept = 0;
		for (unsigned int i = 0; i < count; i++)
		{
			if (objects[i] == nullptr)
			{
				continue;
			}

			for (unsigned int j = i + 1; j < count; j++)
			{
				if (objects[i] == objects[j])
				{
					objects[j] = nullptr;
					break;
				}
			}
			objects[kept++] = objects[i];
		}
		return kept;
	}

	// Deletes the objects of a list and empties it.
	void DeleteObjects(ObjectList& objects)
	{
		MetaNode<GameObject>* node = nullptr;
		while (objects.traverse(node))
		{
			// Remove the object from the global list before deallocation to prevent read errors
			// Long-term these should be in the constructors/destructors
			auto id = node->data->get_id();
			if (id)
			{
				if (id & SysDB::solarHashConst)
				{
					SysDB::globalSolarMap.erase(id);
				}
				else
				{
					SysDB::globalNonSolarMap.erase(id);
				}
			}

			delete node->data;
			node->data = nullptr;
		}
		objects.free();
	}

	// The CEqObj of the object as a non-const pointer.
	CEqObj* AsEqObj(GameObject* object)
	{
		return CObjectCast<CEqObj>(object);
	}
}

//-----------------------------------------------------------------------------
// The system
//-----------------------------------------------------------------------------

StarSystem::StarSystem() : system(nullptr), spatial(nullptr), started(false)
{
}

unsigned int StarSystem::get_id() const
{
	return system->get_id();
}

void StarSystem::set_system(unsigned int id)
{
	system = Universe::get_system(id);
	if (!SinglePlayer())
	{
		PhySys::m_pCollisionFilter = CollisionFilter;
	}
}

void StarSystem::startup()
{
	if (started)
	{
		return;
	}

	const unsigned int id = get_id();
	PhySys::Startup(id);

	if (SinglePlayer())
	{
		// The client loaded the system: its solars and fields are there.
		create_solars();
		SrvAsteroid::Attach(id);
	}
	else
	{
		// A multiplayer server reads them from the system's file.
		char file[MAX_PATH];
		Universe::get_filename(file, system->get_file());
		CmnAsteroid::Load(id);
		SrvAsteroid::Load(id, file);

		INI_Reader ini;
		if (ini.open(file, false))
		{
			while (ini.read_header())
			{
				if (ini.is_header("Object"))
				{
					read_solar(ini);
				}
			}
		}
	}

	// The spatial index of the solars.
	spatial = NewSpatial("BSP");
	if (spatial != nullptr)
	{
		std::vector<ISpatialPartition::Entry> entries;
		MetaNode<GameObject>* node = nullptr;
		while (solars.traverse(node))
		{
			GameObject* object = node->data;
			entries.emplace_back(object, object->get_position(), object->cobject()->get_radius());
		}
		spatial->build(entries.data(), static_cast<int>(entries.size()));
	}

	started = true;

	unsigned int message = get_id();
	SendControllerMessage(CONTROLLER_MSG_SYSTEM_LOADED, &message);
}

void StarSystem::shutdown()
{
	if (!started)
	{
		return;
	}
	started = false;

	unsigned int message = system->get_id();
	SendControllerMessage(CONTROLLER_MSG_SYSTEM_UNLOADED, &message);

	free_all();
}

void StarSystem::create_solars()
{
	// Single player: every solar the client made gets its server object.
	int count = 0;
	for (CObject* object = CObject::FindFirst(CObject::CSOLAR_OBJECT); object != nullptr; object = CObject::FindNext())
	{
		object->AddRef();

		Solar* solar = new Solar;
		solar->attach_cobject(CObjectCast<CSolar>(object));
		solar->connect(this, nullptr);
		solar->init_equipment();
		object->Release();
		solars.add(solar);
		count++;
	}

	if (count == 0)
	{
		SERVER_WARNING("%s", "failed to find any solar objects\n");
	}
}

void StarSystem::free_all()
{
	observers.clear();

	DeleteObjects(ships);
	DeleteObjects(loot);
	DeleteObjects(guided);
	DeleteObjects(bullets);
	DeleteObjects(mines);
	DeleteObjects(counterMeasures);
	DeleteObjects(dead);

	free_solars();
	free_asteroids();

	unknown24.clear();

	PhySys::Shutdown(system->get_id());
}

void StarSystem::free_solars()
{
	DeleteObjects(solars);

	if (spatial != nullptr)
	{
		FreeSpatial(spatial);
		spatial = nullptr;
	}
}

void StarSystem::free_asteroids()
{
	SrvAsteroid::Unload(system->get_id());
	CmnAsteroid::Unload(system->get_id());
	DeleteObjects(asteroids);
}

//-----------------------------------------------------------------------------
// What a client is told about an object that comes into its view
//-----------------------------------------------------------------------------

void FillShipInfo(CShipCreateInfo& info, const CShip* ship)
{
	info.usingTradelane = ship->is_using_tradelane();
	info.archID = ship->get_archetype()->get_id();
	info.pos = ship->get_position();
	info.orientation = Quaternion(ship->get_orientation());
	info.velocity = ship->get_velocity();
	info.angularVelocity = ship->get_angular_velocity();
	info.id = ship->get_id();
	info.unknown6C = 0;
	ship->get_equip_desc_list(info.equipment);
	ship->get_collision_group_description(info.collisionGroups);
	info.throttle = ship->throttle;
	info.vibe = ship->vibe;
	info.costume = ship->commCostume;
	info.voiceID = ship->voiceID;
	info.groupName = ship->groupName;
	info.ownerPlayer = ship->GetOwnerPlayer();
	info.base = ship->base;
	info.groupID = ship->groupID;
	info.hitPts = static_cast<int>(ship->get_hit_pts());

	unsigned int rank;
	Reputation::Vibe::GetRank(ship->vibe, rank);
	info.rank = rank;

	// As shipped: the hit points of the shields are collected into a list of
	// their own and dropped (info.damage stays empty).
}

void FillSolarInfo(CSolarCreateInfo& info, const CSolar* solar)
{
	info.archID = solar->get_archetype()->get_id();
	info.pos = solar->get_position();
	info.orientation = Quaternion(solar->get_orientation());
	info.id = solar->get_id();
	info.unknown6C = 0;
	solar->get_equip_desc_list(info.equipment);
	solar->get_collision_group_description(info.collisionGroups);
	info.vibe = solar->vibe;
	info.costume = solar->commCostume;
	info.voiceID = solar->voiceID;
	info.base = solar->base;
	info.destructible = solar->destructible;
	info.dynamic = solar->dynamic;
	info.hitPts = static_cast<int>(solar->get_hit_pts());
}

void FillLootInfo(FLPACKET_CREATELOOT_ITEM& info, const CLoot* loot)
{
	info.id = loot->get_id();
	info.contentsArchID = loot->contentsArch->get_id();
	info.contentsHitPts = loot->contentsHitPts;
	info.units = loot->units;
	info.archID = loot->get_archetype()->get_id();
	info.hitPts = loot->get_hit_pts();

	// A name of its own, if it is not its contents'.
	const unsigned int name = loot->get_name();
	if (name != loot->contentsArch->idsName)
	{
		info.name = name;
	}

	info.position = loot->get_position();
	info.orientation = Quaternion(loot->get_orientation());
	info.velocity = loot->get_velocity();
	info.temporary = loot->temporary;
}

void FillProjectileInfo(FLPACKET_CREATEMINE& info, const CProjectile* projectile)
{
	info.id = projectile->get_id();
	info.archID = projectile->get_archetype()->get_id();
	info.launcherID = SUBOBJ_ID_NONE;
	info.orientation = Quaternion(projectile->get_orientation());
	info.ownerID = projectile->get_owner();
	info.position = projectile->get_position();
	info.unknown44 = 0;
	info.velocity = projectile->get_velocity();
}

void FillGuidedInfo(FLPACKET_CREATEGUIDED& info, const CGuided* guided)
{
	info.archID = guided->get_archetype()->get_id();
	info.unknown2C = 0;
	info.id = guided->get_id();
	info.position = guided->get_position();
	info.orientation = Quaternion(guided->get_orientation());
	info.ownerID = guided->get_owner();
	info.targetID = guided->get_target() != nullptr ? guided->get_target()->get_id() : 0;
	info.targetSubObj = guided->get_sub_target();
	info.launcherID = SUBOBJ_ID_NONE;
}

//-----------------------------------------------------------------------------
// Players
//-----------------------------------------------------------------------------

void StarSystem::enter(unsigned int client)
{
	if (!started)
	{
		startup();
	}

	if ((client & ID_MASK) == 0)
	{
		return;
	}

	observers.push_back(Observer(client));
	Observer* observer = &observers.back();

	if (!SinglePlayer())
	{
		// A multiplayer client loaded the solars itself: it gets the dynamic
		// ones, the damage of the others, their reputation, their guns'
		// targets and their running animations.
		Players.SendSystemID(client, get_id());
		const int vibe = Players[client].get_reputation();

		MetaNode<GameObject>* node = nullptr;
		while (solars.traverse(node))
		{
			GameObject* object = node->data;
			CSolar* solar = CObjectCast<CSolar>(const_cast<CObject*>(object->cobject()));
			if (solar != nullptr && solar->dynamic)
			{
				CSolarCreateInfo info;
				FillSolarInfo(info, solar);
				info.flagged = object->has_flag(client);
				pClient->Send_FLPACKET_SERVER_CREATESOLAR(client, info);
			}
			else
			{
				DamageList damage;
				damage.set_cause(DC_STATE);
				object->limit_damage(damage, 1.0f);
				if (!damage.damageEntries.empty())
				{
					pClient->Send_FLPACKET_SERVER_DAMAGEOBJECT(client, object->get_id(), damage);
				}
			}

			if (solar == nullptr)
			{
				continue;
			}

			FLPACKET_SETREPUTATION reputation;
			reputation.vibe = solar->vibe;
			Reputation::Vibe::AttitudeTowards(reputation.vibe, vibe, reputation.attitude);
			Reputation::Vibe::GetAffiliation(reputation.vibe, reputation.affiliation, false);
			pClient->Send_FLPACKET_SERVER_SETREPUTATION(client, reputation);

			CEquipTraverser traverser(EQUIP_GUN);
			for (CEquip* equip = solar->equipManager.Traverse(traverser); equip != nullptr; equip = solar->equipManager.Traverse(traverser))
			{
				if (!equip->IsFunctioning())
				{
					continue;
				}

				CSimple* target = nullptr;
				unsigned short subObj = SUBOBJ_ID_NONE;
				static_cast<CEGun*>(equip)->GetTarget(target, subObj);
				if (target != nullptr)
				{
					XSetTarget info;
					info.ship = solar->get_id();
					info.slot = equip->GetID();
					info.target = target->get_id();
					info.subObjID = subObj;
					pClient->Send_FLPACKET_COMMON_SETTARGET(client, info);
				}
			}

			std::vector<bool> active;
			if (solar->get_activate_state(active))
			{
				for (unsigned int index = 0; index < active.size(); index++)
				{
					if (active[index])
					{
						FLPACKET_ACTIVATEOBJECT info;
						info.id = solar->get_id();
						info.active = true;
						info.index = index;
						pClient->Send_FLPACKET_SERVER_ACTIVATEOBJECT(client, info);
					}
				}
			}
		}
	}

	// The ships: in single player at once, on a multiplayer server with the
	// observer's next update.
	MetaNode<GameObject>* node = nullptr;
	if (SinglePlayer())
	{
		CShipCreateInfo info;
		while (ships.traverse(node))
		{
			info.Clear();
			FillShipInfo(info, CObjectCast<CShip>(node->data));
			info.flagged = node->data->has_flag(client);
			observer->create_ship(info, node->data);
		}
	}
	else
	{
		while (ships.traverse(node))
		{
			if (!node->data->is_dead())
			{
				observer->add_object(node->data);
			}
		}
	}

	// The loot likewise.
	const unsigned int count = loot.count(OBJ_ALL);
	if (count == 0)
	{
		return;
	}

	if (SinglePlayer())
	{
		std::vector<FLPACKET_CREATELOOT_ITEM> items(count);
		std::vector<GameObject*> objects;
		unsigned int i = 0;
		node = nullptr;
		while (loot.traverse(node))
		{
			FillLootInfo(items[i], CObjectCast<CLoot>(node->data));
			items[i].flagged = node->data->has_flag(client);
			objects.push_back(node->data);
			i++;
		}

		// (The original read the packet's flag from the null node behind the
		// loop; Observer::create_loot sets it.)
		FLPACKET_CREATELOOT info;
		info.ownerID = 0;
		info.unknown04 = 5;
		info.items = items.data();
		info.count = static_cast<unsigned char>(count);
		observer->create_loot(info, objects);
	}
	else
	{
		node = nullptr;
		while (loot.traverse(node))
		{
			if (!node->data->is_dead())
			{
				observer->add_object(node->data);
			}
		}
	}
}

void StarSystem::remove_observer(unsigned int client)
{
	for (auto it = observers.begin(); it != observers.end(); ++it)
	{
		if (it->client == client)
		{
			observers.erase(it);
			break;
		}
	}

	// What the player owns here goes.
	MetaNode<GameObject>* node = nullptr;
	while (ships.traverse(node))
	{
		GameObject* ship = node->data;
		if (ship->csimple()->GetOwnerPlayer() == client && !ship->is_dead())
		{
			ship->object_destroyed(VANISH, ship->get_id());
		}
	}
}

void StarSystem::leave(unsigned int client, unsigned int to_system)
{
	remove_observer(client);
	Players[client].flush_visits();

	if (to_system != 0)
	{
		SystemExitMessage message;
		message.client = client;
		message.system = get_id();
		message.toSystem = to_system;
		SendControllerMessage(CONTROLLER_MSG_SYSTEM_EXIT, &message);
	}

	// A single player's system is unloaded when the player leaves it.
	if (SinglePlayer())
	{
		shutdown();
	}
}

void StarSystem::remove_client(unsigned int client)
{
	remove_observer(client);
	Players[client].flush_visits();

	if (Players[client].system != 0)
	{
		Players[client].system = 0;

		SystemExitMessage message;
		message.system = get_id();
		message.client = client;
		message.toSystem = 0;
		SendControllerMessage(CONTROLLER_MSG_SYSTEM_EXIT, &message);
	}

	if (SinglePlayer())
	{
		shutdown();
	}
}

void StarSystem::get_known_players(unsigned int client, std::set<unsigned int>& players)
{
	for (Observer& observer : observers)
	{
		if (observer.client == client)
		{
			observer.get_known_players(players);
			return;
		}
	}
}

unsigned int StarSystem::count_players(unsigned int client) const
{
	unsigned int count = 0;
	for (const Observer& observer : observers)
	{
		if (observer.client != client)
		{
			count++;
		}
	}
	return count;
}

void StarSystem::ship_group_changed(unsigned int ship)
{
	for (Observer& observer : observers)
	{
		observer.ship_group_changed(ship);
	}
}

//-----------------------------------------------------------------------------
// Objects
//-----------------------------------------------------------------------------

bool StarSystem::remove_solar(GameObject* solar)
{
	// Out of the solars and the spatial index; it waits among the dead.
	ForgetObject(solar->get_id());

	MetaNode<GameObject>* node = nullptr;
	while (solars.traverse(node))
	{
		if (node->data == solar)
		{
			solars.remove(node);

			ISpatialPartition* index = get_spatial(OBJ_SOLARS);
			if (index != nullptr)
			{
				index->remove(solar);
			}

			dead.append(solar);
			return true;
		}
	}
	return false;
}

void StarSystem::create_loot(unsigned int owner, unsigned int kind, const LootLaunch* launches, unsigned int count)
{
	// The loot objects, and one packet with all of them for the observers.
	std::vector<FLPACKET_CREATELOOT_ITEM> items(count);
	std::vector<GameObject*> objects;
	objects.reserve(count);

	for (unsigned int i = 0; i < count; i++)
	{
		const LootLaunch& launch = launches[i];

		Loot* object = new Loot;
		object->instantiate_cobject(launch.crate);

		CLoot* cloot = CObjectCast<CLoot>(object);
		CLoot::CreateParms parms;
		parms.id = launch.id;
		parms.objectDB = this;
		parms.hitPts = launch.hitPts;
		parms.position = launch.position;
		parms.ownerPlayer = 0;
		parms.orientation = launch.orientation;
		parms.velocity = launch.velocity;
		parms.angularVelocity = launch.angularVelocity;
		parms.owner = owner;
		parms.idsName = launch.infocard;
		parms.contents = launch.contents;
		parms.units = launch.units;
		parms.contentsHitPts = launch.contentsHitPts;
		parms.canAITractor = launch.canAITractor;
		parms.temporary = launch.temporary;
		cloot->init(parms);

		if ((launch.flag & ID_MASK) != 0)
		{
			object->set_flag(launch.flag, 1);
		}

		object->connect(this, nullptr);
		loot.add(object);
		objects.push_back(object);

		LootCreatedMessage message;
		message.id = parms.id;
		message.owner = owner;
		message.good = Arch2Good(launch.contents->get_id());
		message.units = launch.units;
		SendControllerMessage(CONTROLLER_MSG_LOOT_CREATED, &message);

		FillLootInfo(items[i], cloot);
	}

	FLPACKET_CREATELOOT info;
	info.ownerID = owner;
	info.unknown04 = kind;
	info.items = items.data();
	info.count = static_cast<unsigned char>(count);
	for (Observer& observer : observers)
	{
		observer.create_loot(info, objects);
	}
}

void StarSystem::launch_mine(const MineLaunch& launch)
{
	CFLIDMaker* ids = CFLIDMaker::GetInstance();
	if (ids == nullptr)
	{
		SERVER_ERROR("%s", "Failed to get instance of global ID maker.\n");
		return;
	}

	Mine* mine = new Mine;
	Archetype::Root* archetype = const_cast<Archetype::Mine*>(launch.mine);
	archetype->load();
	mine->instantiate_cobject(archetype);
	archetype->Release();

	CProjectile::CreateParms parms;
	parms.id = ids->AllocateObjectID();
	if ((parms.id & ID_MASK) == 0)
	{
		SERVER_ERROR("%s", "Failed to allocate valid ID for new mine.\n");
		return;
	}

	parms.objectDB = this;
	parms.ownerPlayer = 0;
	parms.position = launch.position;
	parms.orientation = launch.orientation;
	parms.velocity = launch.velocity;
	parms.angularVelocity = random_inside_sphere(launch.velocity.magnitude());
	parms.owner = launch.ownerID;
	CObjectCast<CMine>(mine)->init(parms);

	mine->connect(this, nullptr);
	mine->start();
	mines.add(mine);

	FLPACKET_CREATEMINE info;
	info.id = parms.id;
	info.archID = launch.mine->get_id();
	info.position = parms.position;
	info.orientation = Quaternion(parms.orientation);
	info.velocity = parms.velocity;
	info.angularVelocity = parms.angularVelocity;
	info.ownerID = launch.ownerID;
	info.launcherID = launch.launcherID;
	for (Observer& observer : observers)
	{
		observer.create_mine(info, mine);
	}
}

void StarSystem::explode_asteroid_mine(const FLPACKET_EXPLODEASTEROIDMINE& explosion)
{
	FLPACKET_EXPLODEASTEROIDMINE info;
	info.id = explosion.id;
	info.position = explosion.position;
	for (Observer& observer : observers)
	{
		observer.explode_asteroid_mine(info);
	}
}

void StarSystem::launch_countermeasure(const CounterMeasureLaunch& launch)
{
	CFLIDMaker* ids = CFLIDMaker::GetInstance();
	if (ids == nullptr)
	{
		SERVER_ERROR("%s", "Failed to get instance of global ID maker.\n");
		return;
	}

	CounterMeasure* counterMeasure = new CounterMeasure;
	Archetype::Root* archetype = const_cast<Archetype::CounterMeasure*>(launch.counterMeasure);
	archetype->load();
	counterMeasure->instantiate_cobject(archetype);
	archetype->Release();

	CProjectile::CreateParms parms;
	parms.id = ids->AllocateObjectID();
	if ((parms.id & ID_MASK) == 0)
	{
		// (The message is the mine's.)
		SERVER_ERROR("%s", "Failed to allocate valid ID for new mine.\n");
		return;
	}

	parms.objectDB = this;
	parms.ownerPlayer = 0;
	parms.position = launch.position;
	parms.orientation = launch.orientation;
	parms.velocity = launch.velocity;
	parms.angularVelocity = random_inside_sphere(launch.velocity.magnitude());
	parms.owner = launch.ownerID;
	CObjectCast<CCounterMeasure>(counterMeasure)->init(parms);

	counterMeasure->connect(this, nullptr);
	counterMeasure->start();
	counterMeasures.add(counterMeasure);

	FLPACKET_CREATECOUNTER info;
	info.id = parms.id;
	info.archID = launch.counterMeasure->get_id();
	info.position = parms.position;
	info.orientation = Quaternion(parms.orientation);
	info.velocity = parms.velocity;
	info.angularVelocity = parms.angularVelocity;
	info.ownerID = launch.ownerID;
	info.launcherID = launch.launcherID;
	for (Observer& observer : observers)
	{
		observer.create_countermeasure(info, counterMeasure);
	}
}

void StarSystem::launch_munition(const MunitionLaunch& launch)
{
	CFLIDMaker* ids = CFLIDMaker::GetInstance();
	if (ids == nullptr)
	{
		SERVER_ERROR("%s", "Failed to get instance of global ID maker.\n");
		return;
	}

	const unsigned int id = ids->AllocateObjectID();
	if (id == 0)
	{
		SERVER_ERROR("%s", "Failed to allocate valid, dynamic ID for guided object.\n");
		return;
	}

	GameObject* target = find(launch.targetID);

	Guided* guided = new Guided;
	Archetype::Root* archetype = const_cast<Archetype::Munition*>(launch.munition);
	archetype->load();
	guided->instantiate_cobject(archetype);
	archetype->Release();

	CGuided::CreateParms parms;
	parms.id = id;
	parms.objectDB = this;
	parms.position = launch.position;
	parms.ownerPlayer = 0;
	parms.orientation = launch.orientation;
	parms.velocity = launch.velocity;
	parms.owner = launch.ownerID;
	parms.subTarget = launch.targetSubObj;
	parms.target = target;
	CObjectCast<CGuided>(guided)->init(parms);

	this->guided.add(guided);
	guided->connect(this, nullptr);
	guided->start();

	std::vector<GameObject*> objects(1, guided);

	FLPACKET_CREATEGUIDED info;
	info.archID = launch.munition->get_id();
	info.id = parms.id;
	info.position = parms.position;
	info.unknown2C = 0;
	info.orientation = Quaternion(parms.orientation);
	info.ownerID = launch.ownerID;
	info.targetSubObj = launch.targetSubObj;
	info.targetID = launch.targetID;
	info.launcherID = launch.launcherID;
	for (Observer& observer : observers)
	{
		observer.create_guided(info, objects);
	}

	// The target's AI hears of the missile.
	if (target != nullptr && !target->is_dead())
	{
		CEqObj* eqobj = AsEqObj(target);
		IBehaviorManager* behavior = eqobj != nullptr ? eqobj->get_behavior_interface() : nullptr;
		if (behavior != nullptr)
		{
			struct
			{
				unsigned int owner;
				unsigned int missile;
			} data = { launch.ownerID, id };

			IBehaviorManager::Message message;
			message.type = BEHAVIOR_MSG_MISSILE;
			message.data = &data;
			behavior->receive(message);
		}
	}
}

void StarSystem::launch_projectiles(const ProjectileLaunch& launch)
{
	// A multiplayer server's bullets have no id and are not sent: the
	// clients simulate them from the fire message.
	Bullet* bullet = new Bullet;
	Archetype::Root* archetype = const_cast<Archetype::Munition*>(launch.munition);
	archetype->load();
	bullet->instantiate_cobject(archetype);
	archetype->Release();

	CProjectile::CreateParms parms;
	parms.owner = launch.ownerID;
	parms.position = launch.position;
	parms.objectDB = this;
	parms.orientation = launch.orientation;
	parms.velocity = launch.velocity;
	CObjectCast<CBeam>(bullet)->init(parms);

	bullet->connect(this, nullptr);
	bullets.add(bullet);
}

GameObject* StarSystem::create_asteroid(const unsigned int& id)
{
	SrvAsteroid::MedAsteroid* asteroid = new SrvAsteroid::MedAsteroid;
	asteroid->set_cobject(id);
	asteroid->connect(this, nullptr);
	asteroids.add(asteroid);

	return asteroid;
}

GameObject* StarSystem::create_asteroid_mine(const unsigned int& id)
{
	SrvAsteroid::MedMine* mine = new SrvAsteroid::MedMine;
	mine->set_cobject(id);
	mine->connect(this, nullptr);
	asteroids.add(mine);

	return mine;
}

Solar* StarSystem::read_solar(INI_Reader& ini)
{
	// An [Object] section of the system's file (null if it is no solar).
	CSolar::CreateParms parms;
	Archetype::Solar* archetype;
	CSolar::ReadObj(ini, archetype, parms);
	parms.objectDB = this;
	if (archetype == nullptr)
	{
		return nullptr;
	}

	archetype->load();
	Solar* solar = new Solar;
	solar->instantiate_cobject(archetype);
	CObjectCast<CSolar>(solar)->init(parms);
	solars.add(solar);
	archetype->Release();
	solar->connect(this, nullptr);
	solar->init_equipment();
	return solar;
}

Solar* StarSystem::create_solar(NewSolarInfo& info)
{
	// A solar made at run time (pub::SpaceObj::CreateSolar).
	Solar* solar = new Solar;
	Archetype::Root* archetype = Archetype::GetSolar(info.info.archID);
	archetype->load();
	solar->instantiate_cobject(archetype);
	archetype->Release();

	CSolar* csolar = CObjectCast<CSolar>(solar);
	CSolar::CreateParms parms;
	parms.id = info.info.id;
	parms.objectDB = this;
	parms.hitPts = static_cast<float>(info.info.hitPts);
	parms.position = info.info.pos;
	parms.ownerPlayer = 0;
	parms.orientation = Matrix(info.info.orientation);
	parms.visit = info.unknownB4;
	parms.base = info.info.base;
	parms.dockBase = info.info.base;
	parms.vibe = info.info.vibe;
	parms.voiceID = info.info.voiceID;
	parms.costume = info.info.costume;
	if (info.info.unknown6C != 0)
	{
		parms.equipment = Loadout::Get(info.info.unknown6C)->equipment;
	}
	parms.equipment.append(info.info.equipment);
	parms.collisionGroups = info.info.collisionGroups;
	parms.nickname = info.nickname;
	parms.destructible = true;
	parms.dynamic = info.info.dynamic;
	csolar->init(parms);

	if ((info.flag & ID_MASK) != 0)
	{
		solar->set_flag(info.flag, 1);
	}

	solar->connect(this, nullptr);
	solar->init_equipment();
	solars.add(solar);

	ISpatialPartition* index = get_spatial(OBJ_SOLARS);
	if (index != nullptr)
	{
		index->add(ISpatialPartition::Entry(solar, solar->get_position(), csolar->radius));
	}

	csolar->enable_collisions_r(true);

	for (Observer& observer : observers)
	{
		info.info.flagged = solar->has_flag(observer.client);
		info.info.unknownB0 = Players[observer.client].reputation;
		observer.create_solar(info.info, solar);
	}
	return solar;
}

Ship* StarSystem::create_ship(const NewShipInfo& in)
{
	// A ship (pub::SpaceObj::Create, a player's launch): a player's ship in
	// single player has its CShip made by the client already.
	Ship* ship = new Ship;
	CShipCreateInfo info = in.info;
	CShip* cship;

	if (info.ownerPlayer != 0 && SinglePlayer())
	{
		ship->set_cobject(in.info.id);
		cship = CObjectCast<CShip>(ship);
	}
	else
	{
		Archetype::Root* archetype = Archetype::GetShip(info.archID);
		archetype->load();
		ship->instantiate_cobject(archetype);
		archetype->Release();
		cship = CObjectCast<CShip>(ship);

		CShip::CreateParms parms;
		parms.id = info.id;
		parms.objectDB = this;
		parms.ownerPlayer = info.ownerPlayer;
		parms.hitPts = static_cast<float>(info.hitPts);
		parms.position = info.pos;
		parms.orientation = Matrix(info.orientation);
		parms.velocity = info.velocity;
		parms.angularVelocity = info.angularVelocity;
		parms.usingTradelane = info.usingTradelane;
		parms.vibe = info.vibe;
		parms.rank = info.rank;
		parms.voiceID = info.voiceID;
		parms.costume = info.costume;
		if (info.unknown6C != 0)
		{
			parms.equipment = Loadout::Get(info.unknown6C)->equipment;
		}
		parms.equipment.append(info.equipment);
		parms.collisionGroups = info.collisionGroups;
		parms.groupName = info.groupName;
		parms.base = info.base;
		cship->init(parms);

		if (info.ownerPlayer != 0 && Players[info.ownerPlayer].group != nullptr)
		{
			cship->groupID = Players[info.ownerPlayer].group->GetID();
		}
	}

	if ((in.flag & ID_MASK) != 0)
	{
		ship->set_flag(in.flag, 1);
	}

	ship->connect(this, nullptr);
	ship->init_equip_ids(in.equipIdMaker, in.data);
	ships.add(ship);

	if (!SinglePlayer() || info.ownerPlayer != 0)
	{
		cship->enable_collisions_r(true);
	}

	// The other players are told (the owner made it).
	for (Observer& observer : observers)
	{
		if (observer.client != info.ownerPlayer)
		{
			info.flagged = ship->has_flag(observer.client);
			observer.create_ship(info, ship);
		}
	}
	return ship;
}

void StarSystem::object_destroyed(GameObject* object, DestroyType type)
{
	// A player's ship: the player's trade ends, the controllers hear of it.
	const unsigned int client = object->csimple()->GetOwnerPlayer();
	if (client != 0)
	{
		const unsigned int id = object->get_id();
		if (Players.is_valid_ship_owner(client, id))
		{
			PlayerData& player = Players[client];
			player.terminate_trade();
			player.stop_trade_request(true);
			if (type == FUSE)
			{
				player.set_hull_status(0.0f, false);
			}
			player.ship = 0;

			ShipDestroyedMessage message = {};
			message.client = client;
			message.system = player.system;
			SendControllerMessage(CONTROLLER_MSG_PLAYER_SHIP_DESTROYED, &message);
		}
	}

	for (Observer& observer : observers)
	{
		observer.destroy_object(object, type);
	}
}

void StarSystem::explosion(const ExplosionDamageEvent& event)
{
	// Every object within the radius but those of the exploding part's own
	// collision group.
	GameObject* attacker = find(event.attackerID);
	CObject* collisions[60];
	const int count = PhySys::FindSphereCollisions(get_id(), event.position, event.explosion->radius, collisions, 60);

	std::vector<CObject*> objects;
	objects.reserve(count);
	for (int i = 0; i < count; i++)
	{
		const char* group = PhySys::GetCollisionGroup(collisions[i]);
		if (event.collisionGroup == nullptr || group == nullptr || _stricmp(event.collisionGroup, group) != 0)
		{
			objects.push_back(GetRoot(collisions[i]));
		}
	}

	// The damage, once per object (not the exploding projectile's own);
	// players hurt each other only where that is allowed.
	if (event.explosion->hullDamage > 0.0f || event.explosion->energyDamage > 0.0f)
	{
		std::vector<unsigned int> damaged;
		for (CObject* collision : objects)
		{
			CSimple* simple = CObjectCast<CSimple>(collision);
			if (simple == nullptr)
			{
				continue;
			}

			const unsigned int id = simple->get_id();
			if (id == event.projectileID || std::find(damaged.begin(), damaged.end(), id) != damaged.end())
			{
				continue;
			}
			damaged.push_back(id);

			GameObject* object = find(id);
			if (object == nullptr || object->is_dead())
			{
				continue;
			}
			if (!allowPvP && attacker != nullptr && attacker->is_player() && object->is_player())
			{
				continue;
			}

			DamageList damage;
			damage.set_cause(event.cause);
			damage.set_inflictor_id(event.attackerID);
			if (attacker != nullptr)
			{
				damage.set_inflictor_owner_player(attacker->csimple()->GetOwnerPlayer());
			}
			object->process_explosion_damage(event, damage);
			object->apply_damage_list(damage);
		}
	}

	// The impulse pushes the AI objects away from the centre. (As shipped:
	// an object in the list twice is pushed twice.)
	if (event.explosion->impulse != 0.0f)
	{
		for (CObject* collision : objects)
		{
			CSimple* simple = CObjectCast<CSimple>(collision);
			if (simple == nullptr || simple->GetOwnerPlayer() != 0)
			{
				continue;
			}

			Vector direction = simple->get_center_of_mass() - event.position;
			const float lengthSq = direction.magnitude_squared();
			if (lengthSq != 0.0f)
			{
				direction *= 1.0f / sqrtf(lengthSq);
			}
			else
			{
				direction = random_on_unit_sphere();
			}
			direction *= event.explosion->impulse;

			if (simple->physical != nullptr)
			{
				PhySys::AddImpulseAtPoint(simple, direction, event.position);
			}
		}
	}
}

void StarSystem::damage_applied(GameObject* object, DamageList& damage)
{
	if (damage.damageEntries.empty())
	{
		return;
	}

	// A player's ship keeps the player's equipment, collision groups and hull
	// up to date.
	const unsigned int id = object->get_id();
	const unsigned int client = object->csimple()->GetOwnerPlayer();
	CEqObj* eqobj = AsEqObj(object);
	if (Players.is_valid_ship_owner(client, id) && eqobj != nullptr)
	{
		PlayerData& player = Players[client];
		for (const DamageEntry& entry : damage.damageEntries)
		{
			if (SubObjectID::IsEquipID(entry.subObj))
			{
				if (entry.fate == DamageEntry::SOF_ALIVE)
				{
					EquipDesc item;
					CEquip* equip = eqobj->equipManager.FindByID(entry.subObj);
					if (equip != nullptr && equip->GetEquipDesc(item))
					{
						player.modify_item(item.id, item.hardpoint, item.count, item.status, item.equipped, false);
					}
				}
				else
				{
					player.remove_item(entry.subObj, -1, false);
				}
			}
			else if (SubObjectID::IsArchGroupID(entry.subObj))
			{
				CArchGroup* group = eqobj->archGroupManager.FindByID(entry.subObj);
				if (group != nullptr)
				{
					player.set_group_health(entry.subObj, group->GetRelativeHealth());
				}
			}
			else if (entry.subObj == SUBOBJ_ID_ROOT)
			{
				player.set_hull_status(eqobj->get_relative_health(), false);
			}
		}
	}

	// The observers are told; of a solar, the destroyed parts are a list of
	// their own.
	DamageList destroyed;
	if (CObjectCast<CSolar>(const_cast<CObject*>(object->cobject())) != nullptr)
	{
		for (const DamageEntry& entry : damage.damageEntries)
		{
			if (entry.fate != DamageEntry::SOF_ALIVE)
			{
				destroyed.damageEntries.push_back(entry);
			}
		}
	}

	for (Observer& observer : observers)
	{
		observer.damage_object(object->get_id(), damage, destroyed);
	}
}

void StarSystem::update_object(const SSPObjUpdateInfo& info, unsigned int client)
{
	// A position update of a player's ship: its remote simulation takes it,
	// the other players are told.
	MetaNode<GameObject>* node = nullptr;
	while (ships.traverse(node))
	{
		CSimple* simple = CObjectCast<CSimple>(node->data);
		if (simple->get_id() != info.objID)
		{
			continue;
		}

		PhySys::RCSet(simple, info.pos, info.dir, info.timestamp);

		SSPObjUpdateInfoSimple update;
		update.timestamp = static_cast<float>(info.timestamp);
		update.state = info.state;
		update.objID = info.objID;
		update.dir = info.dir;
		update.pos = info.pos;
		update.throttle = info.throttle;
		for (Observer& observer : observers)
		{
			if (observer.client != client)
			{
				observer.update_object(update);
			}
		}
		return;
	}
}

unsigned int StarSystem::find_objects(unsigned int* ids, unsigned int max_ids, const Vector& position, float radius, unsigned int types)
{
	unsigned int count = 0;
	if ((types & OBJ_SHIPS) != 0)
	{
		count = ships.find(ids, max_ids, position, radius, types);
	}

	if ((types & OBJ_SOLARS) == 0)
	{
		return count;
	}

	if (radius <= 0.0f)
	{
		count += solars.find(ids + count, max_ids - count, position, radius, types);
		return count;
	}

	// With a radius the solars come from the spatial index.
	ISpatialPartition* index = get_spatial(OBJ_SOLARS);
	if (index != nullptr)
	{
		ISpatialPartition::Sphere sphere(position, radius);
		auto result = std::make_unique<ISpatialPartition::Result<0x800>>();
		index->query(sphere, *result);
		for (unsigned int i = 0; i < result->count && count < max_ids; i++)
		{
			IObjRW* object = (*result)[i];
			unsigned int type;
			if (object->get_type(type) == 0 && (types & type) != 0)
			{
				ids[count++] = object->get_id();
			}
		}
	}
	return count;
}

void StarSystem::update(float delta)
{
	// The objects in steps of at most a fifth of a second on a multiplayer
	// server.
	const double total = delta;
	double elapsed = 0.0;
	if (!SinglePlayer() && delta > MAX_STEP)
	{
		delta = MAX_STEP;
	}

	auto result = std::make_unique<ISpatialPartition::Result<0x800>>();
	while (elapsed < total)
	{
		elapsed += delta;

		ships.update(delta, dead);
		guided.update(delta, dead);

		// The solars near a player, and the objects with docking ships.
		ISpatialPartition* index = get_spatial(OBJ_SOLARS);
		if (index != nullptr)
		{
			result->count = 0;
			for (Observer& observer : observers)
			{
				GameObject* ship = FindGameObject(Players[observer.client].ship);
				if (ship != nullptr)
				{
					index->query(ISpatialPartition::Sphere(ship->get_position(), activeRange), *result);
				}
			}

			MetaNode<GameObject>* node = nullptr;
			while (active.traverse(node))
			{
				if (node->data != nullptr)
				{
					result->add(node->data);
				}
			}

			if (result->count > 1)
			{
				result->count = RemoveDuplicates(result->objects, result->count);
			}

			// (All of them are the server's objects.)
			for (unsigned int i = 0; i < result->count; i++)
			{
				static_cast<GameObject*>((*result)[i])->update(delta);
			}
		}

		loot.update(delta, dead);
		bullets.update(delta, dead);
		mines.update(delta, dead);
		counterMeasures.update(delta, dead);
		CmnAsteroid::Update(this, delta);
		SrvAsteroid::Update(this);
		asteroids.update(delta, dead);

		DeleteObjects(dead);

		// The ships that reached a dock land (or moor).
		if (!pending.empty())
		{
			std::list<unsigned int> leaving;
			for (const Pending& docking : pending)
			{
				GameObject* object = docking.object.get();
				GameObject* host = docking.host.get();
				unsigned int hostID = 0;
				if (host != nullptr && AsEqObj(host)->base == 0)
				{
					hostID = host->get_id();
				}

				DockedMessage message;
				message.ship = object->get_id();
				message.target = docking.target;
				message.host = hostID;
				message.landed = docking.lands;
				if (docking.lands)
				{
					for (Observer& observer : observers)
					{
						observer.land(object->get_id(), hostID, docking.target);
					}
					SendControllerMessage(CONTROLLER_MSG_DOCKED, &message);

					// An AI ship is gone; a player leaves the system.
					const unsigned int client = object->csimple()->GetOwnerPlayer();
					if (client == 0)
					{
						object->object_destroyed(VANISH, 0);
					}
					else
					{
						leaving.push_back(client);
					}
				}
				else
				{
					SendControllerMessage(CONTROLLER_MSG_DOCKED, &message);
				}
			}

			for (unsigned int client : leaving)
			{
				leave(client, 0);
			}
			pending.clear();
		}

		// A multiplayer server moves the bullets and runs the physics.
		if (!SinglePlayer() && !observers.empty())
		{
			MetaNode<GameObject>* node = nullptr;
			while (bullets.traverse(node))
			{
				CObjectCast<CBeam>(node->data)->move(delta);
			}

			PhySys::Update(system->get_id(), delta);
			process_collisions();
		}

		if (total - elapsed < delta)
		{
			delta = static_cast<float>(total - elapsed);
		}
	}

	for (Observer& observer : observers)
	{
		observer.update(total);
	}

	// The players whose affiliation changed: the players who know their ship
	// are told (a player in a base: only the player).
	std::map<unsigned int, unsigned int>* changed = Reputation::GetChangedAffiliationClientMap();
	if (changed == nullptr)
	{
		return;
	}

	for (const auto& entry : *changed)
	{
		const unsigned int client = entry.first;
		const unsigned int ship = Players[client].ship;
		unsigned int affiliation = static_cast<unsigned int>(-1);
		const int vibe = Players[client].reputation;
		Reputation::Vibe::GetAffiliation(vibe, affiliation, false);

		if (ship != 0)
		{
			GameObject* object = FindGameObject(ship);
			for (Observer& observer : observers)
			{
				if (observer.knows(object))
				{
					pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_2(observer.client, ship, affiliation);
				}
			}
		}
		else
		{
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_2(client, 0, affiliation);
		}
	}
	changed->clear();
}

void StarSystem::add_active(GameObject* object)
{
	// Solars are updated when a player is near; with docking ships they are
	// updated all the time.
	if ((object->get_object_type() & OBJ_SOLARS) != 0)
	{
		active.append(object);
	}
}

void StarSystem::remove_active(GameObject* object)
{
	MetaNode<GameObject>* node = nullptr;
	while (active.traverse(node))
	{
		if (node->data == object)
		{
			active.remove(node);
			return;
		}
	}
}

GameObject* StarSystem::find_solar(const unsigned int& nickname)
{
	MetaNode<GameObject>* node = nullptr;
	while (solars.traverse(node))
	{
		if (CObjectCast<CSolar>(node->data)->nickname == nickname)
		{
			return node->data;
		}
	}
	return nullptr;
}

GameObject* StarSystem::find(unsigned int id)
{
	// Every list but the bullets and the dead.
	if ((id & ID_MASK) == 0)
	{
		return nullptr;
	}

	if (id & SysDB::solarHashConst)
	{
		for (ObjectList* list : { &solars, &asteroids })
		{
			MetaNode<GameObject>* node = list->find(id);
			if (node != nullptr)
			{
				return node->data;
			}
		}
	}
	else
	{
		for (ObjectList* list : { &ships, &loot, &guided, &mines, &counterMeasures })
		{
			MetaNode<GameObject>* node = list->find(id);
			if (node != nullptr)
			{
				return node->data;
			}
		}
	}
	return nullptr;
}

GameObject* StarSystem::find(unsigned int id, unsigned int types)
{
	// The list of the first of the types (all lists for OBJ_ALL).
	if ((id & ID_MASK) == 0)
	{
		return nullptr;
	}

	if (types == OBJ_ALL)
	{
		return find(id);
	}

	ObjectList* list;
	if ((types & OBJ_SHIPS) != 0)
	{
		list = &ships;
	}
	else if ((types & OBJ_LOOT) != 0)
	{
		list = &loot;
	}
	else if ((types & OBJ_SOLARS) != 0)
	{
		list = &solars;
	}
	else if ((types & OBJ_MINE) != 0)
	{
		list = &mines;
	}
	else if ((types & OBJ_GUIDED) != 0)
	{
		list = &guided;
	}
	else if ((types & OBJ_COUNTERMEASURE) != 0)
	{
		list = &counterMeasures;
	}
	else if ((types & OBJ_ASTEROIDS) != 0)
	{
		list = &asteroids;
	}
	else
	{
		return nullptr;
	}

	MetaNode<GameObject>* node = list->find(id);
	return node != nullptr ? node->data : nullptr;
}

//-----------------------------------------------------------------------------
// Docking, launching and jumping
//-----------------------------------------------------------------------------

void StarSystem::jump_out(GameObject* object, EqObj* gate)
{
	// A ship went into a jump gate or hole: the AI ships around hear of it,
	// the controllers and the observers too. A player's ship is invulnerable
	// while it jumps; an AI ship flies on without collisions for a while.
	Ship* ship = static_cast<Ship*>(object);
	if (ship->jumpGate != 0)
	{
		return;
	}

	MetaNode<GameObject>* node = nullptr;
	while (ships.traverse(node))
	{
		if (node->data->csimple()->GetOwnerPlayer() != 0)
		{
			continue;
		}

		IBehaviorManager* behavior = CObjectCast<CShip>(node->data)->get_behavior_interface();
		if (behavior != nullptr)
		{
			struct
			{
				unsigned int gate;
				unsigned int type;
				unsigned int ship;
			} data;
			data.ship = object->get_id();
			data.gate = gate->get_id();
			gate->get_type(data.type);

			IBehaviorManager::Message message;
			message.type = BEHAVIOR_MSG_OBJECT_GONE;
			message.data = &data;
			behavior->receive(message);
		}
	}

	JumpOutMessage message;
	message.ship = object->get_id();
	message.gate = gate->get_id();
	message.system = system->get_id();
	SendControllerMessage(CONTROLLER_MSG_JUMP_OUT, &message);

	for (Observer& observer : observers)
	{
		observer.switch_out(object->get_id(), gate->get_id());
	}

	ship->jumpGate = gate->get_id();

	const bool gateOrHole = (gate->get_object_type() & (OBJ_JUMP_GATE | OBJ_JUMP_HOLE)) != 0;
	if (object->csimple()->GetOwnerPlayer() == 0)
	{
		if (SinglePlayer())
		{
			CObjectCast<CShip>(object)->launchClear = false;
		}
		else
		{
			CObjectCast<CShip>(object)->enable_collisions_r(false);
			ship->jumpTimer = gateOrHole ? JUMP_TIME : NO_JUMP_TIME;
		}
	}
	else if (gateOrHole)
	{
		Invulnerability invulnerability;
		invulnerability.id = 2;
		invulnerability.invulnerable = true;
		invulnerability.playerProof = true;
		invulnerability.maxHitPtsLoss = 0.0f;
		object->set_invulnerability(invulnerability);
	}
}

void StarSystem::jump_in(GameObject* ship, GameObject* gate, const Vector& position, const Matrix& orientation)
{
	// A ship arrives through a gate or hole (an AI ship flies out of it) or
	// an airlock; the observers that know the ship are told.
	unsigned int type = 0;
	if (gate != nullptr)
	{
		type = gate->get_object_type();
	}

	if (ship->csimple()->GetOwnerPlayer() == 0)
	{
		if ((type & OBJ_JUMP_GATE) != 0 || (type & OBJ_JUMP_HOLE) != 0)
		{
			CObjectCast<CShip>(ship)->jump_in(ship, position, orientation, 0.5f);
		}
		else if ((type & OBJ_AIRLOCK_GATE) != 0)
		{
			CObjectCast<CShip>(ship)->airlock_in(position, orientation);
		}
	}

	FLPACKET_SYSTEM_SWITCH_IN info;
	info.unknown00 = ship->get_id();
	info.unknown04 = type;
	info.unknown08 = position;
	info.unknown14 = Quaternion(orientation);
	for (Observer& observer : observers)
	{
		if (observer.knows(ship))
		{
			pClient->Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(observer.client, info);
		}
	}
}

void StarSystem::find_docking(std::list<IObjRW*>& objects, unsigned int base)
{
	// The solars and ships that dock with the base (any base for 0), and
	// (base 0) the gates themselves.
	MetaNode<GameObject>* node = nullptr;
	while (solars.traverse(node))
	{
		GameObject* object = node->data;
		CSolar* solar = CObjectCast<CSolar>(object);
		if (solar->dockTarget != 0)
		{
			if (base == 0 || solar->dockTarget == base)
			{
				objects.push_back(object);
			}
		}
		else if (solar->type == (solar->type & OBJ_GATES) && base == 0)
		{
			objects.push_back(object);
		}
	}

	node = nullptr;
	while (ships.traverse(node))
	{
		GameObject* object = node->data;
		CEqObj* eqobj = AsEqObj(object);
		if (eqobj->dockTarget != 0 && (base == 0 || eqobj->dockTarget == base))
		{
			objects.push_back(object);
		}
	}
}

void StarSystem::launch(GameObject* ship, GameObject* from, int dock)
{
	// An AI ship leaves a dock (pub::SpaceObj::Launch).
	if (ship->csimple()->GetOwnerPlayer() != 0)
	{
		SERVER_ERROR("%s", "StarSystem::launch() called on a player!");
		return;
	}

	CObjectCast<CShip>(ship)->launch(ship, AsEqObj(from), dock);
	static_cast<Ship*>(ship)->set_launch_invulnerable();
}

void StarSystem::remove_object(unsigned int id)
{
	// The AI of the ships and solars forgets it.
	MetaNode<GameObject>* node = nullptr;
	while (ships.traverse(node))
	{
		node->data->notify_behavior(id);
	}

	node = nullptr;
	while (solars.traverse(node))
	{
		node->data->notify_behavior(id);
	}
}

void StarSystem::remove_ship(GameObject* ship, PhySys::CreateParms* parms)
{
	// A ship leaves the system (it docks or jumps): the other observers
	// forget it, it leaves the list of ships and the physics.
	const unsigned int client = ship->csimple()->GetOwnerPlayer();
	for (Observer& observer : observers)
	{
		if (observer.client != client)
		{
			observer.destroy_object(ship, VANISH);
		}
	}

	ForgetObject(ship->get_id());

	MetaNode<GameObject>* node = nullptr;
	while (ships.traverse(node))
	{
		if (node->data == ship)
		{
			ships.remove(node);
			break;
		}
	}

	ship->disconnect(parms);
}

void StarSystem::add_ship(GameObject* ship, PhySys::CreateParms* parms, const Vector& position, const Matrix& orientation)
{
	// A ship comes into the system at the given place; every observer is
	// told.
	parms->system = get_id();

	CObject* cobject = ship->cobj;
	cobject->transform.set_position(position);
	cobject->transform.set_orientation(orientation);
	DALib::Engine->update_instance(cobject->index, 0, 0.0f);

	ship->connect(this, parms);
	ships.add(ship);

	CShipCreateInfo info;
	CShip* cship = CObjectCast<CShip>(ship);
	if (cship != nullptr)
	{
		FillShipInfo(info, cship);
	}

	for (Observer& observer : observers)
	{
		info.flagged = ship->has_flag(observer.client);
		observer.create_ship(info, ship);
	}
}

void StarSystem::queue_dock(GameObject* object, EqObj* host, unsigned int target, bool lands)
{
	Pending docking;
	docking.object = object;
	docking.host = host;
	docking.target = target;
	docking.lands = lands;
	pending.push_back(docking);
}

bool StarSystem::activate(GameObject* object, bool active, unsigned int index)
{
	// An animation of an object (a docking ring, a gate) starts or stops:
	// the clients that know the object are told (a solar's: all of them).
	EqObj* eqobj = dynamic_cast<EqObj*>(object);
	if (eqobj == nullptr)
	{
		return false;
	}

	const int state = eqobj->activate(active, index);
	if (state == 0)
	{
		return false;
	}

	if (state == 1)
	{
		const bool solar = CObjectCast<CSolar>(const_cast<CObject*>(object->cobject())) != nullptr;

		FLPACKET_ACTIVATEOBJECT info;
		info.id = object->get_id();
		info.active = active;
		info.index = index;
		for (Observer& observer : observers)
		{
			if (solar || observer.knows(object))
			{
				pClient->Send_FLPACKET_SERVER_ACTIVATEOBJECT(observer.client, info);
			}
		}
	}
	return true;
}

//-----------------------------------------------------------------------------
// Collisions
//-----------------------------------------------------------------------------

void StarSystem::munition_collision(const SSPMunitionCollisionInfo& info)
{
	// A munition hit an object; players hurt each other only where that is
	// allowed.
	GameObject* target = find(info.unknown08);
	GameObject* attacker = find(info.unknown04);
	if (!allowPvP && attacker != nullptr && attacker->is_player() && (target == nullptr || target->is_player()))
	{
		return;
	}
	if (target == nullptr || target->is_dead())
	{
		return;
	}

	MunitionImpact impact;
	impact.munition = static_cast<const Archetype::Munition*>(Archetype::GetEquipment(info.unknown00));
	impact.attackerID = info.unknown04;
	impact.subObj = static_cast<unsigned short>(info.unknown0C);
	impact.position = info.pos;

	// A bullet is a gun's damage, a missile a missile's (3); anything else a
	// collision.
	DamageList damage;
	const unsigned int type = impact.munition->type;
	if (type == OBJ_BULLET)
	{
		damage.set_cause(DC_GUN);
	}
	else
	{
		damage.set_cause(type == OBJ_GUIDED ? static_cast<DamageCause>(3) : DC_COLLISION);
	}
	damage.set_inflictor_id(info.unknown04);
	if (attacker != nullptr)
	{
		damage.set_inflictor_owner_player(attacker->csimple()->GetOwnerPlayer());
	}

	target->process_munition_impact(impact, damage);
	target->apply_damage_list(damage);
}

void StarSystem::badlands_collision(const SSPBadLandsObjCollisionInfo& info)
{
	// What flies into the bad lands is destroyed, unless it is invulnerable.
	GameObject* object = find(info.unknown04);
	if (object != nullptr && !object->is_dead() && !object->is_invulnerable())
	{
		object->object_destroyed(FUSE, info.unknown00);
	}
}

void StarSystem::object_collision(const SSPObjCollisionInfo& info, GameObject* object)
{
	// Two objects collided: the damage to 'object'.
	GameObject* other = find(info.unknown00);
	if (!allowPvP && other != nullptr && other->is_player() && (object == nullptr || object->is_player()))
	{
		return;
	}
	if (object == nullptr || object->is_dead())
	{
		return;
	}

	DamageHit hit;
	hit.subObj = static_cast<unsigned short>(info.unknown0C);
	hit.damage = info.unknown10;
	hit.attackerID = info.unknown00;

	DamageList damage;
	damage.set_cause(DC_COLLISION);
	damage.set_inflictor_id(hit.attackerID);
	if (other != nullptr)
	{
		damage.set_inflictor_owner_player(other->csimple()->GetOwnerPlayer());
	}

	object->process_damage_hit(hit, damage);
	object->apply_damage_list(damage);
}

void StarSystem::find_collider(const CObject* object, unsigned int part, GameObject*& found, unsigned short& sub_obj)
{
	// The server object of a collision partner: a beam by its CObject among
	// the bullets, anything else by the id of its root; an EqObj's part gives
	// the sub-object, which a functioning shield takes for any part but its
	// own.
	found = nullptr;
	sub_obj = SUBOBJ_ID_NONE;

	CSimple* root = CObjectCast<CSimple>(GetRoot(object));
	if (root == nullptr)
	{
		return;
	}

	if (CObjectCast<CBeam>(root) == nullptr)
	{
		found = find(root->get_id());
	}
	else
	{
		MetaNode<GameObject>* node = nullptr;
		while (bullets.traverse(node))
		{
			if (node->data->cobject() == object)
			{
				found = node->data;
				break;
			}
		}
	}

	if (found == nullptr)
	{
		return;
	}

	CEqObj* eqobj = AsEqObj(found);
	if (eqobj == nullptr)
	{
		sub_obj = SUBOBJ_ID_ROOT;
		return;
	}

	INSTANCE_INDEX instance = object->part_to_inst(part);
	if (instance == -1)
	{
		instance = object->get_index();
	}
	sub_obj = eqobj->inst_to_subobj_id(instance);

	if (!SubObjectID::IsShieldEquipID(sub_obj))
	{
		CEShield* shield = CEShield::cast(eqobj->equipManager.FindFirst(EQUIP_SHIELD));
		if (shield != nullptr && shield->IsFunctioning())
		{
			sub_obj = shield->GetID();
		}
	}
}

void StarSystem::process_collisions()
{
	// The beams make their collisions, then every collision of the physics
	// step goes to both objects.
	MetaNode<GameObject>* node = nullptr;
	while (bullets.traverse(node))
	{
		PhySys::GenerateCollisions(CObjectCast<CBeam>(node->data));
	}

	const PhySys::CollisionEvent* event;
	const PhySys::CollisionEvent* end;
	PhySys::GetCollisions(get_id(), event, end);
	for (; event != end; ++event)
	{
		GameObject* a;
		unsigned short subA;
		find_collider(event->objA, event->partA, a, subA);
		if (a == nullptr)
		{
			continue;
		}

		GameObject* b;
		unsigned short subB;
		find_collider(event->objB, event->partB, b, subB);
		if (b == nullptr)
		{
			continue;
		}

		ObjCollision collision;
		collision.subObj = subA;
		collision.other = b;
		collision.otherSubObj = subB;
		collision.position = event->position;
		collision.normal = event->normal;
		collision.impulse = event->impulse;
		a->process_collision(collision);

		ObjCollision reverse;
		reverse.subObj = subB;
		reverse.other = a;
		reverse.otherSubObj = subA;
		reverse.position = event->position;
		reverse.normal = -event->normal;
		reverse.impulse = -event->impulse;
		b->process_collision(reverse);
	}
}

//-----------------------------------------------------------------------------
// IObjDB
//-----------------------------------------------------------------------------

IObjRW* StarSystem::find_object(const unsigned int& id)
{
	return find(id);
}

IObjRW* StarSystem::traverse(Iterator& it)
{
	// The objects of the iterator's types, list by list (ships and solars
	// tested by their type unless all of them are asked for).
	IObjRW* object = nullptr;
	if ((it.types & OBJ_SHIPS) != 0 &&
		(object = TraverseList(it.types, &ships, it.node, it.list, (it.types & OBJ_SHIPS) != OBJ_SHIPS)) != nullptr)
	{
		return object;
	}
	if ((it.types & OBJ_SOLARS) != 0 &&
		(object = TraverseList(it.types, &solars, it.node, it.list, (it.types & OBJ_SOLARS) != OBJ_SOLARS)) != nullptr)
	{
		return object;
	}
	if ((it.types & OBJ_LOOT) != 0 && (object = TraverseList(it.types, &loot, it.node, it.list, false)) != nullptr)
	{
		return object;
	}
	if ((it.types & OBJ_GUIDED) != 0 && (object = TraverseList(it.types, &guided, it.node, it.list, false)) != nullptr)
	{
		return object;
	}
	if ((it.types & OBJ_BULLET) != 0 && (object = TraverseList(it.types, &bullets, it.node, it.list, false)) != nullptr)
	{
		return object;
	}
	if ((it.types & OBJ_MINE) != 0 && (object = TraverseList(it.types, &mines, it.node, it.list, false)) != nullptr)
	{
		return object;
	}
	if ((it.types & OBJ_COUNTERMEASURE) != 0 && (object = TraverseList(it.types, &counterMeasures, it.node, it.list, false)) != nullptr)
	{
		return object;
	}
	if ((it.types & OBJ_ASTEROID) != 0)
	{
		object = TraverseList(it.types, &asteroids, it.node, it.list, false);
	}
	return object;
}

//-----------------------------------------------------------------------------
// What the observers are told
//-----------------------------------------------------------------------------

void StarSystem::send_cargo(GameObject* object)
{
	// The cargo of an object changed (after a trade): the other players are
	// told.
	for (Observer& observer : observers)
	{
		if (object->csimple()->GetOwnerPlayer() != observer.client)
		{
			observer.send_equipment(object);
		}
	}
}

void StarSystem::spawn_loot(const Vector& position, unsigned int crate, unsigned int contents, unsigned int units)
{
	// Loot dropped into space (mined): the units of the contents in a crate
	// (0: the contents' loot appearance), drifting at random.
	LootLaunch loot;
	loot.id = CFLIDMaker::GetInstance()->AllocateObjectID();
	loot.contents = Archetype::GetEquipment(contents);
	if (loot.contents == nullptr)
	{
		return;
	}

	loot.contentsHitPts = loot.contents->hitPoints;
	loot.units = units;
	if (crate != 0)
	{
		loot.crate = Archetype::GetEquipment(crate);
	}
	if (loot.crate == nullptr)
	{
		loot.crate = loot.contents->get_loot_appearance();
	}
	if (loot.crate == nullptr)
	{
		return;
	}

	loot.hitPts = loot.crate->hitPoints;
	loot.position = position;
	loot.orientation.set_identity();
	loot.velocity = random_inside_sphere(20.0f);
	loot.angularVelocity = random_inside_sphere(3.0f);
	create_loot(0, LOOT_SPAWNED, &loot, 1);
}

void StarSystem::send_comm(unsigned int sender, unsigned int receiver, unsigned int voice, Costume costume, unsigned int name,
	unsigned int* lines, int line_count, unsigned int type, float radio_silence, bool global)
{
	// To the receiver's player; global ones to every player whose ship is
	// within 10 km of the sender (to everyone if the sender is no object).
	Vector position;
	const bool noSender = (sender & ID_MASK) == 0;
	if (!noSender)
	{
		GameObject* object = find(sender);
		if (object == nullptr)
		{
			return;
		}
		position = object->get_position();
	}

	for (Observer& observer : observers)
	{
		const unsigned int client = observer.client;
		if (!Players.is_valid(client))
		{
			continue;
		}

		const unsigned int ship = Players[client].ship;
		if (noSender)
		{
			if (pub::SinglePlayer() || receiver == ship || global)
			{
				observer.send_comm(sender, receiver, voice, costume, name, lines, line_count, type, radio_silence);
			}
		}
		else if (receiver == ship)
		{
			observer.send_comm(sender, receiver, voice, costume, name, lines, line_count, type, radio_silence);
			if (!global)
			{
				return;
			}
		}
		else if (global)
		{
			GameObject* object = find(ship);
			if (object != nullptr && (object->get_position() - position).magnitude_squared() <= 100000000.0f)
			{
				observer.send_comm(sender, receiver, voice, costume, name, lines, line_count, type, radio_silence);
			}
		}
	}
}

void StarSystem::go_tradelane(unsigned int ship, unsigned int ring1, unsigned int ring2, bool instant, float position)
{
	// A ship enters a trade lane: the controllers and the AI ships hear of it,
	// the other players who know the ship are told.
	unsigned int client = 0;
	MetaNode<GameObject>* node = nullptr;
	while (ships.traverse(node))
	{
		GameObject* object = node->data;
		if (object->get_id() == ship)
		{
			client = object->csimple()->GetOwnerPlayer();

			TradelaneMessage message = { ship, ring1, ring2, system->get_id() };
			SendControllerMessage(CONTROLLER_MSG_TRADELANE_ENTER, &message);

			CShip* cship = CObjectCast<CShip>(object);
			if (cship != nullptr)
			{
				cship->use_tradelane(true);
			}
		}
		else if (object->csimple()->GetOwnerPlayer() == 0)
		{
			IBehaviorManager* behavior = CObjectCast<CShip>(object)->get_behavior_interface();
			if (behavior != nullptr)
			{
				TradelaneEvent event = { true, false, instant, position, 0, ship, ring1, ring2 };
				IBehaviorManager::Message message;
				message.type = BEHAVIOR_MSG_TRADELANE;
				message.data = &event;
				behavior->receive(message);
			}
		}
	}

	XGoTradelane info = { ship, ring1, ring2, instant };
	for (Observer& observer : observers)
	{
		if (observer.client != client && observer.knows(ship))
		{
			pClient->Send_FLPACKET_COMMON_GOTRADELANE(observer.client, info);
		}
	}
}

void StarSystem::stop_tradelane(unsigned int ship, unsigned int ring1, unsigned int ring2)
{
	unsigned int client = 0;
	MetaNode<GameObject>* node = nullptr;
	while (ships.traverse(node))
	{
		GameObject* object = node->data;
		if (object->get_id() == ship)
		{
			client = object->csimple()->GetOwnerPlayer();

			TradelaneMessage message = { ship, ring1, ring2, system->get_id() };
			SendControllerMessage(CONTROLLER_MSG_TRADELANE_LEAVE, &message);

			CShip* cship = CObjectCast<CShip>(object);
			if (cship != nullptr)
			{
				cship->use_tradelane(false);
			}
		}

		if (object->csimple()->GetOwnerPlayer() == 0 && !object->is_dead())
		{
			IBehaviorManager* behavior = CObjectCast<CShip>(object)->get_behavior_interface();
			if (behavior != nullptr)
			{
				TradelaneEvent event = { false, false, false, 0.0f, 0, ship, ring1, 0 };
				IBehaviorManager::Message message;
				message.type = BEHAVIOR_MSG_TRADELANE;
				message.data = &event;
				behavior->receive(message);
			}
		}
	}

	for (Observer& observer : observers)
	{
		if (observer.client != client && observer.knows(ship))
		{
			pClient->Send_FLPACKET_COMMON_STOPTRADELANE(observer.client, ship, ring1, ring2);
		}
	}
}

void StarSystem::guns_fired(const unsigned int& shooter, const std::vector<unsigned short>& guns, const Vector& target, unsigned int client)
{
	XFireWeaponInfo info;
	info.object = shooter;
	info.target = target;
	info.hpIds = guns;
	for (Observer& observer : observers)
	{
		if (observer.client != client && observer.knows(shooter))
		{
			pClient->Send_FLPACKET_COMMON_FIREWEAPON(observer.client, info);
		}
	}
}

void StarSystem::activate_equip(const unsigned int& ship, const unsigned short& id, bool activate, const int& client)
{
	for (Observer& observer : observers)
	{
		if (observer.client != static_cast<unsigned int>(client) && observer.knows(ship))
		{
			XActivateEquip info;
			info.ship = ship;
			info.id = id;
			info.activate = activate;
			pClient->Send_FLPACKET_COMMON_ACTIVATEEQUIP(observer.client, info);
		}
	}
}

void StarSystem::toggle_cruise(const unsigned int& ship, bool activate, bool disrupted, const int& client)
{
	for (Observer& observer : observers)
	{
		if (observer.client != static_cast<unsigned int>(client) && observer.knows(ship))
		{
			XActivateCruise info;
			info.ship = ship;
			info.activate = activate;
			info.unknown05 = disrupted;
			pClient->Send_FLPACKET_COMMON_ACTIVATECRUISE(observer.client, info);
		}
	}
}

void StarSystem::toggle_thrusters(const unsigned int& ship, bool activate, const int& client)
{
	for (Observer& observer : observers)
	{
		if (observer.client != static_cast<unsigned int>(client) && observer.knows(ship))
		{
			XActivateThrusters info;
			info.ship = ship;
			info.activate = activate;
			pClient->Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(observer.client, info);
		}
	}
}

void StarSystem::set_gun_target(const unsigned int& ship, const unsigned short& gun, IObjRW* target, const unsigned short& sub_target,
	const int& client)
{
	// A solar's target goes to every player, another object's to those who
	// know the object.
	GameObject* object = FindGameObject(ship);
	if (object == nullptr)
	{
		return;
	}

	for (Observer& observer : observers)
	{
		if (observer.client == static_cast<unsigned int>(client))
		{
			continue;
		}

		unsigned int type;
		object->get_type(type);
		if ((type & OBJ_SOLARS) != 0 || observer.knows(object))
		{
			XSetTarget info;
			info.ship = ship;
			info.target = target != nullptr ? target->get_id() : 0;
			info.subObjID = sub_target;
			info.slot = gun;
			pClient->Send_FLPACKET_COMMON_SETTARGET(observer.client, info);
		}
	}
}

void StarSystem::burn_fuse(FLPACKET_BURNFUSE& info)
{
	for (Observer& observer : observers)
	{
		if (observer.knows(info.unknown04))
		{
			pClient->Send_FLPACKET_SERVER_BURNFUSE(observer.client, info);
		}
	}
}

void StarSystem::tractor_objects(const int& client, const XTractorObjects& info)
{
	// Each player hears of the objects it knows.
	for (Observer& observer : observers)
	{
		if (observer.client == static_cast<unsigned int>(client) || !observer.knows(info.ship))
		{
			continue;
		}

		XTractorObjects packet;
		packet.ship = info.ship;
		packet.unknown04 = info.unknown04;
		for (unsigned int object : info.objects)
		{
			if (observer.knows(object))
			{
				packet.objects.push_back(object);
			}
		}
		pClient->Send_FLPACKET_COMMON_TRACTOROBJECTS(observer.client, packet);
	}
}

//-----------------------------------------------------------------------------
// Cargo
//-----------------------------------------------------------------------------

unsigned short StarSystem::add_cargo(GameObject* object, unsigned int arch_id, unsigned int count, float status, bool mission)
{
	// Onto a stack of the good if there is one (not mission goods), else a
	// new item; a player's ship keeps the player's cargo up to date. The
	// players who know the ship hear of it. The sub-object id of the cargo.
	EqObj* eqObject = static_cast<EqObj*>(object);
	const unsigned int client = object->csimple()->GetOwnerPlayer();
	CECargo* cargo = nullptr;

	CEquip* stack = nullptr;
	if (arch_is_combinable(arch_id) && !mission)
	{
		CEqObj* eqobj = eqObject->ceqobj();
		CEquipTraverser traverser(EQUIP_CARGO);
		for (CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr; equip = eqobj->equipManager.Traverse(traverser))
		{
			if (equip->EquipArch()->get_id() == arch_id)
			{
				stack = equip;
				break;
			}
		}

		// A stack that is used up is cleaned up: the cargo is a new item.
		if (stack != nullptr && static_cast<CECargo*>(stack)->GetCount() == 0)
		{
			eqobj->equipManager.CleanUp();
			stack = nullptr;
		}
	}

	if (stack != nullptr)
	{
		cargo = static_cast<CECargo*>(stack);
		cargo->AddToStack(count, status);
		if (Players.is_valid_ship_owner(client, object->get_id()))
		{
			Players[client].add_cargo(arch_id, count, status, false, false);
		}
	}
	else
	{
		unsigned short id;
		if (Players.is_valid_ship_owner(client, object->get_id()))
		{
			id = Players[client].add_cargo(arch_id, count, status, mission, false);
		}
		else
		{
			id = static_cast<Ship*>(object)->allocate_equip_id();
		}

		EquipDesc item;
		item.set_id(id);
		item.set_arch_id(arch_id);
		item.set_count(count);
		item.set_status(status);
		item.set_equipped(false);
		item.set_temporary(mission);
		item.make_internal();
		if (eqObject->ceqobj()->add_item(item))
		{
			cargo = CECargo::cast(eqObject->ceqobj()->equipManager.FindByID(id));
		}
	}

	EquipDesc item;
	if (cargo != nullptr && cargo->GetEquipDesc(item))
	{
		for (Observer& observer : observers)
		{
			if (observer.knows(object))
			{
				pClient->Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(observer.client, object->get_id(), item);
			}
		}
	}
	else
	{
		SERVER_ERROR("%s", "StarSys::add_cargo().  Failed to get client cargo description.");
	}

	return cargo != nullptr ? cargo->GetID() : SUBOBJ_ID_NONE;
}

void StarSystem::remove_cargo(GameObject* object, unsigned short id, unsigned int count)
{
	CEquip* equip = static_cast<EqObj*>(object)->ceqobj()->equipManager.FindByID(id);
	CECargo* cargo = equip != nullptr ? CECargo::cast(equip) : nullptr;
	if (cargo == nullptr || cargo->GetCount() == 0)
	{
		return;
	}

	EquipDesc item;
	cargo->GetEquipDesc(item);
	cargo->RemoveFromStack(count);
	item.set_count(cargo->GetCount());
	item.set_status(cargo->GetRelativeHealth());

	const unsigned int client = object->csimple()->GetOwnerPlayer();
	if (Players.is_valid_ship_owner(client, object->get_id()))
	{
		Players[client].remove_item(id, count, false);
	}

	for (Observer& observer : observers)
	{
		if (observer.knows(object))
		{
			pClient->Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(observer.client, object->get_id(), item);
		}
	}
}

void StarSystem::tractor_in(GameObject* object, EqObj* ship, int count, unsigned short tractor)
{
	// (Some of) a loot object arrived: as much goes into the hold as there is
	// room for; the loot is gone when nothing is left. A decaying good keeps
	// the health it has left.
	CLoot* cloot = CObjectCast<CLoot>(object);
	Archetype::Equipment* contents = cloot->contentsArch;
	const unsigned int archID = contents->get_id();
	const unsigned int units = cloot->units;
	unsigned int taken = count;
	if (taken > units)
	{
		taken = units;
	}

	float status = 1.0f;
	if (!arch_is_combinable(archID))
	{
		status = cloot->contentsHitPts / contents->hitPoints;
	}
	else if (contents->get_class_type() == Archetype::COMMODITY &&
		static_cast<Archetype::Commodity*>(contents)->get_decay_per_second() > 0.0f && taken == units)
	{
		const float hitPts = cloot->contentsHitPts - static_cast<Loot*>(object)->decay;
		status = (std::max)(hitPts, 0.0f) / contents->hitPoints;
	}

	const unsigned short id = add_cargo(ship, archID, taken, status, cloot->temporary);

	TractoredMessage message;
	message.loot = object->get_id();
	message.ship = ship->get_id();
	message.good = Arch2Good(archID);
	message.id = id;
	message.count = taken;
	SendControllerMessage(CONTROLLER_MSG_TRACTORED, &message);

	FLPACKET_ITEMTRACTORED info;
	info.loot = object->get_id();
	info.ship = ship->get_id();
	info.tractor = tractor;
	info.count = static_cast<unsigned short>(taken);
	for (Observer& observer : observers)
	{
		if (observer.knows(info.ship))
		{
			pClient->Send_FLPACKET_SERVER_ITEMTRACTORED(observer.client, info);
		}
	}

	if (taken != units)
	{
		cloot->units = units - taken;
		return;
	}

	// All of it: the tractor lets go (single player: the client's does), the
	// loot is gone.
	if (ship->csimple()->GetOwnerPlayer() == 0 || !SinglePlayer())
	{
		CETractor* beam = CETractor::cast(CObjectCast<CShip>(ship)->equipManager.FindByID(tractor));
		if (beam != nullptr)
		{
			beam->RemoveTarget(object->get_id());
		}
	}
	object->object_destroyed(static_cast<DestroyType>(2), ship->get_id());
	cloot->units = 0;
}

void StarSystem::use_item(GameObject* ship, unsigned short id, unsigned int count)
{
	// A ship used repair kits or shield batteries.
	const unsigned int client = ship->csimple()->GetOwnerPlayer();
	if (Players.is_valid_ship_owner(client, ship->get_id()))
	{
		Players[client].remove_item(id, count, false);
	}

	FLPACKET_USEITEM info;
	info.unknown00 = ship->get_id();
	info.unknown04 = id;
	info.unknown06 = static_cast<unsigned short>(count);
	for (Observer& observer : observers)
	{
		if (observer.knows(info.unknown00))
		{
			pClient->Send_FLPACKET_SERVER_USE_ITEM(observer.client, info);
		}
	}
}

void StarSystem::jettison_cargo(GameObject* ship, unsigned short id, unsigned int count)
{
	const unsigned int client = ship->csimple()->GetOwnerPlayer();
	const unsigned int shipID = ship->get_id();
	if (Players.is_valid_ship_owner(client, shipID))
	{
		Players[client].remove_item(id, count, false);
	}

	XJettisonCargo info;
	info.ship = shipID;
	info.slot = id;
	info.count = count;
	for (Observer& observer : observers)
	{
		if (observer.knows(info.ship))
		{
			pClient->Send_FLPACKET_COMMON_JETTISONCARGO(observer.client, info);
		}
	}
}
