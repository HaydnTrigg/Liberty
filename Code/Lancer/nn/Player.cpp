#include <map>
#include <vector>

#include <Common/Archetype.h>
#include <Common/BaseWatcher.h>
#include <Common/Common.h>
#include <Common/CSolar.h>
#include <Common/Costume.h>
#include <Common/EquipDescList.h>
#include <Common/Universe.h>
#include <DACOM/DACOM.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>

#include "gf/ShipObject.h"
#include "Interface/InterfaceSound.h"
#include "network/ServerConnect.h"
#include "nn/NN_StoryStar.h"
#include "nn/Player.h"
#include "space/GameObject.h"
#include "space/HUD_Waypoint.h"
#include "space/ObjDB.h"

/*
 * nn/Player.cpp
 *
 * The client's copy of the player's state: plain values the server's
 * updates set and the interface reads, and the requests that ask the server
 * for a change (some apply it here at once). The equipment changes are
 * passed on to the player's ship object of the base's ship dealer
 * (ShipObject_GetPlayer).
 */

unsigned int clientID = 0;
unsigned int playerShip = 0;
unsigned short playerName[24];
unsigned int groupMissionOffer = 0;
unsigned int groupMissionLeader = 0;
ScriptSequence* groupMissionSequence = nullptr;
std::map<unsigned int, MissionObjectives> missionObjectives;

namespace
{
	// The visited states by system, base or object.
	std::map<unsigned int, unsigned char> visited;

	Vector position;
	Matrix orientation;
	PlayerWaypoint waypoints[PLAYER_MAX_WAYPOINTS];
	int waypointCount = 0;
	unsigned int waypointObject = 0;		// the object of the best path's last waypoint

	CollisionGroupList collisionGroups;
	EquipDescList equipment;
	int equipmentVersion = 0;
	int collisionGroupsVersion = 0;

	Costume baseCostume;
	Costume commCostume;

	unsigned int systemID = 0;
	unsigned int baseID = 0;
	unsigned int locationID = 0;
	unsigned int voiceID = 0;
	int cash = 0;
	int reputation = -1;
	unsigned int shipArch = 0;
	float hullStatus = 0.0f;

	// IClient's SETNUMKILLS, SETMISSIONSUCCESSES, SETMISSIONFAILURES (nothing reads them).
	unsigned int numKills = 0;
	unsigned int numMissionSuccesses = 0;
	unsigned int numMissionFailures = 0;

	// The rank level the server answered (-1 while it is asked).
	unsigned int rankLevel = 0;

	// The ships of the player's formation.
	std::vector<unsigned int> formation;

	// The base a mission objective names, its system, and its solar in the
	// player's system (looked for once per base while the base is in the
	// player's system).
	unsigned int objectiveBase = 0;
	unsigned int objectiveSystem = 0;
	bool objectiveSearched = false;
	Watcher<IObjRW> objectiveSolar;

	// The objective base's solar looked for among the solars.
	void FindObjectiveSolar()
	{
		objectiveSearched = true;
		for (GameObject* object = ObjDB_First(OBJDB_SOLAR); object != nullptr; object = object->next)
		{
			if (CSolar::cast(object)->base == objectiveBase)
			{
				objectiveSolar = object;
				return;
			}
		}
	}

	// The base's solar in the player's system (nullptr: elsewhere or none).
	IObjRW* GetBaseSolar(unsigned int base)
	{
		if (objectiveBase != base)
		{
			objectiveBase = base;
			objectiveSystem = 0;
			objectiveSolar = nullptr;
			objectiveSearched = false;
			Universe::IBase* info = Universe::get_base(base);
			if (info != nullptr)
			{
				objectiveSystem = info->get_system();
				if (objectiveSystem == systemID)
					FindObjectiveSolar();
			}
		}
		if (objectiveSystem == systemID && !objectiveSearched)
			FindObjectiveSolar();
		return objectiveSolar.get();
	}

