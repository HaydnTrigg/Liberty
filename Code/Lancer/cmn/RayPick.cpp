#include <DALib/DALib.h>

#include "cmn/RayPick.h"

/*
 * cmn/RayPick.cpp
 *
 * Picking an engine instance's part along a ray.
 */

RayPick::RayPick(bool flag)
{
	hits = 0;
	nearest = 0.0f;
	instance = INVALID_INSTANCE_INDEX;
	unknown4C = flag;
}

void RayPick::set_ray(const Vector& from, const Vector& to)
{
	origin = from;
	direction = to - origin;
	direction.normalize();
	length = -1.0f;
	hits = 0;
	instance = INVALID_INSTANCE_INDEX;
	nearest = 0.0f;
}

float RayPick::closest(const Vector& origin, const Vector& direction, const Vector& center, float radius,
	Vector& ray_point, Vector& sphere_point, const Transform& transform)
{
	float result = 1.0f;
	const Vector world = transform * center;
	const Vector to_center = world - origin;

	const float t = dot_product(to_center, direction);
	if (t < 0.0f)
	{
		ray_point = origin;
	}
	else
	{
		ray_point = origin + direction * t;
		result = t / to_center.magnitude();
	}

	const Vector offset = ray_point - world;
	const float distance = offset.magnitude();
	sphere_point = world + offset * (radius / distance);
	if (distance < radius)
	{
		ray_point = sphere_point;
	}

	return result;
}

bool RayPick::pick(INSTANCE_INDEX instance, float max_distance)
{
	bool hit = false;
	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
		child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
	{
		if (pick(child, max_distance))
		{
			hit = true;
		}
	}

	float radius;
	Vector center;
	DALib::Engine->get_instance_bounding_sphere(instance, EN_DONT_RECURSE, &radius, &center);

	Vector on_ray;
	Vector on_sphere;
	const float cosine = closest(origin, direction, center, radius, on_ray, on_sphere, DALib::Engine->get_transform(instance));
	if (cosine > 0.5f)
	{
		const Vector gap = on_ray - on_sphere;
		const float key = -cosine;
		if (gap.magnitude() <= max_distance && (hits == 0 || key < nearest))
		{
			nearest = key;
			ray_point = on_ray;
			sphere_point = on_sphere;
			hits++;
			hit = true;
		}
	}

	return hit;
}
