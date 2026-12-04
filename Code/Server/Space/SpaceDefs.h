#pragma once

#ifndef SPACEDEFS_H
#define SPACEDEFS_H

#include <stdlib.h>

#include "ServerInternal.h"

/*
 * SpaceDefs.h
 *
 * The values more than one part of the space code names: the CEquip types,
 * the messages of the objects' AI (IBehaviorManager), the kinds of loot
 * packets, of requests and of invulnerability. And two helpers.
 */

class StarSystem;
struct GameObject;

// The CEquip types (CEquip::GetType: one bit per class, Common/CEquip.h).
const unsigned int EQUIP_LIGHT = 0x00000001;
const unsigned int EQUIP_ATTACHED_FX = 0x00000002;
const unsigned int EQUIP_MINE_DROPPER = 0x00000020;
const unsigned int EQUIP_COUNTERMEASURE_DROPPER = 0x00000040;
const unsigned int EQUIP_GUN = 0x00000080;
const unsigned int EQUIP_SHIELD = 0x00000100;
const unsigned int EQUIP_THRUSTER = 0x00000400;
const unsigned int EQUIP_CARGO_POD = 0x00000800;
const unsigned int EQUIP_CLOAK = 0x00001000;
const unsigned int EQUIP_CARGO = 0x00010000;
const unsigned int EQUIP_ENGINE = 0x00020000;
const unsigned int EQUIP_POWER = 0x00040000;
const unsigned int EQUIP_SCANNER = 0x00080000;
const unsigned int EQUIP_TRACTOR = 0x00100000;
const unsigned int EQUIP_REPAIR_DROID = 0x00200000;
const unsigned int EQUIP_ARMOR = 0x01000000;

// The attached equipment (mine and countermeasure droppers, guns and
// launchers, the shield and its generators, thrusters, cargo pods, cloaks);
// the same without the shield (what explosions and hull damage reach); and
// what a destroyed collision group takes with it (the attached equipment,
// lights and effects).
const unsigned int EQUIP_ATTACHED = 0x00001FE0;
const unsigned int EQUIP_ATTACHED_NO_SHIELD = 0x00001EE0;
const unsigned int EQUIP_GROUP_CONTENTS = 0x00001FE3;

// The messages of an object's AI (IBehaviorManager::Message::type).
const int BEHAVIOR_MSG_DAMAGE = 0;			// DamageNotice
const int BEHAVIOR_MSG_MUNITION_HIT = 1;
const int BEHAVIOR_MSG_MANEUVER = 2;		// XSetManeuver
const int BEHAVIOR_MSG_OBJECT_GONE = 3;		// destroyed, or into a jump gate or hole
const int BEHAVIOR_MSG_TRADELANE = 4;
const int BEHAVIOR_MSG_DOCK = 5;			// where the leader docks
const int BEHAVIOR_MSG_MISSILE = 6;			// a missile is on its way to the object
const int BEHAVIOR_MSG_DYING = 7;			// the leader is dying

// The kinds of loot (FLPACKET_CREATELOOT::unknown04, StarSystem::create_loot).
const unsigned int LOOT_JETTISONED = 1;		// jettisoned, or shot off by a tractor
const unsigned int LOOT_DROPPED = 2;		// what an object or equipment leaves
const unsigned int LOOT_SPAWNED = 3;		// mined (IServer::MineAsteroid)
const unsigned int LOOT_CONTENT = 4;		// made by the content (pub::SpaceObj::Drop)

// The kinds of request_event / request_cancel / request_response.
enum RequestType : unsigned int
{
	REQUEST_DOCK = 0,
	REQUEST_FORMATION = 1,
	REQUEST_LANE = 2,
};

// The ids of a ship's invulnerability (Invulnerability::id; a player's
// client asks for the last two, IServer::SPRequestInvincibility).
const unsigned int INVULNERABLE_LAUNCH = 1;		// until the launch is complete
const unsigned int INVULNERABLE_DOCKING = 2;	// on its way into a dock, a gate or a hole
const unsigned int INVULNERABLE_OTHER = 5;

// A random number from 0 to 1 (1 excluded).
inline float RandomFraction()
{
	return rand() * (1.0f / 32768.0f);
}

// The star system of an object (null: none).
inline StarSystem* FindObjectSystem(unsigned int id)
{
	GameObject* object = nullptr;
	StarSystem* system = nullptr;
	FindObject(id, object, system);

	return system;
}

#endif // SPACEDEFS_H