	// A system marked visited by going there (unless its universe value says
	// it is visited or never marked).
	void VisitSystem(unsigned int system)
	{
		const Universe::ISystem* info = Universe::get_system(system);
		if (info != nullptr)
		{
			unsigned char flags = info->get_visit();
			if (!(flags & (VISITED_SEEN | VISITED_NEVER)))
				Player_SetVisitedState(system, flags | VISITED_SEEN, true);
		}
	}
}

// ---- The player ---------------------------------------------------------

void Player_ClearGroupMission()
{
	groupMissionOffer = 0;
	groupMissionLeader = 0;
	groupMissionSequence = nullptr;
}

void Player_Reset()
{
	shipArch = 0;
	hullStatus = 0.0f;
	Player_ClearWaypoints();
	Player_ResetLists();
}

void Player_ResetLists()
{
	collisionGroups.clear();
	equipment.equip.clear();
	missionObjectives.clear();
	visited.clear();
	StoryStar_ClearObjectives();
	StoryStar_SetNewRank(0);
}

void Player_SetBaseCostume(const Costume& costume)
{
	baseCostume = costume;
}

void Player_SetCommCostume(const Costume& costume)
{
	commCostume = costume;
}

const Costume* Player_GetCommCostume()
{
	return &commCostume;
}

unsigned int Player_GetVoice()
{
	return voiceID;
}

void Player_SetVoice(unsigned int voice)
{
	voiceID = voice;
}

int Player_GetReputation()
{
	return reputation;
}

void Player_SetReputation(int value)
{
	reputation = value;
}

void Player_SetNumKills(unsigned int value)
{
	numKills = value;
}

void Player_SetNumMissionSuccesses(unsigned int value)
{
	numMissionSuccesses = value;
}

void Player_SetNumMissionFailures(unsigned int value)
{
	numMissionFailures = value;
}

// ---- The ship -----------------------------------------------------------

void Player_ReqShipArch(unsigned int arch)
{
	g_pServer->ReqShipArch(arch, clientID);
}

unsigned int Player_GetShipArch()
{
	return shipArch;
}

void Player_SetShipArch(unsigned int arch)
{
	if (shipArch == arch)
		return;

	shipArch = arch;
	collisionGroups.clear();
	if (!IsNullID(arch))
	{
		Archetype::Ship* ship = Archetype::GetShip(arch);
		if (ship != nullptr)
			ship->get_undamaged_collision_group_list(collisionGroups);
		else
			GENERAL_ERROR(TEMPSTR("Error retrieving ship type %u", arch));
	}

	ShipObject* object = ShipObject_GetPlayer();
	if (object != nullptr)
	{
		object->set_equipment(&equipment);
		object->set_ship(shipArch);
		object->load();
	}
}

const CollisionGroupList* Player_GetCollisionGroups()
{
	return &collisionGroups;
}

void Player_ReqCollisionGroups(const CollisionGroupList& groups)
{
	g_pServer->ReqCollisionGroups(groups, clientID);
}

void Player_SetCollisionGroups(const CollisionGroupList& groups)
{
	collisionGroups = groups;
	collisionGroupsVersion++;
	ShipObject* ship = ShipObject_GetPlayer();
	if (ship != nullptr)
		ship->reload();
}

void Player_SetCollisionGroupHealth(unsigned short id, float health)
{
	for (CollisionGroupDesc& group : collisionGroups)
	{
		if (group.id == id)
		{
			group.health = health;
			break;
		}
	}
	collisionGroupsVersion++;
}

int Player_GetCollisionGroupsVersion()
{
	return collisionGroupsVersion;
}

void Player_ReqHullStatus(float status)
{
	g_pServer->ReqHullStatus(status, clientID);
}

float Player_GetHullStatus()
{
	return hullStatus;
}

void Player_SetHullStatus(float status)
{
	hullStatus = status;
}

// ---- The equipment ------------------------------------------------------

void Player_ReqEquipment(const EquipDescList& list)
{
	g_pServer->ReqEquipment(list, clientID);
}

const EquipDescList* Player_GetEquipment()
{
	return &equipment;
}

void Player_SetEquipment(const EquipDescList& list)
{
	equipment.equip.clear();
	equipment = list;
	equipmentVersion++;
}

