#include <math.h>
#include <stdlib.h>

#include <algorithm>

#include <x86math/3dMath.h>

#include <Common/CObject.h>
#include <Common/CSimple.h>
#include <Common/IBehaviorManager.h>
#include <Common/IObjRW.h>
#include <Common/PathfindManager.h>
#include <Common/PhySys.h>

#include "../FastInvSqrt.h"

/*
 * PathfindRay.cpp
 *
 * The probe rays of the AI's path finder (PathfindManager::rays): one ray
 * ahead of the ship circling round its axis; while it meets an obstacle in
 * range three random rays more are cast and their hits remembered for a
 * second, and the ship steers off the remembered hits.
 */

namespace
{
	// The ray's length at the ship's nose.
	const float RAY_LENGTH = 900.0f;

	// The obstacle range per unit of ship length, and its limit.
	const float RANGE_PER_LENGTH = 50.0f;
	const float MAX_RANGE = 750.0f;

	// How fast the ray circles round the ship's axis (radians per second).
	const float SPIN_RATE = 6.89f;

	// How long the avoidance holds after the last hit.
	const float HOLD_TIME = 1.0f;

	// The turn off the obstacle direction per (1 - cosine), and towards the
	// destination.
	const float TURN_PER_COSINE = 0.2f;
	const float DESTINATION_TURN_PER_COSINE = 2.0f;

	// The rotation by 'angle' about 'axis' (of any length).
	Quaternion get_rotation(const Vector& axis, float angle)
	{
		Quaternion q;
		const float half = angle * 0.5f;
		q.s = cosf(half);
		q.v = axis * (sinf(half) / axis.magnitude());
		return q;
	}
}

void PathfindRay::init(IBehaviorManager* m)
{
	manager = m;
	time = 0.0f;
	Vector lo, hi;
	m->owner.get()->get_archetype_extents(lo, hi);
	length = -lo.z;
	width = (std::max)(fabsf(hi.x - lo.x), fabsf(hi.y - lo.y));
}

// The mean of (2 * the direction from each hit to the ship + the hit's
// normal), normalised; false without hits.
bool PathfindRay::Memory::get_direction(const Transform& xform, Vector& dir)
{
	Vector sum(0.0f, 0.0f, 0.0f);
	int count = 0;
	for (int i = 0; i < 25; i++)
	{
		if (hits[i].life > 0.0f)
		{
			Vector away = xform.translation - hits[i].position;
			away.normalize();
			sum += away + away + hits[i].normal;
			count++;
		}
	}
	if (count > 0)
	{
		dir = sum / static_cast<float>(count);
		if (dir.magnitude_squared() > 0.00001f)
		{
			dir /= dir.magnitude();
		}
		return true;
	}
	return false;
}

void PathfindRay::Memory::update(float dt)
{
	for (int i = 0; i < 25; i++)
	{
		if (hits[i].life > 0.0f)
		{
			hits[i].life -= dt;
			if (hits[i].life < 0.0f)
			{
				hits[i].life = 0.0f;
			}
		}
	}
}

// A free hit, looking from 'next' on, else the one that dies first.
PathfindRay::Hit* PathfindRay::Memory::get_hit()
{
	float least = 1e+08f;
	int oldest = -1;
	for (int i = 0; i < 25; i++)
	{
		const int index = (next + i) % 25;
		Hit* hit = &hits[index];
		if (hit->life <= 0.0f)
		{
			next = index;
			return hit;
		}
		if (least > hit->life)
		{
			oldest = index;
			least = hit->life;
		}
	}
	return &hits[oldest];
}

