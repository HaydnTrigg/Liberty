#pragma once

#ifndef SPACECLASSES_H
#define SPACECLASSES_H

#include <list>
#include <map>
#include <vector>

#include <Common/AIOps.h>
#include <Common/IObjInspect.h>
#include <Server/Space/SpaceMessages.h>
#include <x86math/3dMath.h>

#include "ContentInternal.h"

/*
 * SpaceClasses.h
 *
 * The classes of space that several Content.dll objects share and that
 * ContentInternal.h does not declare: the places new NPC ships start at and
 * the arrival of an encounter, the trade lane rings, the ships waiting to be
 * created and the delayed AI events of the NPC ships, the dock reservations
 * and the docking state, and the behaviour types and route helpers of the
 * meta behaviours. (The plain functions of space - the locked gates, the
 * docking calls, the population switches - are in ContentInternal.h.)
 *
 * A route block (MetaBehaviorRoute, NpcClasses.h) is also where an arrival
 * puts its result: its type is the arrival method (1 launch from a gate or
 * hole, 2 - 6 dock arrival, 7 from the zone, 8 cruise), ring / ring2 the
 * entry and exit, home the dock target, patrol.start / patrol.target the
 * place and where the ships fly to.
 *
 * Server.dll's CONTROLLER_MSG_DAMAGE (a hit) is DamageMessage of
 * <Server/Space/SpaceMessages.h>.
 */

// ---- Spawning -----------------------------------------------------------

// A sphere a new ship keeps away from (the players' ships: 2500).
struct SpawnObstacle
{
	SpawnObstacle()
	{
	}

	SpawnObstacle(const Vector& position, float radius) : position(position), radius(radius)
	{
	}

	Vector position;
	float radius;
};

// Where a group of NPC ships is placed (SpacePop's population of a zone, an
// encounter's spawn).
struct SpawnLocation
{
	SpawnLocation(bool flag, unsigned int zone_kind, unsigned int controller, ObjDistance* object, Transform transform,
		Vector velocity, const std::vector<SpawnObstacle>& obstacles);

	bool flag;									// true: an open spot 100 - 1875 away (200 for a patrol), false: 2500
	unsigned int zone_kind;						// 0 a zone, 1 a field, 2 a zone ahead (the place moved behind); not 0: the lane ends reversed
	unsigned int controller;					// the controller of the new ships (SpacePop)
	ObjDistance* object;						// the player's ship it is for (no obstacle)
	Transform transform;						// the place (translation: the position)
	Vector velocity;							// the player ship's velocity: the open spots lie ahead of the position (0: none)
	std::vector<SpawnObstacle> obstacles;
};

// The trade lane ring nearest to a position / the nearest end of a lane.
TradeLaneRing FindNearestLaneRing(SystemInfo* system, const Vector& position);
TradeLaneRing FindNearestLaneEnd(SystemInfo* system, const Vector& position);

// The ring of a list nearest to a position; with 'destination' the nearest of
// those whose plane lies between the position and the destination, if there
// is one.
TradeLaneRing FindNearestRing(const Vector& position, const std::vector<TradeLaneRing>& rings, const Vector* destination);

// The rings of the lane of a ring; the record of a ring.
void GetLaneOfRing(SystemInfo* system, unsigned int ring, TradeLaneRings& lane);
void GetLaneRing(SystemInfo* system, const unsigned int& ring, TradeLaneRing& result);

// The rings of a trade lane in the zone (or near the spawn) a group can enter
// at: the entry and exit rings, the position and orientation 255 off the entry
// ring (both rings 0 if there is none).
void FindLaneSpawn(SystemInfo* system, const SystemZone* zone, const SpawnLocation* spawn, unsigned int& entry,
	unsigned int& exit, Vector& position, Matrix& orientation, const float& distance);

// The home and destination of a new NPC ship's route behaviour.
void SetNpcRoute(SystemInfo* system, MetaBehaviorRoute* route, NpcShipInfo* info);