int Player_GetEquipmentVersion()
{
	return equipmentVersion;
}

void Player_AddItem(unsigned int client, const EquipDesc& item)
{
	equipmentVersion++;
	int added = equipment.add_equipment_item(item, arch_is_combinable(item.get_arch_id()));
	ShipObject* ship = ShipObject_GetPlayer();
	if (ship != nullptr)
		ship->add_item(added, item.get_arch_id(), item.get_id(), item.get_hardpoint(), item.get_count(),
			item.get_status());
}

bool Player_RemoveItem(unsigned int client, unsigned short id, int count)
{
	EquipDesc* item = equipment.find_equipment_item(id);
	if (item == nullptr)
		return false;

	EquipDesc removed = *item;
	equipmentVersion++;
	int result = equipment.remove_equipment_item(id, count);
	ShipObject* ship = ShipObject_GetPlayer();
	if (ship != nullptr)
		ship->remove_item(result, removed.archID, removed.id, removed.hardpoint, count);
	return true;
}

bool Player_ReqRemoveItem(unsigned short id, int count)
{
	g_pServer->ReqRemoveItem(id, count, clientID);
	return Player_RemoveItem(0, id, count);
}

void Player_ReqMountItem(unsigned int good, const CacheString& hardpoint, float status)
{
	g_pServer->ReqAddItem(good, hardpoint.value, 1, status, true, clientID);
}

void Player_ReqAddInternalItem(unsigned int good, float status)
{
	g_pServer->ReqAddItem(good, EquipDesc::CARGO_BAY_HP_NAME.value, 1, status, true, clientID);
}

void Player_ReqAddCargo(unsigned int good, int count, float status)
{
	g_pServer->ReqAddItem(good, EquipDesc::CARGO_BAY_HP_NAME.value, count, status, false, clientID);
}

bool Player_ModifyItem(unsigned short id, const CacheString& hardpoint, int count, float status, bool equipped)
{
	EquipDesc* item = equipment.find_equipment_item(id);
	if (item == nullptr)
		return false;

	equipmentVersion++;
	if (item->hardpoint.value != hardpoint.value)
	{
		EquipDesc moved = *item;
		int removed = equipment.remove_equipment_item(item->id, -1);
		moved.set_hardpoint(hardpoint);
		moved.set_count(count);
		moved.set_status(status);
		moved.set_equipped(equipped);
		int added = equipment.add_equipment_item(moved, arch_is_combinable(moved.archID));
		ShipObject* ship = ShipObject_GetPlayer();
		if (ship != nullptr)
		{
			ship->remove_item(removed, moved.archID, moved.id, moved.hardpoint, moved.count);
			ship->add_item(added, moved.archID, moved.id, hardpoint, count, status);
		}
	}
	else
	{
		item->set_count(count);
		item->set_status(status);
		item->set_equipped(equipped);
	}
	return true;
}

void Player_ReqModifyItem(unsigned short id, const CacheString& hardpoint, int count, float status, bool equipped)
{
	g_pServer->ReqModifyItem(id, hardpoint.value, count, status, equipped, clientID);
	Player_ModifyItem(id, hardpoint, count, status, equipped);
}

EquipDesc* Player_FindEquipment(unsigned short id)
{
	return equipment.find_equipment_item(id);
}

EquipDesc* Player_FindCargo(unsigned int arch)
{
	for (EquipDesc* item = equipment.traverse_equipment_type(arch, nullptr); item != nullptr;
		item = equipment.traverse_equipment_type(arch, item))
	{
		if (!item->temporary)
			return item;
	}
	return nullptr;
}

float Player_GetCargoCapacity()
{
	const Archetype::Ship* ship = shipArch != 0 ? Archetype::GetShip(shipArch) : nullptr;
	return ship != nullptr ? ship->holdSize : 0.0f;
}

float Player_GetCargoSpaceOccupied()
{
	return equipment.get_cargo_space_occupied();
}

// ---- The cash -----------------------------------------------------------

void Player_ReqSetCash(int amount)
{
	g_pServer->ReqSetCash(amount, clientID);
}

