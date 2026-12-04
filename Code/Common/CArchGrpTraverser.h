#pragma once

#ifndef CARCHGRPTRAVERSER_H
#define CARCHGRPTRAVERSER_H

#include <map>

#include "Common.h"

/*
 * CArchGrpTraverser.h
 *
 * Where a walk over the collision groups of a CArchGroupManager is
 * (CArchGroupManager::Traverse): a new or restarted walk begins at the first
 * group, and the walk restarts itself past the last one.
 */

class CArchGroup;

class COMMON_DEC CArchGrpTraverser
{
public:
	CArchGrpTraverser() : restart(true)
	{
	}

	void Restart()
	{
		restart = true;
	}

	bool restart;
	std::map<unsigned short, CArchGroup*>::const_iterator current;
};

#endif // CARCHGRPTRAVERSER_H
