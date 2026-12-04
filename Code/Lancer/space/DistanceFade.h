#pragma once

#ifndef LANCER_SPACE_DISTANCEFADE_H
#define LANCER_SPACE_DISTANCEFADE_H

#include <x86math/3dMath.h>

/*
 * space/DistanceFade.h
 *
 * A level between 0 and 1 that follows the distance of two points at a rate
 * per second: 1 within the near distance, 0 beyond the far one (and without
 * a second point), linear between them. The trade lanes fade their rings'
 * active effects with it.
 */

struct DistanceFade
{
	DistanceFade();

	void set(float rate, float distance1, float distance2);

	// The level a frame on.
	float update(float dt, const Vector* a, const Vector* b);

	// The level towards the target at the rate.
	float approach(float target, float dt)
	{
		if (level < target)
		{
			level += dt * rate;
			if (level > target)
			{
				level = target;
			}
		}
		else if (level > target)
		{
			level -= dt * rate;
			if (level < target)
			{
				level = target;
			}
		}
		return level;
	}

	float far_distance;
	float near_distance;
	float level;
	float rate;						// per second
};

#endif // LANCER_SPACE_DISTANCEFADE_H
