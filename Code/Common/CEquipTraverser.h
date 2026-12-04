#pragma once

#ifndef CEQUIPTRAVERSER_H
#define CEQUIPTRAVERSER_H

#include <list>

#include "Common.h"

/*
 * CEquipTraverser.h
 *
 * Where a walk over the equipment of a CEquipManager is
 * (CEquipManager::Traverse / ReverseTraverse): the equipment classes to
 * visit (the CEquip type bits; -1: all), whether destroyed equipment is
 * visited, the state (0 before the first list, 1 in it, 2 between the lists,
 * 3 in the second) and the position.
 */

class CEquip;

class COMMON_DEC CEquipTraverser
{
public:
	CEquipTraverser(int types);
	CEquipTraverser(int types, bool include_destroyed);
	CEquipTraverser();

	void Restart()
	{
		state = 0;
	}

	int typeMask;
	bool includeDestroyed;
	int state;
	std::list<CEquip*>::iterator current;
};

#endif // CEQUIPTRAVERSER_H
