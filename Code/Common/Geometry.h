#pragma once

#ifndef GEOMETRY_H
#define GEOMETRY_H

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * Geometry.h
 *
 * The shapes Common.dll tests zones and spatial partitions against: a
 * sphere, a plane and a view frustum (SphereCull, FrustumCull in Common.h,
 * the zone queries of Universe::ISystem, ISpatialPartition).
 */

namespace Geometry
{
	struct Sphere
	{
		Sphere()
		{
		}

		Sphere(const Vector& sphere_center, float sphere_radius) : center(sphere_center), radius(sphere_radius)
		{
		}

		Vector center;
		float radius;
	};

	// A plane: its unit normal and its distance from the origin along the
	// normal (the points p with dot_product(normal, p) == offset).
	struct Plane
	{
		Plane()
		{
		}

		Plane(const Vector& point, const Vector& plane_normal)
		{
			set(point, plane_normal);
		}

		// Where a sphere is: 1 in front of the plane, 2 behind it, 0 when it
		// touches it.
		int classify(const Vector& point, float sphere_radius) const
		{
			const float d = distance(point);
			if (d > sphere_radius)
			{
				return 1;
			}
			if (d < -sphere_radius)
			{
				return 2;
			}
			return 0;
		}

		// The plane through 'point', facing along 'n' (normalised here).
		void set(const Vector& point, const Vector& n)
		{
			normal = n;
			normal.normalize();
			offset = dot_product(point, normal);
		}

		// The signed distance of a point (positive in front).
		float distance(const Vector& point) const
		{
			return dot_product(point, normal) - offset;
		}

		Vector normal;
		float offset;
	};

	// A view frustum: the transform of the eye, the horizontal and vertical
	// fields of view and the far distance.
	struct Frustum
	{
		Frustum(const Transform& eye, float horizontal_fov, float vertical_fov, float far_distance) : transform(eye),
			horizontalFov(horizontal_fov), verticalFov(vertical_fov), farDistance(far_distance)
		{
		}

		// The six planes, normals inwards: 0 near (at the eye, along -k), 1
		// far (farDistance along -k), 2 / 3 the sides turned about j by half
		// of horizontalFov, 4 / 5 top and bottom turned about i by half of
		// verticalFov. (Common.dll's own; not exported.)
		Plane get_plane(int side) const;

		Transform transform;
		float horizontalFov;	// the horizontal field of view (radians)
		float verticalFov;		// the vertical field of view (radians)
		float farDistance;
	};
}

#endif // GEOMETRY_H
