#pragma once

#ifndef LANCER_NN_PLAYER_H
#define LANCER_NN_PLAYER_H

#include <map>
#include <vector>

#include <Common/CacheString.h>
#include <Common/CollisionGroupDesc.h>
#include <Common/Costume.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/FmtStr.h>
#include <x86math/3dMath.h>

/*
 * nn/Player.h
 *
 * The client's copy of the player's state and the requests that change it
 * on the server: the ship archetype, its collision groups and equipment, the
 * cash, the reputation, where the player is (system, base, location,
 * position, orientation), the costumes, the hull status, the visited states,
 * the waypoints of the route, the mission objectives, the rank level and the
 * player's formation. The state is set from the character the server sends
 * (LoginMgr) and from the server's updates (IClientImpl), read by the
 * interface and by space. The Req* functions ask IServer for a change, with
 * clientID as the client; some of them apply the change here at once.
 */

struct GameObject;
struct ScriptSequence;

// ---- The player ---------------------------------------------------------

// The id the server gave this client (the client argument of every IServer
// call).
extern unsigned int clientID;

// The id of the player's ship (0: none).
extern unsigned int playerShip;

// The selected character's name (LoginMgr copies it in).
extern unsigned short playerName[24];

// A group mission offered by the group's leader (MISCOBJUPDATE_7): the
// offer, the leader's client and the script sequence that shows the offer.
extern unsigned int groupMissionOffer;
extern unsigned int groupMissionLeader;
extern ScriptSequence* groupMissionSequence;

// The group mission's offer forgotten (before the intro starts).
void Player_ClearGroupMission();

// Before a server is joined: no ship, no hull, no waypoints, and what
// Player_ResetLists clears.
void Player_Reset();
// The server left: the collision groups, the equipment, the mission
// objectives and the visited states cleared; the story's objectives
// forgotten and its pending rank cleared.
void Player_ResetLists();

void Player_SetBaseCostume(const Costume& costume);
void Player_SetCommCostume(const Costume& costume);
const Costume* Player_GetCommCostume();

unsigned int Player_GetVoice();
void Player_SetVoice(unsigned int voice);

int Player_GetReputation();
void Player_SetReputation(int reputation);

// IClient's SETNUMKILLS, SETMISSIONSUCCESSES, SETMISSIONFAILURES: kept, nothing reads them.
void Player_SetNumKills(unsigned int value);
void Player_SetNumMissionSuccesses(unsigned int value);
void Player_SetNumMissionFailures(unsigned int value);

// ---- The ship -----------------------------------------------------------

void Player_ReqShipArch(unsigned int arch);
unsigned int Player_GetShipArch();
// The server's: the ship's collision groups taken from the archetype, the
// player's ship object loaded again.
void Player_SetShipArch(unsigned int arch);

const CollisionGroupList* Player_GetCollisionGroups();
void Player_ReqCollisionGroups(const CollisionGroupList& groups);
// The server's (and LoginMgr's): the player's ship object reloaded.
void Player_SetCollisionGroups(const CollisionGroupList& groups);
// A collision group's health (DAMAGEOBJECT).
void Player_SetCollisionGroupHealth(unsigned short id, float health);
// Counts the changes of the collision groups.
int Player_GetCollisionGroupsVersion();

void Player_ReqHullStatus(float status);
float Player_GetHullStatus();
void Player_SetHullStatus(float status);

// ---- The equipment ------------------------------------------------------

void Player_ReqEquipment(const EquipDescList& equipment);
const EquipDescList* Player_GetEquipment();
// The server's: the list replaced.
void Player_SetEquipment(const EquipDescList& equipment);
// Counts the changes of the equipment.
int Player_GetEquipmentVersion();

// An item added (IClient's SETADDITEM) - to the player's ship object too.
void Player_AddItem(unsigned int client, const EquipDesc& item);
// The count of an item removed (IClient's SETREMOVEITEM; the client is not
// read) - from the player's ship object too. False: no such item.
bool Player_RemoveItem(unsigned int client, unsigned short id, int count);
// The server asked to remove the count of an item, then removed here.
bool Player_ReqRemoveItem(unsigned short id, int count);
// The server asked for one item of a good mounted on a hardpoint, for one
// item of internal equipment (in the cargo bay, mounted), for cargo.
void Player_ReqMountItem(unsigned int good, const CacheString& hardpoint, float status);
void Player_ReqAddInternalItem(unsigned int good, float status);
void Player_ReqAddCargo(unsigned int good, int count, float status);
// An item changed (OBJECTCARGOUPDATE, DAMAGEOBJECT, the requests below): an
// item moved to another hardpoint is taken out and put in again, on the
// player's ship object too. False: no such item.
bool Player_ModifyItem(unsigned short id, const CacheString& hardpoint, int count, float status, bool equipped);
// The server asked for the change, then changed here.
void Player_ReqModifyItem(unsigned short id, const CacheString& hardpoint, int count, float status, bool equipped);

// The item of the sub-object id (nullptr: none).
EquipDesc* Player_FindEquipment(unsigned short id);
// The hold's item of an archetype that is not temporary (nullptr: none).
EquipDesc* Player_FindCargo(unsigned int arch);

// The ship's hold and what is in it (0 without a ship).
float Player_GetCargoCapacity();
float Player_GetCargoSpaceOccupied();

// ---- The cash -----------------------------------------------------------

void Player_ReqSetCash(int amount);
int Player_GetCash();
// The server's; more money than before plays ui_receive_money unless silent.
void Player_SetCash(int amount, bool silent);
void Player_ReqAddCash(int amount);
void Player_ReqRemoveCash(int amount);

