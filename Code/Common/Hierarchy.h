#pragma once

#ifndef HIERARCHY_H
#define HIERARCHY_H

#include "Common.h"

/*
 * Hierarchy.h
 *
 * The engine's instance hierarchy.
 */

namespace Hierarchy
{
	// How many levels 'instance' lies below 'ancestor' (0: the same
	// instance); -1 when it does not descend from it.
	COMMON_DEC int GetDepth(INSTANCE_INDEX ancestor, INSTANCE_INDEX instance);
}

#endif // HIERARCHY_H
