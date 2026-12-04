#pragma once

#ifndef TURNHELPER_H
#define TURNHELPER_H

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * TurnHelper.h
 *
 * The AI's steering helpers; only this one is exported: the rotation from
 * 'orientation' to 'target' as angular throttles (the larger of x and y
 * scaled to 1, z snapped to +-1 past 0.1), in world space; the angle goes
 * to 'angle_out'.
 */

namespace TurnHelper
{
	COMMON_DEC Vector get_angular_throttle(const Matrix& orientation, const Matrix& target, float* angle_out);
}

#endif // TURNHELPER_H
