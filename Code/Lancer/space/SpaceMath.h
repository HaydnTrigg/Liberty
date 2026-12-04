#pragma once

#ifndef LANCER_SPACE_SPACEMATH_H
#define LANCER_SPACE_SPACEMATH_H

#include <stdlib.h>

#include <x86math/3dMath.h>

/*
 * space/SpaceMath.h
 *
 * Small helpers of the game's arithmetic: random numbers, the heading of a
 * direction on a plane, colours as vectors.
 */

// A random number from 0 to 1 (below 1).
inline double frand()
{
	return rand() * (1.0f / 32768);
}

// A random number from lo to hi.
inline float RandRange(float lo, float hi)
{
	return lo + (hi - lo) * frand();
}

// A random number from 0 to max.
float RandomFloat(float max);

// The heading of (x, y) in radians: 0 along -y, turning towards x.
float HeadingAngle(float x, float y);

// A colour's components times another's.
inline Vector modulate(const Vector& a, const Vector& b)
{
	return Vector(a.x * b.x, a.y * b.y, a.z * b.z);
}

// A colour's components at most 1.
inline void saturate(Vector& color)
{
	color.x = color.x < 1.0f ? color.x : 1.0f;
	color.y = color.y < 1.0f ? color.y : 1.0f;
	color.z = color.z < 1.0f ? color.z : 1.0f;
}

#endif // LANCER_SPACE_SPACEMATH_H
