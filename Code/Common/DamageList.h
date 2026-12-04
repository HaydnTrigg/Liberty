#pragma once

#ifndef DAMAGELIST_H
#define DAMAGELIST_H

#include <list>

#include "Common.h"
#include "DamageEntry.h"

/*
 * DamageList.h
 *
 * The damage one event did to an object: an entry per part that was hit,
 * whether the object was destroyed, the cause and who caused it.
 *
 * The accessors are inline (Server.dll imports none of them).
 * get_inflictor_owner_player is exported out of line as shipped; it is the
 * one inline definition here, exported with the class.
 */

// What did the damage. Values from 16 on are not weapon damage.
enum DamageCause : int
{
	DC_UNKNOWN = 0,
	DC_COLLISION = 1,
	DC_GUN = 2,
	DC_EXPLOSION = 4,
	DC_MISSILE = 5,
	DC_CRUISE_DISRUPTOR = 6,
	DC_MINE = 7,
	DC_SUICIDE = 8,
	DC_NON_COMBAT = 16,
	DC_REPAIR = 17,
	DC_REPAIR_KIT = 18,					// a ship uses nanobots (the server's)
	DC_SHIELD_BATTERY = 19,				// a ship uses shield batteries (the server's)
	DC_DECAY = 20,
	DC_FUSE = 21,
	DC_TRACTOR = 22,
	DC_DRAIN_SHIELDS = 23,
	DC_ADMIN = 24,
	DC_STATE = 25,						// brings a client's view of an object up to date (the server's)
	DC_RECOVERY = 26,					// a dead hull or launcher comes back (the server's)
};

struct COMMON_DEC DamageList
{
	DamageList() : destroyed(false), cause(DC_UNKNOWN), inflictorID(0), inflictorOwnerPlayer(0)
	{
	}

	~DamageList()
	{
	}

	static const char* DmgCauseToString(DamageCause cause);
	void add_damage_entry(unsigned short sub_obj, float hit_pts, DamageEntry::SubObjFate fate);
	float get_hit_pts_left(unsigned short sub_obj) const;

	DamageCause get_cause() const
	{
		return cause;
	}

	unsigned int get_inflictor_id() const
	{
		return inflictorID;
	}

	unsigned int get_inflictor_owner_player() const
	{
		return inflictorOwnerPlayer;
	}

	bool is_destroyed() const
	{
		return destroyed;
	}

	bool is_inflictor_a_player() const
	{
		return inflictorOwnerPlayer != 0;
	}

	void set_cause(DamageCause new_cause)
	{
		cause = new_cause;
	}

	void set_destroyed(bool new_destroyed)
	{
		destroyed = new_destroyed;
	}

	void set_inflictor_id(unsigned int id)
	{
		inflictorID = id;
	}

	void set_inflictor_owner_player(unsigned int player)
	{
		inflictorOwnerPlayer = player;
	}

	std::list<DamageEntry> damageEntries;
	bool destroyed;
	DamageCause cause;
	unsigned int inflictorID;
	unsigned int inflictorOwnerPlayer;	// the client id of the player behind it, 0 if none
};

#endif // DAMAGELIST_H