// ---- Where the player is ------------------------------------------------

// Docked at a base.
bool Player_InBase();

unsigned int Player_GetSystem();
// The system, marked visited (VISITED_SEEN added to the universe's visit
// value, unless that has VISITED_SEEN or VISITED_NEVER).
void Player_SetSystem(unsigned int system);
const unsigned int* Player_GetBase();
// The base (docked; 0: none) and its system, both marked visited.
void Player_SetBase(const unsigned int& base);
unsigned int Player_GetLocation();
void Player_SetLocation(unsigned int location);
const Vector* Player_GetPosition();
void Player_SetPosition(const Vector& position);
const Matrix* Player_GetOrientation();
void Player_SetOrientation(const Matrix& orientation);

// The visited state's flag bits (also those of the universe's and the
// system files' visit values).
enum
{
	VISITED_SEEN			= 0x01,		// visited (a system, a base), met (a faction)
	VISITED_INFO			= 0x02,		// the base's infocard is known (the help window)
	VISITED_COMMODITIES		= 0x04,		// the base's commodity dealer was visited (its prices are known)
	VISITED_EQUIPMENT		= 0x08,		// its equipment dealer
	VISITED_SHIPS			= 0x10,		// its ship dealer
	VISITED_FACTION			= 0x40,		// (the knowledge map) the id is a faction's
	VISITED_NEVER			= 0x80		// (the universe's visit value) not marked visited by going there
};

// The visited state (flag bits) of a system, base or object; false: none.
bool Player_GetVisitedState(unsigned int id, unsigned char& state);
// The flags set (nothing when the object has them already); send: the
// server told too.
void Player_SetVisitedState(unsigned int id, unsigned char flags, bool send);

// ---- The route ----------------------------------------------------------

// A waypoint of the player's route: the best path the server answers, the
// ones set on the nav map (the HUD and the contact list show them).
struct PlayerWaypoint
{
	Vector pos;
	unsigned int system;
	unsigned int object;
	int number;								// numbered in the order they were added
};

const int PLAYER_MAX_WAYPOINTS = 99;

int Player_GetWaypointCount();
// nullptr outside the list.
PlayerWaypoint* Player_GetWaypoint(int index);
// The HUD's waypoint target dropped too.
void Player_ClearWaypoints();
void Player_RemoveWaypoint(int index);
// The highest number given (0: none).
int Player_GetLastWaypointNumber();
// False when the list is full; the new one is numbered after the highest.
bool Player_AddWaypoint(const Vector& pos, unsigned int system, unsigned int object);

// The best path asked of the server: from the position in the player's
// system to the position in the system; the object kept as the destination.
void Player_ReqBestPath(const Vector& from, const Vector& to, unsigned int object, unsigned int system);
// The object of the best path's last waypoint.
unsigned int Player_GetBestPathObject();

// ---- The mission objectives ---------------------------------------------

struct MissionObjective
{
	// The object the text names - a base's solar in the player's system or a
	// reputation's object (nullptr: none).
	GameObject* get_object();
	// The location the text names - that object's, or a nav marker's (false:
	// none).
	bool get_location(Vector& position, unsigned int& system);

	FmtStr text;
	unsigned int state;						// OBJECTIVE_*
};

// MissionObjective::state: the objective's state in the low bits, what
// changed in the high bits (the story star clears them when it has shown it).
inline constexpr unsigned int OBJECTIVE_STATE = 0x0F;		// the state's bits
inline constexpr unsigned int OBJECTIVE_DONE = 3;
inline constexpr unsigned int OBJECTIVE_HIDDEN = 9;			// left out of the nav map's rows and map
inline constexpr unsigned int OBJECTIVE_STEP = 10;			// a numbered step
inline constexpr unsigned int OBJECTIVE_QUEUE = 0x10;		// changed: the objective queued
inline constexpr unsigned int OBJECTIVE_LOG = 0x20;			// changed: the objective logged
inline constexpr unsigned int OBJECTIVE_RESET = 0x80;		// changed: the queue reset

struct MissionObjectives
{
	std::vector<MissionObjective> objectives;
	FmtStr title;
	FmtStr text;
	unsigned char unknown40;				// the nav map passes it to AbortMission (unless 7 or 8)
};

// The objectives by mission (the server's; the first one is shown).
extern std::map<unsigned int, MissionObjectives> missionObjectives;

// The objectives of the first mission (nullptr: none).
MissionObjectives* Player_GetObjectives();
int Player_GetObjectiveCount();
// nullptr outside the list.
MissionObjective* Player_GetObjective(int index);
// The first objective not done (-1: none).
int Player_GetCurrentObjective();
// The objective's text as a number (its string id and values; 0: no such
// objective) - the nav map sees by it that an objective changed.
int Player_GetObjectiveHash(int index);
// The first mission has objectives and a text of its own.
bool Player_HasMissionText();

// ---- Rank and formation -------------------------------------------------

// The rank level the server answered (-1 while it is asked; IClient's
// REQUEST_RANK_LEVEL); the dealers compare it with the goods' required levels.
unsigned int Player_GetRankLevel();
void Player_SetRankLevel(unsigned int level);
// The level forgotten and asked of the server.
void Player_ReqRankLevel();

// The ships of the player's formation (multiplayer; IClient's MISCOBJUPDATE_8 -
// the first is the leader's).
void Player_ClearFormation();
void Player_AddFormationShip(unsigned int ship);
int Player_GetFormationCount();
// 0 outside the list.
unsigned int Player_GetFormationShip(int index);

#endif // LANCER_NN_PLAYER_H
