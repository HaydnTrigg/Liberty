#pragma once

#ifndef COLLISION_H
#define COLLISION_H

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * Collision.h
 *
 * The damage of collisions and impacts, with the tuning values Load reads
 * (Free forgets them).
 */

class INI_Reader;

namespace Collision
{
	COMMON_DEC float CalcCollisionDamage(unsigned int type, const Vector& velocity, const Vector& other_velocity);
	COMMON_DEC float CalcCollisionDamage(float impulse, float mass, float hit_pts);
	COMMON_DEC void Free();
	COMMON_DEC float GetImpactDamageFromType(unsigned int type);
	COMMON_DEC bool Load(INI_Reader& ini);
}

#endif // COLLISION_H
