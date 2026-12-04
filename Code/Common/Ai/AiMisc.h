#pragma once

#ifndef AIMISC_H
#define AIMISC_H

#include <x86math/3dMath.h>

#include <Common/PathfindManager.h>

/*
 * AiMisc.h
 *
 * The intersection tests of AiMisc.cpp that the AI's path finder and
 * behaviours call (not exported).
 */

// A capsule: the points within its radius of the axis segment (the
// obstacles of the path finder).
typedef PathfindManager::Capsule Capsule;

// A box around an object, in its frame: the low and the high bound of each
// axis (Surroundings::find_obstacle scales the ship's archetype extents by
// 1.5).
struct BoxExtents
{
	float x0;
	float x1;
	float y0;
	float y1;
	float z0;
	float z1;
};

// 1 when the ray origin + t * dir meets the sphere (*t the first hit).
int intersect_sphere(const Vector& origin, const Vector& dir, const Vector& center, const float& radius,
	float* t);

// Where the ray origin + t * dir enters the box 'extents' of an object at
// 'xform': 1 and the point in 'hit' (*inside set when the origin is in the
// box), 0 when the ray misses it.
int intersect_box(const Vector& origin, const Vector& dir, const Transform& xform, const BoxExtents& extents, Vector& hit,
	bool* inside);

// 1 when the boxes, each in its transform, overlap.
int boxes_collide(const Transform& a, const BoxExtents& box_a, const Transform& b, const BoxExtents& box_b);

// 1 when the ray meets the capsule ('hit' the point).
int intersect_capsule(const Vector& origin, const Vector& dir, const Capsule& capsule, Vector& hit);

// 1 when the point is in the capsule.
int in_capsule(const Vector& point, const Capsule& capsule);

#endif // AIMISC_H
