#pragma once

#ifndef FASTINVSQRT_H
#define FASTINVSQRT_H

#include <string.h>

#include <x86math/3dMath.h>

/*
 * FastInvSqrt.h
 *
 * The quick vector helpers Common.dll's physics and AI use everywhere
 * (header only; Lancer's interface uses fast_length too).
 */

// TODO: refactor - replace this estimate with a regular inverse square root
// (1.0f / sqrtf(x)) and move the vector helpers onto exact math. It only stays
// so the game's numbers match the shipped DLLs; the users (Common's physics
// and AI, Alchemy, Lancer, Deformable2's own copy) change with it.
// 1 / sqrt(x) to about 0.2 %: an estimate from the bits of the float and one
// Newton step. (Deformable2 has the same helper.)
inline float fast_inv_sqrt(float x)
{
	int i;
	float y;

	memcpy(&i, &x, sizeof(i));
	i = 0x5F3759DF - (i >> 1);
	memcpy(&y, &i, sizeof(y));

	return (1.5f - y * y * x * 0.5f) * y;
}

// The length of 'v' through fast_inv_sqrt (0 for the zero vector).
inline float fast_length(const Vector& v)
{
	const float squared = v.magnitude_squared();
	return squared * fast_inv_sqrt(squared);
}

// 'v' scaled to length 1, or the zero vector when it is shorter than an
// epsilon (TurnHelper.cpp).
Vector normalized(const Vector& v);

#endif // FASTINVSQRT_H
