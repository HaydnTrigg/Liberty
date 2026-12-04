#pragma once

#ifndef LANCER_CMN_RAYPICK_H
#define LANCER_CMN_RAYPICK_H

#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

/*
 * cmn/RayPick.h
 *
 * Picking an engine instance along a ray (the part of a space object under
 * the mouse): pick() walks the instance and its children and compares the
 * ray with each part's bounding sphere in world space; the part the ray
 * passes most centrally (the largest cosine to the sphere's centre above 0.5)
 * within max_distance of the sphere wins.
 */

struct RayPick
{
	RayPick(bool flag);

	void set_ray(const Vector& from, const Vector& to);
	// True if the instance or one of its children is the new nearest part.
	bool pick(INSTANCE_INDEX instance, float max_distance);

	// The points of the ray and of the sphere (its centre in the transform's
	// frame) nearest to each other (the ray's point is the sphere's if the ray
	// enters the sphere); the cosine between the ray and the direction to the
	// centre (1 if the centre lies behind the origin).
	static float closest(const Vector& origin, const Vector& direction, const Vector& center, float radius,
		Vector& ray_point, Vector& sphere_point, const Transform& transform);

	Vector origin;
	Vector direction;					// unit length
	float length;						// -1 after set_ray
	U32 unknown1C[12];
	bool unknown4C;						// the constructor's argument (not read here)
	INSTANCE_INDEX instance;			// -1 (not written by pick)
	int hits;							// the parts that became the nearest one
	float nearest;						// -cosine of the nearest part
	Vector ray_point;					// the ray's point nearest to the part's sphere
	Vector sphere_point;				// the sphere's point nearest to the ray
};

#endif // LANCER_CMN_RAYPICK_H
