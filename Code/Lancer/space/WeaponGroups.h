#pragma once

#ifndef LANCER_SPACE_WEAPONGROUPS_H
#define LANCER_SPACE_WEAPONGROUPS_H

#include <string>
#include <vector>

#include <Common/BaseWatcher.h>
#include <Common/CEqObj.h>
#include <Common/IObjRW.h>

/*
 * space/WeaponGroups.h
 *
 * The player's weapon groups (space/WeaponGroups.cpp): the groups by number,
 * each with the hardpoints of its weapons. The server keeps them as text,
 * one "wg = <number>, <hardpoint>" line per weapon and an empty line at the
 * end; SET_WEAPON_GROUP carries it both ways (set reads the server's text,
 * send writes the groups back).
 *
 * The status window stores the active weapons as a group and activates a
 * group: the ship's guns, mines and countermeasures that are in it are
 * switched on, the others off. The inventory adds and removes hardpoints.
 */

// One weapon group: the hardpoints of its weapons and its number.
struct WeaponGroup
{
	std::vector<std::string> hardpoints;
	int id;
};

class WeaponGroups
{
public:
	WeaponGroups();
	~WeaponGroups();

	// The ship whose weapons they are.
	void set_ship(IObjRW* object);

	// The group's index (-1: none).
	int find(int id);

	// The ship's active weapons as the group.
	void store(int id);

	// The group's equipment ids (at most 'max'); their count.
	int get_weapons(int id, unsigned short* ids, int max);

	// The group's weapons on, the others off.
	void activate(int id);

	// The groups to the server.
	void send();

	// The server's groups (its text).
	void set(const std::string& lines);

	// The group in use (the status window's).
	int get_current();
	void set_current(int id);

	void clear();

	// A hardpoint into a group (none made if there is no such group) / out of
	// the groups.
	void add_weapon(int id, const char* hardpoint);
	void remove_weapon(const char* hardpoint);

	// The ship's Common.dll object (null: none).
	CEqObj* get_eqobj()
	{
		IObjRW* object = ship.get();
		return object != nullptr ? CEqObj::cast(const_cast<CObject*>(object->cobject())) : nullptr;
	}

	// The groups deleted.
	void delete_groups()
	{
		for (WeaponGroup* group : groups)
		{
			delete group;
		}
		groups.clear();
	}

	Watcher<IObjRW> ship;
	std::vector<WeaponGroup*> groups;
	std::string text;					// the groups as the server gets them (send)
	int current;
};

// The player's weapon groups.
extern WeaponGroups weaponGroups;

#endif // LANCER_SPACE_WEAPONGROUPS_H
