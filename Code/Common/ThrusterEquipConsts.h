#pragma once

#ifndef THRUSTEREQUIPCONSTS_H
#define THRUSTEREQUIPCONSTS_H

#include "Common.h"

/*
 * ThrusterEquipConsts.h
 *
 * The tuning values of thrusters and their sounds.
 */

struct ID_String;

namespace ThrusterEquipConsts
{
	COMMON_DEC extern ID_String EXTERIOR_SOUND_NAME;
	COMMON_DEC extern float INSIDE_CONE_ANGLE;
	COMMON_DEC extern ID_String INTERIOR_SOUND_NAME;
	COMMON_DEC extern float MAX_VOLUME_FORCE;
	COMMON_DEC extern float MIN_VOLUME_FORCE;
	COMMON_DEC extern float OUTSIDE_CONE_ANGLE;
	COMMON_DEC extern float OUTSIDE_CONE_ATTENUATION;
}

#endif // THRUSTEREQUIPCONSTS_H
