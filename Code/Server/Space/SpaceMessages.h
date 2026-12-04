#pragma once

#ifndef SPACEMESSAGES_H
#define SPACEMESSAGES_H

#include <x86math/3dMath.h>

#include <Common/EquipDescVector.h>

/*
 * SpaceMessages.h
 *
 * What the controllers (the content DLLs, through SendControllerMessage)
 * and the AI of the objects (IBehaviorManager messages) are told by more
 * than one part of the space code. The message numbers are the
 * CONTROLLER_MSG_ values of ServerInternal.h; the names of the members are
 * the server's.
 */

// CONTROLLER_MSG_DAMAGE: an object took damage. An indestructible solar's
// hit is reported with no damage and full health.
struct DamageMessage
{
	DamageMessage() : object(0), system(0), inflictor(0), equipType(0), groupType(0), cause(0), damage(0.0f),
		relativeDamage(0.0f), relativeHealth(0.0f)
	{
	}

	unsigned int object;
	unsigned int system;
	unsigned int inflictor;
	unsigned int equipType;					// the CEquip type of the equipment hit (0: none)
	unsigned int groupType;					// the type of the collision group hit (0: none)
	unsigned int cause;						// DamageCause
	float damage;							// the hit points lost
	float relativeDamage;
	float relativeHealth;					// what is left
};

// The same for the AI of the object (IBehaviorManager message 0), in another
// order.
struct DamageNotice
{
	unsigned int system;
	unsigned int inflictor;
	unsigned int object;
	unsigned int equipType;
	unsigned int groupType;
	unsigned int cause;
	float damage;
	float relativeDamage;
	float relativeHealth;
};

// CONTROLLER_MSG_EQUIPMENT_LOOT: destroyed equipment or cargo of an object
// that can become loot. The controllers may change the item (its count, its
// status); the server drops what they leave.
struct EquipLootMessage
{
	unsigned int system;
	unsigned int inflictor;
	unsigned int object;
	unsigned int cause;
	EquipDesc item;
};

// CONTROLLER_MSG_OBJECT_DESTROYED.
struct ObjectDestroyedMessage
{
	ObjectDestroyedMessage() : object(0), killer(0), system(0), ownerPlayer(0), type(0), position(0.0f, 0.0f, 0.0f)
	{
	}

	unsigned int object;
	unsigned int killer;
	unsigned int system;
	unsigned int ownerPlayer;
	unsigned int type;						// DestroyType
	Vector position;
	EquipDescVector loot;					// what it leaves (a FUSE death)
};

// CONTROLLER_MSG_SHIP_JUMPED: a ship is through a jump gate or hole.
struct ShipJumpedMessage
{
	unsigned int ship;
	unsigned int gate;
	unsigned int system;
};

// CONTROLLER_MSG_SYSTEM_EXIT: a player leaves a star system (by the gate or
// by docking at a base of another system; 0: it just leaves).
struct SystemExitMessage
{
	unsigned int system;
	unsigned int toSystem;
	unsigned int client;
};

// CONTROLLER_MSG_SYSTEM_ENTER: a player comes into a star system (through a
// gate: its position there).
struct SystemEnterMessage
{
	SystemEnterMessage() : system(0), fromSystem(0), client(0), gate(0), position(0.0f, 0.0f, 0.0f)
	{
	}

	unsigned int system;
	unsigned int fromSystem;
	unsigned int client;
	unsigned int gate;						// the gate or hole it came out of (0: none)
	Vector position;
};

#endif // SPACEMESSAGES_H
