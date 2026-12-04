#pragma once

#ifndef OBJECTTYPE_H
#define OBJECTTYPE_H

/*
 * ObjectType.h
 *
 * The object types of the game: one bit per type, as the "type" value of an
 * archetype names it (Archetype::Root::type, CSimple::type,
 * pub::SpaceObj::GetType), and the groups of them the game tests together.
 * Masks of these bits select the objects of the object database, the spatial
 * partitions and the scanners.
 */

enum ObjectType : unsigned int
{
	OBJ_NONE = 0x00000000,
	OBJ_MOON = 0x00000001,
	OBJ_PLANET = 0x00000002,
	OBJ_SUN = 0x00000004,
	OBJ_BLACKHOLE = 0x00000008,
	OBJ_SATELLITE = 0x00000010,
	OBJ_DOCKING_RING = 0x00000020,
	OBJ_JUMP_GATE = 0x00000040,
	OBJ_TRADELANE_RING = 0x00000080,
	OBJ_STATION = 0x00000100,
	OBJ_WAYPOINT = 0x00000200,
	OBJ_AIRLOCK_GATE = 0x00000400,
	OBJ_JUMP_HOLE = 0x00000800,
	OBJ_WEAPONS_PLATFORM = 0x00001000,
	OBJ_DESTROYABLE_DEPOT = 0x00002000,
	OBJ_NON_TARGETABLE = 0x00004000,
	OBJ_MISSION_SATELLITE = 0x00008000,
	OBJ_FIGHTER = 0x00010000,
	OBJ_FREIGHTER = 0x00020000,
	OBJ_GUNBOAT = 0x00040000,
	OBJ_CRUISER = 0x00080000,
	OBJ_TRANSPORT = 0x00100000,
	OBJ_CAPITAL = 0x00200000,
	OBJ_MINING = 0x00400000,
	OBJ_GUIDED = 0x01000000,				// a missile
	OBJ_BULLET = 0x02000000,
	OBJ_MINE = 0x04000000,
	OBJ_COUNTERMEASURE = 0x08000000,
	OBJ_LOOT = 0x10000000,
	OBJ_ASTEROID = 0x20000000,
	OBJ_DYNAMIC_ASTEROID = 0x40000000,		// an asteroid of a field (no "type" name)
	OBJ_DEBRIS = 0x80000000,				// the client's debris (no "type" name)

	// The groups.
	OBJ_GATES = OBJ_JUMP_GATE | OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE,
	OBJ_SOLARS = 0x0000FDFF,				// every solar but the waypoints
	OBJ_SHIPS = 0x007F0000,
	OBJ_ASTEROIDS = 0x60000000,				// the asteroids of the fields and their mines
	OBJ_ALL = 0xFFFFFFFF,
};

#endif // OBJECTTYPE_H
