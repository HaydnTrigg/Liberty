#pragma once

#ifndef DAMAGEENTRY_H
#define DAMAGEENTRY_H

#include "Common.h"

/*
 * DamageEntry.h
 *
 * Damage to one part (sub-object) of an object: what is left of its hit
 * points and what becomes of it. Entries compare by sub-object id.
 *
 * Exported as a whole (the implicit operator= is). The constructor with the
 * values is not exported: DamageList::add_damage_entry builds a temporary
 * with it.
 */

struct COMMON_DEC DamageEntry
{
	enum SubObjFate : int
	{
		SOF_ALIVE = 0,
		SOF_DESTROYED,
		SOF_DEBRIS,
		SOF_DISAPPEAR,
		SOF_LOOT,
		SOF_LOOT_SILENT,	// lost as loot without telling the controllers (Server's; name not original)
	};

	DamageEntry() : subObj(SUBOBJ_ID_NONE), health(-1.0f), fate(SOF_ALIVE)
	{
	}

	DamageEntry(unsigned short sub_obj, float hit_pts, SubObjFate sub_obj_fate) : subObj(sub_obj), health(hit_pts), fate(sub_obj_fate)
	{
	}

	static const char* FateToString(SubObjFate fate);

	bool operator!=(const DamageEntry& other) const;
	bool operator<(const DamageEntry& other) const;
	bool operator==(const DamageEntry& other) const;
	bool operator>(const DamageEntry& other) const;

	unsigned short subObj;
	float health;
	SubObjFate fate;
};

#endif // DAMAGEENTRY_H