int Player_GetCash()
{
	return cash;
}

void Player_SetCash(int amount, bool silent)
{
	if (!silent && amount > cash)
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_RECEIVE_MONEY);
	cash = amount;
}

void Player_ReqAddCash(int amount)
{
	g_pServer->ReqChangeCash(amount, clientID);
}

void Player_ReqRemoveCash(int amount)
{
	g_pServer->ReqChangeCash(-amount, clientID);
}

// ---- Where the player is ------------------------------------------------

bool Player_InBase()
{
	return !IsNullID(baseID);
}

unsigned int Player_GetSystem()
{
	return systemID;
}

void Player_SetSystem(unsigned int system)
{
	systemID = system;
	VisitSystem(system);
}

const unsigned int* Player_GetBase()
{
	return &baseID;
}

void Player_SetBase(const unsigned int& base)
{
	baseID = base;
	const Universe::IBase* info = !IsNullID(base) ? Universe::get_base(base) : nullptr;
	if (info != nullptr)
	{
		systemID = info->get_system();
		VisitSystem(systemID);
	}
}

unsigned int Player_GetLocation()
{
	return locationID;
}

void Player_SetLocation(unsigned int location)
{
	locationID = location;
}

const Vector* Player_GetPosition()
{
	return &position;
}

void Player_SetPosition(const Vector& value)
{
	position = value;
}

const Matrix* Player_GetOrientation()
{
	return &orientation;
}

void Player_SetOrientation(const Matrix& value)
{
	orientation = value;
}

bool Player_GetVisitedState(unsigned int id, unsigned char& state)
{
	auto it = visited.find(id);
	if (it == visited.end())
		return false;
	state = it->second;
	return true;
}

// The flags are or-ed into the state (as the server's PlayerData::set_visit
// does).
void Player_SetVisitedState(unsigned int id, unsigned char flags, bool send)
{
	unsigned char state;
	if (Player_GetVisitedState(id, state) && (state & flags) == flags)
		return;

	visited[id] |= flags;
	if (send)
	{
		g_pServer->SetVisitedState(clientID, { VisitEntry{ id, flags } });
	}
}

// ---- The route ----------------------------------------------------------

int Player_GetWaypointCount()
{
	return waypointCount;
}

PlayerWaypoint* Player_GetWaypoint(int index)
{
	if (index < 0 || index >= waypointCount)
	{
		return nullptr;
	}

	auto waypoint = &waypoints[index];
	if (Player_GetSystem() != waypoint->system)
	{
		return nullptr;
	}

	return &waypoints[index];
}

void Player_ClearWaypoints()
{
	if (waypointCount > 0)
	{
		waypointCount = 0;
		HUDWaypoint_OnWaypointsCleared();
	}
}

void Player_RemoveWaypoint(int index)
{
	if (index < 0 || index >= waypointCount)
	{
		return;
	}

	waypointCount--;
	for (int i = index; i < waypointCount; i++)
	{
		waypoints[i] = waypoints[i + 1];
	}
}

int Player_GetLastWaypointNumber()
{
	int number = 0;
	for (int i = 0; i < waypointCount; i++)
	{
		if (waypoints[i].number > number)
			number = waypoints[i].number;
	}
	return number;
}

bool Player_AddWaypoint(const Vector& pos, unsigned int system, unsigned int object)
{
	if (waypointCount >= PLAYER_MAX_WAYPOINTS)
		return false;

	int number = Player_GetLastWaypointNumber();
	if (number >= PLAYER_MAX_WAYPOINTS)
		return false;

	PlayerWaypoint& waypoint = waypoints[waypointCount++];
	waypoint.pos = pos;
	waypoint.object = object;
	waypoint.number = number + 1;
	waypoint.system = system;
	return true;
}

void Player_ReqBestPath(const Vector& from, const Vector& to, unsigned int object, unsigned int system)
{
	// The two ends of the path as the waypoints.
	waypointObject = object;
	BestPath request;
	request.id = static_cast<unsigned int>(reputation);
	request.waypoints = { BestPathWaypoint{ from, 0, systemID }, BestPathWaypoint{ to, 0, system } };
	g_pServer->RequestBestPath(clientID, request);
}

