#include <math.h>
#include <stdlib.h>

#include <Common/CBeam.h>
#include <Common/CMine.h>
#include <Common/CObject.h>
#include <x86math/3dMath.h>

#include "space/Mine.h"
#include "space/SpaceMath.h"

/*
 * space/Mine.cpp
 *
 * The mines on the client (space/Mine.h): their Common.dll object made or
 * found, the player's own simulated, the others' (multiplayer) carried on
 * between the server's updates; only bullets set them off; a mine whose
 * explosion went off stands still.
 *
 * Also two helpers of space/SpaceMath.h: the heading of a direction on a
 * plane and a random float.
 */

void Mine::make_cobject(Archetype::Root* arch)
{
	create_cobject(CObject::CMINE_OBJECT, arch);
	CMine::cast(CBase::cobject())->open(arch);
}

bool Mine::find_cobject(const unsigned int& id)
{
	CBase::cobject(CObject::Find(id, CObject::CMINE_OBJECT));
	advise(true);
	return CBase::cobject() != nullptr;
}

void Mine::update(float dt)
{
	Projectile::update(dt);
	update_cobject(dt);
}

void Mine::update_zone(float dt)
{
	find_zone_once();
}

// Only bullets hit it.
void Mine::hit_by_munition(const CollisionInfo& info, unsigned short subObj, GameObject* munition)
{
	if (munition && CBeam::cast(munition))
	{
		GameObject::hit_by_munition(info, subObj, munition);
	}
}

Vector Mine::get_velocity() const
{
	if (fused)
	{
		return Vector(0.0f, 0.0f, 0.0f);
	}
	return IObjInspectImpl::get_velocity();
}

float HeadingAngle(float x, float y)
{
	float ax = fabsf(x);
	float ay = fabsf(y);
	if (x == 0.0f && y == 0.0f)
	{
		return 0.0f;
	}

	if (ax > ay)
	{
		float a = atanf(y / ax);
		if (x > 0.0f)
		{
			return a - 1.5707964f;
		}
		return 1.5707964f - a;
	}

	float a = atanf(-(x / ay));
	if (y < 0.0f)
	{
		if (a > 0.0f)
		{
			return 3.1415927f - a;
		}
		return -3.1415927f - a;
	}
	return a;
}

float RandomFloat(float max)
{
	return rand() * max * (1.0f / RAND_MAX);
}