void PathfindRay::update(float dt)
{
	IObjRW* ship = manager->owner.get();

	memory.update(dt);
	time += dt;
	blocker.hold_time -= dt;
	if (blocker.hold_time < 0.0f)
	{
		blocker.hold_time = 0.0f;
	}

	if (!system)
	{
		blocker.reset();
		return;
	}

	const float speed = fast_length(ship->get_velocity());
	if (speed < 1.0f)
	{
		blocker.reset();
		return;
	}

	const float angle = fmodf(SPIN_RATE * time, 2.0f * PI);
	const Transform& xform = ship->get_transform();
	const Vector heading = -xform.get_k();
	const Vector origin = xform.translation + heading * length;
	const Matrix& orient = xform.get_orientation();

	float range = RANGE_PER_LENGTH * length;
	if (range == 0.0f)
	{
		blocker.reset();
		return;
	}
	if (range > MAX_RANGE)
	{
		range = MAX_RANGE;
	}

	// The circling ray.
	const float spread = RAY_LENGTH / range * width;
	const Vector end = origin + orient * Vector(cosf(angle) * spread, spread * sinf(angle), -RAY_LENGTH);
	PhySys::RayHit hits[8];
	const int count = PhySys::FindRayCollisions(system, origin, end, hits, 8);
	unsigned int own_type;
	ship->get_type(own_type);

	const Vector destination = manager->pathfindManager->goal_position;
	const bool has_destination = destination.magnitude_squared() > 1.0f;
	bool hit = false;
	blocker.blocked = false;
	for (int k = 0; k < count; k++)
	{
		CSimple* simple = CSimple::cast(hits[k].object);
		if (simple && (simple->type & 0x20C150) && simple->type != own_type)
		{
			const float distance = fast_length(hits[k].position - origin);

			// Nothing to avoid when the destination is nearer than the
			// obstacle.
			if (has_destination && fast_length(destination - origin) < distance)
			{
				blocker.reset();
				return;
			}
			blocker.blocked = true;
			blocker.obstacle = simple->get_id();
			if (distance < range)
			{
				hit = true;
				blocker.hit_position = hits[k].position;
				blocker.hit_normal = hits[k].normal;
			}
		}
	}

	if (!hit)
	{
		// The avoidance has run out (hold_time is clamped to 0 above): head for
		// the destination.
		if (blocker.hold_time <= 0.0f && has_destination &&
			PhySys::FindRayCollisions(system, origin, destination, hits, 1) > 0)
		{
			const Vector forward = -orient.get_k();
			Vector to = destination - origin;
			to.normalize();
			const float cosine = dot_product(to, forward);
			Vector dir = to;
			if (fabsf(cosine) <= 0.98f)
			{
				dir = Matrix(get_rotation(cross_product(forward, to), (1.0f - cosine) * DESTINATION_TURN_PER_COSINE)) * forward;
			}
			blocker.direction = dir;
			blocker.point = dir * 1000.0f + origin;
			return;
		}
		blocker.avoiding = false;
		return;
	}

	// Three random rays within half the range round the axis; their hits are
	// remembered.
	blocker.avoiding = true;
	const float spread_half = range * 0.5f;
	for (int n = 0; n < 3; n++)
	{
		const float r = spread_half * (rand() * (1.0f / 32768.0f));
		const float a = rand() * (1.0f / 32768.0f) * (2.0f * PI);
		const Vector point = orient * Vector(cosf(a) * r, sinf(a) * r, -range) + origin;
		PhySys::RayHit one;
		if (PhySys::FindRayCollisions(system, origin, point, &one, 1) > 0)
		{
			Hit* slot = memory.get_hit();
			slot->position = one.position;
			slot->normal = one.normal;
			slot->life = 1.0f;
		}
	}

	Vector away;
	if (!memory.get_direction(xform, away))
	{
		blocker.reset();
		return;
	}

	blocker.direction = away;
	blocker.hold_time = HOLD_TIME;
	if (speed > 1.0f)
	{
		blocker.speed_ratio = fast_length(blocker.hit_position - origin) / speed;
	}
	else
	{
		blocker.speed_ratio = 0.0f;
	}

	// The heading turned off the hits, the more the more they are ahead.
	const float cosine = dot_product(heading, blocker.direction);
	Vector dir = heading;
	if (fabsf(cosine) <= 0.999f)
	{
		float turn = (1.0f - cosine) * TURN_PER_COSINE;
		if (cosine > 0.0f)
		{
			turn = 0.0f;
		}
		dir = Matrix(get_rotation(cross_product(heading, blocker.direction), turn)) * heading;
	}
	blocker.direction = dir;
	blocker.point = dir * range * 10.0f + origin;
}

float PathfindRay::get_throttle()
{
	if (blocker.avoiding && manager->owner.get())
	{
		if (blocker.speed_ratio > 5.0f)
		{
			return 0.8f;
		}
		if (blocker.speed_ratio < 1.0f)
		{
			return 0.4f;
		}
		const float t = (blocker.speed_ratio - 1.0f) * 0.25f;
		return t * t * 0.4f + 0.4f;
	}
	return 1.0f;
}

bool PathfindRay::get_direction(Vector& dir, unsigned int& obstacle)
{
	if (blocker.avoiding)
	{
		dir = blocker.direction;
		obstacle = blocker.obstacle;
		return true;
	}
	return false;
}

bool PathfindRay::get_point(Vector& point, unsigned int& obstacle)
{
	if (blocker.avoiding)
	{
		point = blocker.point;
		obstacle = blocker.obstacle;
		return true;
	}
	return false;
}
