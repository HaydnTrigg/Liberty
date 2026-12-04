#pragma once

#ifndef COLLISIONGROUPDESC_H
#define COLLISIONGROUPDESC_H

#include <list>

#include "Common.h"

/*
 * CollisionGroupDesc.h
 *
 * The state of one collision group (a breakable part) of a ship: its id and
 * what is left of its hit points. Ships pass the state of all their groups
 * as a list of these (CollisionGroupList); they compare by id.
 */

struct COMMON_DEC CollisionGroupDesc
{
	bool operator==(const CollisionGroupDesc& other) const
	{
		return id == other.id;
	}

	bool operator!=(const CollisionGroupDesc& other) const
	{
		return id != other.id;
	}

	bool operator<(const CollisionGroupDesc& other) const
	{
		return id < other.id;
	}

	bool operator>(const CollisionGroupDesc& other) const
	{
		return id > other.id;
	}

	unsigned short id;
	float health;
};

typedef std::list<CollisionGroupDesc> CollisionGroupList;

#endif // COLLISIONGROUPDESC_H
