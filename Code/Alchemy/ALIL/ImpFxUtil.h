#pragma once

#ifndef IMPFXUTIL_H
#define IMPFXUTIL_H

#include <DACOM.h>
#include <x86math/3dMath.h>
#include <Common/FastInvSqrt.h>

#include "IAlchemy.h"

/*
 * ImpFxUtil.h
 *
 * The small helpers of the particle code: the name hashes, the library's own
 * random numbers and the math the emitters and appearances share.
 * (ImpFxMath.cpp, ImpFxUtil.cpp)
 *
 * The library's vector lengths and normalisations go through the inverse
 * square root estimate (fast_inv_sqrt, fast_length), as the shipped library
 * computes them: Liberty's Vector::fast_magnitude / fast_normalize are exact.
 */

// The CRC-32 of a name with its letters folded to lower case: the keys of the
// node properties (FxPropertyRow::key). 0 for null.
U32 FxNameCrc(const char* name);

// The CRC-32 of a text as it is: the names of the nodes and the node library's
// hashes. 0 for null.
U32 FxCrc(const char* text);

// 0 .. 1 from the library's 16-bit shift generator. The sequence starts the
// same in every process.
float FxRandom();

// With h = sqrt(b * b + c * c): sqrt(a * a - h * h) while h stays below
// a / sqrt(2), (a / sqrt(2))^2 / h beyond (the cone emitter's spread).
float FxCone(float a, float b, float c);

// out[0] = cos(angle), out[1] = sin(angle); returns out.
float* FxSinCos(float angle, float* out);

// The render and texture stage states the appearances draw with.
void FxSetDefaultRenderState();

// TODO: refactor - use an exact normalise once fast_inv_sqrt
// (<Common/FastInvSqrt.h>) is replaced by a regular inverse square root.
// v scaled to about length 1 (the estimate; the zero vector gives NaNs as it
// does in the shipped library).
inline void FxFastNormalize(Vector& v)
{
	v *= fast_inv_sqrt(v.magnitude_squared());
}

// A random direction: a point of the cube [-1, 1]^3 (drawn y, x, z),
// normalised.
inline void FxRandomDirection(Vector& direction)
{
	float y = (FxRandom() - 0.5f) * 2.0f;
	float x = (FxRandom() - 0.5f) * 2.0f;
	float z = (FxRandom() - 0.5f) * 2.0f;
	direction.set(x, y, z);
	FxFastNormalize(direction);
}

// Grows the sphere until it holds the other one too.
inline void FxGrowSphere(FxSphere& sphere, const FxSphere& other)
{
	Vector offset = other.center - sphere.center;
	const float distance = fast_length(offset);

	if (distance + sphere.radius < other.radius)
	{
		sphere = other;
	}
	else if (!(other.radius + distance < sphere.radius))
	{
		const float radius = (other.radius + sphere.radius + distance) * 0.5f;
		if (!(distance <= 0.000001f))
		{
			offset /= distance;
			sphere.center += offset * (radius - sphere.radius);
		}
		sphere.radius = radius;
	}
}

#endif // IMPFXUTIL_H
