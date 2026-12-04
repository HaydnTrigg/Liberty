#include <list>

#include <x86math/3dMath.h>

#include <Common/BaseWatcher.h>
#include <Common/CEqObj.h>
#include <Common/CSolar.h>
#include <Common/PhySys.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "SysDB.h"
#include "Space/GameObject.h"
#include "Space/PhantomListener.h"
#include "Space/ServerFuseDB.h"
#include "Space/Ship.h"
#include "Space/SpaceDefs.h"
#include "Space/SpaceMessages.h"

/*
 * ServerSpace.cpp
 *
 * The space side of the server's frame: the star systems started, updated
 * and shut down, the listeners of pub::Phantom, the ships through a jump
 * gate, the objects that are in no star system, the lookup of objects by id
 * (with a one-entry cache) and where a player's ship launches.
 */

bool allowPvP = true;

std::list<Phantom::Listener*> phantoms;
bool phantomsUpdating;

namespace
{
	// What the controllers answer to CONTROLLER_MSG_FREE_TERMINAL
	// (pub::ReportFreeTerminal).
	int freeTerminal;

	// The object FindObject found last and its star system.
	Watcher<GameObject> lastFound;
	StarSystem* foundSystem;

	// The ships through a jump gate or hole since the last frame.
	std::list<Ship*> jumpedShips;

	// An object that is in no star system and the physics it comes back with.
	struct HomelessObject
	{
		PhySys::CreateParms parms;
		GameObject* object;
	};

	std::list<HomelessObject> homelessObjects;

	// Tells the controllers what the phantoms saw since the last frame.
	void UpdatePhantoms()
	{
		phantomsUpdating = true;

		for (Phantom::Listener* listener : phantoms)
		{
			for (unsigned int id : listener->entered)
			{
				PhantomMessage message = { id, reinterpret_cast<uintptr_t>(listener), listener->system };
				SendControllerMessage(CONTROLLER_MSG_PHANTOM_ENTER, &message);
			}
			listener->entered.clear();

			for (unsigned int id : listener->left)
			{
				PhantomMessage message = { id, reinterpret_cast<uintptr_t>(listener), listener->system };
				SendControllerMessage(CONTROLLER_MSG_PHANTOM_LEAVE, &message);
			}
			listener->left.clear();
		}

		phantomsUpdating = false;
	}

	// Forgets the cache's object if it is this one.
	void ForgetFound(GameObject* object)
	{
		if (lastFound.get() == object)
		{
			lastFound = nullptr;
		}
	}
}

int pub::ReportFreeTerminal(unsigned int, int terminal)
{
	freeTerminal = terminal;
	return 0;
}

void Phantom::Listener::enter(const CObject* object)
{
	const CSimple* simple = CObjectCast<CSimple>(object);
	if (simple != nullptr && (simple->get_type() & types) != 0)
	{
		entered.push_back(simple->get_id());
	}
}

void Phantom::Listener::leave(const CObject* object)
{
	const CSimple* simple = CObjectCast<CSimple>(object);
	if (simple != nullptr && (simple->get_type() & types) != 0)
	{
		left.push_back(simple->get_id());
	}
}

void StartupSpace(unsigned int max_players, bool allow_pvp)
{
	allowPvP = allow_pvp;
	SysDB::Startup(max_players);
	ServerFuseDB::Load();
}

void ShutdownSpace()
{
	ServerFuseDB::Shutdown();
	SysDB::Shutdown();
	foundSystem = nullptr;
}

void RemoveClientFromSpace(unsigned int client)
{
	StarSystem* system = FindStarSystem(Players[client].system);
	// (The original took the system of the map without looking whether it
	// was found.)
	if (system != nullptr)
	{
		system->remove_client(client);
	}
}

void AddJumpedShip(Ship* ship)
{
	jumpedShips.push_back(ship);
}

void RemoveJumpedShip(Ship* ship)
{
	jumpedShips.remove(ship);
}

void UpdateSpace(float delta)
{
	SysDB::Update(delta);
	UpdatePhantoms();

	for (Ship* ship : jumpedShips)
	{
		ShipJumpedMessage message;
		message.system = ship->get_system()->get_id();
		message.ship = ship->get_id();
		message.gate = ship->jumpGate;
		SendControllerMessage(CONTROLLER_MSG_SHIP_JUMPED, &message);
	}
	jumpedShips.clear();
}

StarSystem* FindStarSystem(unsigned int id)
{
	if ((id & ID_MASK) == 0)
	{
		return nullptr;
	}

	auto it = SysDB::SysMap.find(id);
	return it != SysDB::SysMap.end() ? &it->second : nullptr;
}

bool TakeHomelessObject(GameObject* object, PhySys::CreateParms& parms)
{
	for (auto it = homelessObjects.begin(); it != homelessObjects.end(); ++it)
	{
		if (it->object == object)
		{
			parms = it->parms;
			homelessObjects.erase(it);
			ForgetFound(object);
			return true;
		}
	}
	return false;
}