// The start of a group (a patrol path segment of the zone, or an open spot
// near the spawn within 'max_distance') and its first go-to: arrival method 7.
bool PlaceGroupSpawn(const SpawnLocation* spawn, SystemInfo* system, const SystemZone* zone, const double& max_distance,
	MetaBehaviorRoute* route, std::list<NpcShipInfo>& ships);

// The arrival of an encounter's ships: the methods 'methods' allows (indexed
// by the method) are tried in a random order until one finds a place (false:
// none did); the place goes into 'arrival' and the first ship's position,
// orientation and directives.
bool ArriveEncounter(const SpawnLocation& spawn, SystemInfo* system, const SystemZone* zone, const double& radius,
	const std::vector<bool>& methods, MetaBehaviorRoute& arrival, const unsigned int& affiliation,
	std::list<NpcShipInfo>& ships);

// Whether a position is inside ('inside') or outside the obstacles - all of
// them ('all') or one of them; true without obstacles.
bool CheckObstacles(const Vector& position, const std::vector<SpawnObstacle>* obstacles, const bool& all,
	const bool& inside);

// ---- The space population -----------------------------------------------

// An NPC ship of an encounter made for a player's ship.
void AddEncounterShip(PlayerShip* ship, NpcShipInfo* info);

// ---- NPC ships ----------------------------------------------------------

// Queues an NPC ship for creation at an object ('queue': a base it launches
// from, a gate it jumps in through); 'ship' gets the ship.
int QueueNpcShip(const NpcShipInfo& info, unsigned int queue, NpcShip** ship);

// The NPC ships waiting to be created at an object, by the object.
class NpcShipQueue
{
public:
	static std::map<unsigned int, std::list<NpcShipInfo>> ships;
};

// A delayed AI event of an NPC ship. kind 0: a delay (the ship's quiet flag
// is cleared when it is over), 1: lead_object_event, 2: follow_event,
// 3: tether_object_event.
struct NpcShipEvent
{
	NpcShip* npc;
	int report_line;							// the voice line whose end (CommCompleteMessage arg3) makes the ship report its target
	unsigned int timer;							// 0: none
	unsigned int object;
	pub::AI::ContentCallback::LeadProgressType lead;
	pub::AI::ContentCallback::FollowStatusType follow;
	pub::AI::ContentCallback::TetherStatusType tether;
	float distance;
	Vector position;
	int kind;
};

// The delayed AI events of the NPC ships, and the last lead / follow / tether
// status a line was said for.
class NpcShipEvents : public std::list<NpcShipEvent>
{
public:
	// SpaceSupport's timer messages.
	void receive(int message, const void* data);

	void set_report_line(NpcShip* npc, int value);
	void cancel(NpcShip* npc);
	void delay(NpcShip* npc, float delay);
	void delay_lead(NpcShip* npc, unsigned int object, pub::AI::ContentCallback::LeadProgressType lead, float distance,
		const Vector& position);
	void delay_tether(NpcShip* npc, unsigned int object, pub::AI::ContentCallback::TetherStatusType tether,
		const Vector& position);

	pub::AI::ContentCallback::LeadProgressType last_lead;
	pub::AI::ContentCallback::FollowStatusType last_follow;
	pub::AI::ContentCallback::TetherStatusType last_tether;

	static NpcShipEvents instance;
};

// ---- Docking ------------------------------------------------------------

// A reservation of a docking point, or a ship waiting for one
// (SpaceSupport::dock_requests / dock_queue).
struct DockReservation
{
	DockReservation();

	// A reservation made for a ship.
	DockReservation(const unsigned int& system, const unsigned int& ship, const unsigned int& target, const int& index,
		const bool& unknown20)
	{
		time = GetGameTime();
		this->system = system;
		this->ship = ship;
		this->index = index;
		this->target = target;
		at_point = false;
		this->unknown20 = unknown20;
	}

