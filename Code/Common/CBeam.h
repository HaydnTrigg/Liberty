#pragma once

#ifndef CBEAM_H
#define CBEAM_H

#include <x86math/3dMath.h>

#include "Archetype.h"
#include "CBase.h"
#include "CMunition.h"
#include "Common.h"

/*
 * CBeam.h
 *
 * A beam (a gun's bolt): no physics of its own; move steps it along its
 * velocity, and the collisions are found along the step. Its collision group
 * is the owner's id in base 24. The destructor is implicit.
 */

struct COMMON_DEC CBeam : public CMunition
{
	CBeam(CObject::Class object_class = CBEAM_OBJECT);

	static CBeam* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CBEAM_OBJECT) == CBEAM_OBJECT ? static_cast<CBeam*>(object) : nullptr;
	}

	static CBeam* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	const Vector& get_last_pos() const
	{
		if (moved)
		{
			return lastPosition;
		}

		return get_position();
	}

	virtual float get_mass() const;
	virtual Vector get_velocity() const;
	void move(float delta);

	const Archetype::Munition* munitionarch() const
	{
		return static_cast<const Archetype::Munition*>(archetype);
	}

	void set_velocity(const Vector& v)
	{
		velocity = v;
	}

	const char* get_collision_group() const
	{
		return collisionGroup;
	}

protected:
	virtual void expire_safe_time();
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity);

public:
	char collisionGroup[8];					// the PhySys collision group
	Vector velocity;						// set_velocity
	Vector startPosition;					// the position before the first move
	Vector lastPosition;					// the position before the last move
	bool moved;								// set by the first move
};

#endif // CBEAM_H
