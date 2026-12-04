#pragma once

#ifndef EXHAUSTNOZZLEINFO_H
#define EXHAUSTNOZZLEINFO_H

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * ExhaustNozzleInfo.h
 *
 * One exhaust hardpoint (HpEngine0<n>) of a ship, as its engine
 * (CEEngine::NozzleInfos) finds it: the sub-object it is on, the number, the
 * hardpoint and its frame in object space.
 */

class Transform;

struct COMMON_DEC ExhaustNozzleInfo
{
	ExhaustNozzleInfo()
	{
	}

	bool GetHardpointOffset_NS(Transform& offset) const;

	unsigned short subObjID;				// the sub-object of the hardpoint (SUBOBJ_ID_NONE: none)
	int number;								// the n of HpEngine0<n>
	INSTANCE_INDEX hardpoint;							// FindHardpoint_OS's index
	Matrix orientation;						// the hardpoint's orientation (object space)
	Vector position;						// its position
};

#endif // EXHAUSTNOZZLEINFO_H