	// A wing member's.
	DockReservation(NpcDirectives* npc, const unsigned int& target, const int& index)
	{
		time = GetGameTime();
		unknown20 = false;
		system = npc->get_system()->get_id();
		ship = npc->id;
		this->index = index;
		this->target = target;
		at_point = false;
	}

	unsigned int system;
	unsigned int ship;
	unsigned int target;						// the object the ship docks with
	int index;									// the docking point, -1: any
	bool at_point;								// the ship is at the docking point (moored, launched, or through an airlock gate): no time-out, released once it leaves the dock range
	double time;								// when it was made (dropped after 90 s)
	bool unknown20;								// DockRequestMessage::unknown0C (1 from pub::SpaceObj::DockRequest); set: no 90 s time-out
};

// A docking bay's animation (pub::SpaceObj::Activate of a docking point).
struct DockActivation
{
	unsigned int object;
	int index;									// the docking point
	bool active;
};

// A jump gate locked for players: the clients it is locked for (ALL_OBJECTS:
// everybody).
struct LockedGate
{
	LockedGate(const unsigned int& gate, const VectorSet<unsigned int>& clients) : gate(gate), clients(clients)
	{
	}

	bool is_locked(const unsigned int& client) const
	{
		return clients.contains(ALL_OBJECTS) || clients.contains(client);
	}

	unsigned int gate;
	VectorSet<unsigned int> clients;
};

// DockDenial.cpp's state.
class DockState
{
public:
	// The gates locked for the NPCs and for players.
	static VectorSet<unsigned int> npc_locked_gates;
	static std::vector<LockedGate> locked_gates;

	// The docking bays' animations as they are and as they are to be.
	static std::vector<DockActivation> activations;
	static std::vector<DockActivation> pending_activations;
};


// Whether (and how) a ship of the classes may dock with 'target' at the
// docking point 'index': 0 / 2 no, 3 wait, 4 a docking point, 5 not now.
int CheckDock(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& ship, const Vector* position,
	const unsigned int& target, int& index);

// Whether a ship of the classes may dock with the object.
bool CanDockWith(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& affiliation, const unsigned int& ship,
	const unsigned int& object);

// ---- Behaviours ---------------------------------------------------------

// The kinds of behaviour (MetaBehaviorInfo::type; the "behavior" names).
enum MetaBehaviorType
{
	MB_NONE = 0,								// ""
	MB_NOTHING = 1,								// "nothing" and every unknown name
	MB_TRADE = 2,								// "trade"
	MB_PATROL_PATH = 3,							// "patrol_path"
	MB_WANDER = 4,								// "wander"
	MB_GOTO_GUIDE = 5,							// "goto_guide" ([MB_GOTOGUIDE])
	MB_DOCK_GUIDE = 6,							// "dock_guide" ([MB_DOCKGUIDE])
	MB_PATROL_GUIDE = 7,						// "patrol_guide" (CreateMetaBehavior makes none)
};

// The type of a "behavior" value.
int GetMetaBehaviorType(const char* name);

// The directives that take a ship of the system from 'from' to 'to' (trade
// lanes, go-tos); the number of waypoints.
int PlanRoute(SystemInfo* system, const Vector& from, const Vector& to, DirectiveList& directives, int max,
	const float& radius);

// The guide behaviours register their ship while they own it.
void AddGuidedShip(NpcShip* ship);
void RemoveGuidedShip(NpcShip* ship);

// Whether the way from 'from' to 'to' is free of the objects of the system.
bool IsWayClear(const Vector& from, const Vector& to, SystemInfo* system);

// Whether an object of the system is within 'radius' of 'position'
// ('nearest': its position).
bool FindNearObject(unsigned int system, Vector position, float radius, Vector& nearest);

// 16 points around 'center' in its y plane, each at a random distance from
// 'min_radius' to 'max_radius'.
void GetWanderPoints(const Vector& center, const float& min_radius, float max_radius, Vector* points);

// How close a wandering ship may come to an object (150).
extern float g_wander_clearance;

#endif // SPACECLASSES_H
