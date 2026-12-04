#include <math.h>
#include <stdlib.h>

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * RandomPoints.cpp
 *
 * Random points in shapes and random directions, from rand(). The shapes
 * other than the box are centered on the origin; the cylinder and the ring
 * stand on the y axis and reach from -height to height.
 */

namespace
{
	// A random fraction, 0 up to 1.
	float RandomFraction()
	{
		return rand() / 32768.0f;
	}

	// A random number, 0 up to 'scale'.
	double RandomUpTo(double scale)
	{
		return RandomFraction() * scale;
	}

	const double TWO_PI = 2.0 * PI;
}

Vector random_on_unit_sphere()
{
	const float u = RandomFraction();
	const float v = RandomFraction();
	float cosPhi = static_cast<float>(u * 2.0 - 1.0);
	if (cosPhi < -1.0)
	{
		cosPhi = -1.0f;
	}
	if (cosPhi > 1.0)
	{
		cosPhi = 1.0f;
	}

	const float phi = acos(cosPhi);
	const float theta = static_cast<float>(v * TWO_PI);

	Vector point;
	point.x = sin(theta) * sin(phi);
	point.y = cos(phi);
	point.z = cos(theta) * sin(phi);
	return point;
}

// The cube root of the radius fraction makes the points uniform in the
// volume.
Vector random_inside_sphere(float radius)
{
	const float r = static_cast<float>(pow(RandomFraction(), 1.0 / 3.0) * radius);
	const float cosPhi = static_cast<float>(RandomUpTo(2.0) - 1.0);
	const float sinPhiR = sin(acos(cosPhi)) * r;
	const float theta = static_cast<float>(RandomUpTo(TWO_PI));

	Vector point;
	point.x = sin(theta) * sinPhiR;
	point.y = cosPhi * r;
	point.z = cos(theta) * sinPhiR;
	return point;
}

Vector random_inside_cylinder(float radius, float height)
{
	const float r = sqrt(RandomFraction()) * radius;
	const float bottom = -height;
	const double t = RandomFraction();
	const float theta = static_cast<float>(RandomUpTo(TWO_PI));

	Vector point;
	point.x = sin(theta) * r;
	point.y = static_cast<float>(bottom + (height - bottom) * t);
	point.z = cos(theta) * r;
	return point;
}

Vector random_inside_ring(float outer_radius, float inner_radius, float height)
{
	const float r = inner_radius + (outer_radius - inner_radius) * sqrt(RandomFraction());
	const float bottom = -height;
	const double t = RandomFraction();
	const float theta = static_cast<float>(RandomUpTo(TWO_PI));

	Vector point;
	point.x = sin(theta) * r;
	point.y = static_cast<float>(bottom + (height - bottom) * t);
	point.z = cos(theta) * r;
	return point;
}

// From the origin to (x, y, z).
Vector random_inside_box(float x, float y, float z)
{
	Vector point;
	point.x = rand() * x / 32768.0f;
	point.y = rand() * y / 32768.0f;
	point.z = rand() * z / 32768.0f;
	return point;
}

Vector random_inside_ellipsoid(float x, float y, float z)
{
	const float rx = static_cast<float>(pow(RandomFraction(), 1.0 / 3.0) * x);
	const float ry = static_cast<float>(pow(RandomFraction(), 1.0 / 3.0) * y);
	const float rz = static_cast<float>(pow(RandomFraction(), 1.0 / 3.0) * z);
	const float cosPhi = static_cast<float>(RandomUpTo(2.0) - 1.0);
	const float sinPhi = sin(acos(cosPhi));
	const float theta = static_cast<float>(RandomUpTo(TWO_PI));

	Vector point;
	point.x = sin(theta) * (sinPhi * rx);
	point.y = cosPhi * ry;
	point.z = cos(theta) * (sinPhi * rz);
	return point;
}

// A random direction around 'direction', at most 'angle' below the plane
// normal to it: made around z (z from -sin(angle) to 1), then turned onto
// 'direction'.
Vector random_sphere_constrained(const Vector& direction, float angle)
{
	const Vector up(0.0f, 0.0f, 1.0f);
	const Quaternion q(cross_product(direction, up), acos(dot_product(direction, up)));
	const float minZ = -sin(angle);
	const float z = static_cast<float>(RandomUpTo(1.0f - minZ) + minZ);
	const float theta = static_cast<float>(RandomUpTo(TWO_PI));
	const float latitude = asin(z);
	const Vector point(cos(theta) * cos(latitude), sin(theta) * cos(latitude), z);
	return transpose_mul(Matrix(q), point);
}

// A random direction between 'min_angle' and 'max_angle' away from the z
// axis, at a random angle around it, turned onto 'direction' (unless that
// is z already).
Vector random_sphere_constrained_2(const Vector& direction, float min_angle, float max_angle)
{
	const float elevation = static_cast<float>(RandomUpTo(max_angle - min_angle) + min_angle);
	Vector point(sin(elevation), 0.0f, cos(elevation));

	const double t = RandomFraction();
	Matrix spin;
	spin.set_z_rotation(static_cast<float>(t * TWO_PI));
	point = mul(spin, point);

	const Vector up(0.0f, 0.0f, 1.0f);
	const float cosAngle = dot_product(direction, up);
	if (cosAngle < 0.998)
	{
		const Quaternion q(cross_product(direction, up), acos(cosAngle));
		return transpose_mul(Matrix(q), point);
	}
	return point;
}