bool DestroyHomelessObject(GameObject* object)
{
	for (auto it = homelessObjects.begin(); it != homelessObjects.end(); ++it)
	{
		if (it->object == object)
		{
			homelessObjects.erase(it);
			ForgetFound(object);

			ObjectDestroyedMessage message;
			message.object = object->get_id();
			SendControllerMessage(CONTROLLER_MSG_OBJECT_DESTROYED, &message);

			delete object;
			return true;
		}
	}
	return false;
}

void AddHomelessObject(GameObject* object, const PhySys::CreateParms& parms)
{
	HomelessObject homeless;
	homeless.object = object;
	homeless.parms = parms;
	homelessObjects.push_back(homeless);
}

void ForgetObject(const unsigned int& id)
{
	GameObject* object = lastFound.get();
	if (object != nullptr && CObjectCast<CSimple>(object)->get_id() == id)
	{
		lastFound = nullptr;
		foundSystem = nullptr;
	}
}

bool FindLiveObject(unsigned int id, GameObject*& object, StarSystem*& system)
{
	if (FindObject(id, object, system) && !object->is_dead())
	{
		return true;
	}
	object = nullptr;
	return false;
}

IObjRW* GetObjRW(unsigned int id)
{
	GameObject* object = FindGameObject(id);
	if (object != nullptr && object->is_dead())
	{
		object = nullptr;
	}
	return object;
}

bool FindObject(const unsigned int& id, GameObject*& object, StarSystem*& system)
{
	object = nullptr;
	system = nullptr;

	if (id & SysDB::solarHashConst)
	{
		auto it = SysDB::globalSolarMap.find(id);
		if (it != SysDB::globalSolarMap.end())
		{
			object = it->second;
			system = object->starSystem;
			return true;
		}
	}
	else
	{
		auto it = SysDB::globalNonSolarMap.find(id);
		if (it != SysDB::globalNonSolarMap.end())
		{
			object = it->second;
			system = object->starSystem;
			return true;
		}
	}

	for (const HomelessObject& homeless : homelessObjects)
	{
		if (homeless.object->get_id() == id)
		{
			object = homeless.object;
			system = nullptr;
			return true;
		}
	}

	return false;
}

void GetLaunchPosition(unsigned int client, unsigned int& dock_object, int& dock_index, Vector& position, Quaternion& orientation)
{
	dock_object = 0;
	dock_index = -1;

	// (The original did not look whether the system and the objects below
	// were found; the player launches where the character file says then.)
	PlayerData& player = Players[client];
	StarSystem* system = FindStarSystem(player.system);
	bool docked = false;

	if ((player.unknown410 & ID_MASK) != 0)
	{
		// From a base: its first docking object, at the terminal a controller
		// names (a docking ring: its outer terminal).
		std::list<IObjRW*> docks;
		if (system != nullptr)
		{
			system->find_docking(docks, player.unknown410);
		}

		if (!docks.empty())
		{
			GameObject* dock = static_cast<GameObject*>(docks.front());
			dock_object = dock->get_id();
			if ((dock->get_object_type() & OBJ_DOCKING_RING) != 0)
			{
				dock_index = 1;
			}
			else
			{
				freeTerminal = -1;
				FreeTerminalMessage message = { client, dock_object };
				SendControllerMessage(CONTROLLER_MSG_FREE_TERMINAL, &message);
				dock_index = freeTerminal == -1 ? 0 : freeTerminal;
			}

			Matrix matrix;
			CObjectCast<CEqObj>(dock)->launch_pos(position, matrix, dock_index);
			orientation = Quaternion(matrix);
			docked = true;
		}
		else
		{
			SERVER_WARNING("No docking rings for base %X", player.unknown410);

			// Out of the way of the base's object, towards the system's centre.
			CSimple* base = system != nullptr ? CObjectCast<CSimple>(system->find(player.unknown410)) : nullptr;
			if (base != nullptr)
			{
				Vector direction = -base->get_position();
				direction.normalize();

				Vector center;
				position = base->get_position() + direction * base->get_physical_radius_r(center) * 2.2f;
				orientation = Quaternion(LookMatrix(direction));
				docked = true;
			}
		}

		player.unknown410 = 0;
	}
	else if (!player.unknown414.IsEmpty() && system != nullptr)
	{
		// From the solar the character starts at.
		CSolar* solar = CObjectCast<CSolar>(system->find_solar(player.unknown414.id));
		if (solar != nullptr)
		{
			dock_object = solar->get_id();
			dock_index = (solar->get_type() & OBJ_DOCKING_RING) != 0 ? 1 : 0;

			Matrix matrix;
			solar->launch_pos(position, matrix, dock_index);
			orientation = Quaternion(matrix);
			docked = true;
		}
	}

	if (!docked)
	{
		position = player.get_position();
		orientation = Quaternion(player.get_orientation());
	}
}
