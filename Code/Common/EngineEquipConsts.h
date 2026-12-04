#pragma once

#ifndef ENGINEEQUIPCONSTS_H
#define ENGINEEQUIPCONSTS_H

#include "Common.h"

/*
 * EngineEquipConsts.h
 *
 * The tuning values of engines and the cruise drive.
 */

namespace EngineEquipConsts
{
	COMMON_DEC extern float CRUISE_ACCEL_TIME;
	COMMON_DEC extern float CRUISE_ATTEN_MOD_RANGE;
	COMMON_DEC extern float CRUISE_DISRUPT_TIME;
	COMMON_DEC extern float CRUISE_DRAG;
	COMMON_DEC extern float CRUISE_STEADY_TIME;
	COMMON_DEC extern float CRUISING_SPEED;
	COMMON_DEC extern float DELTA_CRUISE_ATTEN_MOD_STEADY;
	COMMON_DEC extern float DELTA_THROTTLE_ATTEN_MOD_CHANGING;
	COMMON_DEC extern float DELTA_THROTTLE_ATTEN_MOD_STEADY;
	COMMON_DEC extern float MAX_DELTA_FX_THROTTLE;
	COMMON_DEC extern float MAX_ENGINE_FX_THROTTLE;
	COMMON_DEC extern float THROTTLE_ATTEN_MOD_RANGE;
	COMMON_DEC extern float THROTTLE_STEADY_TIME;
}

#endif // ENGINEEQUIPCONSTS_H
