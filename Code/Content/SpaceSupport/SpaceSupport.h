#pragma once

#ifndef SPACESUPPORT_SPACESUPPORT_H
#define SPACESUPPORT_SPACESUPPORT_H

#include <stdlib.h>

#include <vector>

#include <Common/ObjectType.h>

#include "ContentClasses.h"
#include "PlayerClasses.h"
#include "SpaceClasses.h"

/*
 * SpaceSupport.h
 *
 * What the parts of the SpaceSupport object share and no other object uses:
 * the object types it tests, the random helpers, the ships waiting to be
 * created, the spawn places and the formation join of a ship. The SpaceSupport
 * class is in ContentClasses.h, the space functions other objects call are in
 * ContentInternal.h, NpcClasses.h and SpaceClasses.h.
 */

// The objects a ship docks with and launches from: the docking rings, jump
// gates and holes, trade lane rings, stations and the large ships.
const unsigned int DOCK_OBJECT_TYPES = OBJ_DOCKING_RING | OBJ_GATES | OBJ_TRADELANE_RING | OBJ_STATION | OBJ_CAPITAL |
	OBJ_MINING;

// The dock objects whose phantom hails a ship that launched from them, and
// the hail's delay in seconds.
const unsigned int LAUNCH_HAIL_TYPES = OBJ_STATION | OBJ_CAPITAL;
const int LAUNCH_HAIL_DELAY = 30;

// The phantom of any station (GcsPhantomHandler::add).
const unsigned int ANY_PHANTOM = 0;


// A ship that follows a leader leaves him: its dock behind the leader is given
// up and its group cleared.
inline void LeaveLeader(NpcDirectives* ship)
{
	if (ship != nullptr && ship->leader != -1)
	{
		CancelLeaderDock(ship, ship->leader);
		ship->set_leader(-1, 0, 0);
	}
}

// Creates the queued ships that can start now (their base's docking point is
// free, their gate is there); the last created one that has a despawn time.
NpcShip* CreateQueuedShips();

// A place for a new ship on a sphere of 'radius' around 'position' (outside
// the obstacles of 'avoid', inside those of 'within', within 'max_distance' of
// the zones - -1: any distance), and in 'target' a first point in a random
// cylinder around 'toward' at the place's height that the ship can fly to in
// a straight line. Outside the exclusion zones.
bool FindOpenSpawnPlace(const std::vector<SpawnObstacle>* avoid, const std::vector<SpawnObstacle>* within,
	const std::vector<const SystemZone*>* exclusions, const std::vector<const SystemZone*>* zones, float max_distance,
	Vector position, float radius, Vector toward, float cylinder_radius, float cylinder_height, Vector& place,
	Vector& target, SystemInfo* system);

// The same on the segment 'from' - 'to' (a patrol path), in steps of 200 from
// the point nearest to 'position' towards a random end, then towards the
// other: 'target' is the end the ship flies to, 'direction' its sense on the
// path. Outside the exclusion zones, clear of the objects of the system.
bool FindPathSpawnPlace(const std::vector<SpawnObstacle>* avoid, const std::vector<SpawnObstacle>* within,
	const std::vector<const SystemZone*>* exclusions, const std::vector<const SystemZone*>* zones, float max_distance,
	const Vector& position, const Vector& from, const Vector& to, Vector& place, Vector& target, int& direction,
	SystemInfo* system);

// 'ship' joins the group of 'leader' (CONTROLLER_MSG_FORMATION_REQUEST); 0, or
// the FORMATION_RTYPE of the refusal.
int JoinFormation(const unsigned int& ship_id, const unsigned int& leader_id, SystemInfo* system);

#endif // SPACESUPPORT_SPACESUPPORT_H
