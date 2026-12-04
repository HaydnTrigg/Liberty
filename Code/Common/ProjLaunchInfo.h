#pragma once

#ifndef PROJLAUNCHINFO_H
#define PROJLAUNCHINFO_H

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * ProjLaunchInfo.h
 *
 * One projectile of a shot as a launcher computes it
 * (CELauncher::ComputeLaunchInfo fills one per barrel): where it starts, its
 * orientation along the velocity, the velocity, and the target a locking gun
 * passes on. The constructor is ComputeLaunchInfo's inline element (it
 * leaves the orientation).
 */

struct CSimple;

struct ProjLaunchInfo
{
	ProjLaunchInfo() : position(0.0f, 0.0f, 0.0f), velocity(0.0f, 0.0f, 0.0f), target(nullptr), targetSubObj(SUBOBJ_ID_NONE)
	{
	}

	Vector position;
	Matrix orientation;
	Vector velocity;
	CSimple* target;
	unsigned short targetSubObj;
};

#endif // PROJLAUNCHINFO_H