unsigned int Player_GetBestPathObject()
{
	return waypointObject;
}

// ---- The mission objectives ---------------------------------------------

// The first base ('B') or reputation ('R') among the text's values.
GameObject* MissionObjective::get_object()
{
	for (const FmtStr::Val* val = text.vals; val != nullptr; val = val->next)
	{
		const unsigned int value = static_cast<unsigned int>(reinterpret_cast<uintptr_t>(val->value));
		switch (val->type)
		{
		case 'B':
			return static_cast<GameObject*>(GetBaseSolar(value));
		case 'R':
			return ObjDB_FindByReputation(value, OBJDB_ANY);
		}
	}
	return nullptr;
}

// The object's position in the player's system, else the first nav marker's
// ('N').
bool MissionObjective::get_location(Vector& position, unsigned int& system)
{
	GameObject* object = get_object();
	if (object != nullptr)
	{
		system = Player_GetSystem();
		position = object->get_position();
		return true;
	}

	for (const FmtStr::Val* val = text.vals; val != nullptr; val = val->next)
	{
		if (val->type == 'N')
		{
			const FmtStr::NavMarker* marker = static_cast<const FmtStr::NavMarker*>(val->value);
			system = marker->system;		// the marker's system
			position = marker->pos;
			return true;
		}
	}
	return false;
}

MissionObjectives* Player_GetObjectives()
{
	if (missionObjectives.empty())
		return nullptr;
	return &missionObjectives.begin()->second;
}

int Player_GetObjectiveCount()
{
	MissionObjectives* objectives = Player_GetObjectives();
	return objectives != nullptr ? static_cast<int>(objectives->objectives.size()) : 0;
}

MissionObjective* Player_GetObjective(int index)
{
	MissionObjectives* objectives = Player_GetObjectives();
	if (objectives != nullptr && index >= 0 && index < static_cast<int>(objectives->objectives.size()))
		return &objectives->objectives[index];
	return nullptr;
}

int Player_GetCurrentObjective()
{
	int count = Player_GetObjectiveCount();
	for (int i = 0; i < count; i++)
	{
		if (Player_GetObjective(i)->state != OBJECTIVE_DONE)
			return i;
	}
	return -1;
}

// The string id, then for each value the hash rotated left by one and the
// value added (not for reputations and nav markers, whose values are
// pointers or objects that come and go).
int Player_GetObjectiveHash(int index)
{
	MissionObjective* objective = Player_GetObjective(index);
	if (objective == nullptr)
		return 0;

	unsigned int hash = objective->text.strid;
	for (const FmtStr::Val* val = objective->text.vals; val != nullptr; val = val->next)
	{
		hash = (hash << 1) | (hash >> 31);
		if (val->type != 'R' && val->type != 'N')
			hash += static_cast<unsigned int>(reinterpret_cast<uintptr_t>(val->value));
	}
	return static_cast<int>(hash);
}

// String ids 0 and 1 are no text.
bool Player_HasMissionText()
{
	if (Player_GetObjectiveCount() == 0)
		return false;
	MissionObjectives* objectives = Player_GetObjectives();
	return objectives != nullptr && objectives->text.strid != 0 && objectives->text.strid != 1;
}

// ---- Rank and formation -------------------------------------------------

unsigned int Player_GetRankLevel()
{
	return rankLevel;
}

void Player_SetRankLevel(unsigned int level)
{
	rankLevel = level;
}

void Player_ReqRankLevel()
{
	rankLevel = static_cast<unsigned int>(-1);
	g_pServer->RequestRankLevel(clientID);
}

void Player_ClearFormation()
{
	formation.clear();
}

void Player_AddFormationShip(unsigned int ship)
{
	formation.push_back(ship);
}

int Player_GetFormationCount()
{
	return static_cast<int>(formation.size());
}

unsigned int Player_GetFormationShip(int index)
{
	if (index >= 0 && index < static_cast<int>(formation.size()))
		return formation[index];
	return 0;
}
