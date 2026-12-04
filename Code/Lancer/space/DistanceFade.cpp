#include <math.h>

#include <x86math/3dMath.h>

#include "space/DistanceFade.h"

/*
 * space/DistanceFade.cpp
 *
 * A level that follows the distance of two points (space/DistanceFade.h):
 * the trade lane rings fade their active effects with it.
 */

DistanceFade::DistanceFade()
{
	level = 1.0f;
}

// The rate per second (not below 0) and the two distances, the nearer one
// first whatever their order.
void DistanceFade::set(float rate, float distance1, float distance2)
{
	far_distance = distance2;
	near_distance = distance1;
	if (distance1 > distance2)
	{
		near_distance = distance2;
		far_distance = distance1;
	}

	this->rate = rate > 0.0f ? rate : 0.0f;
}

// Towards 1 within the near distance, 0 beyond the far one (or without a
// second point), linearly in between.
float DistanceFade::update(float dt, const Vector* a, const Vector* b)
{
	if (b == nullptr)
	{
		return approach(0.0f, dt);
	}

	float distance2 = (*a - *b).magnitude_squared();

	if (distance2 >= far_distance * far_distance)
	{
		approach(0.0f, dt);
	}
	else if (distance2 <= near_distance * near_distance)
	{
		approach(1.0f, dt);
	}
	else
	{
		approach(static_cast<float>(1.0 - (sqrt(distance2) - near_distance) / (far_distance - near_distance)), dt);
	}
	return level;
}
