#pragma once

#ifndef CGUIDED_H
#define CGUIDED_H

#include <x86math/3dMath.h>

#include "Archetype.h"
#include "BaseWatcher.h"
#include "CBase.h"
#include "CMunition.h"
#include "Common.h"
#include "IObjRW.h"

/*
 * CGuided.h
 *
 * A guided missile: it follows its target (an IObjRW and a sub-object)
 * while its seeker can see it, and its motor runs for the motor data's
 * lifetime after the delay.
 */

struct COMMON_DEC CGuided : public CMunition
{
	// What a CGuided is made with: CProjectile's parameters and the target.
	struct COMMON_DEC CreateParms : public CProjectile::CreateParms
	{
		CreateParms() : target(nullptr), subTarget(SUBOBJ_ID_NONE)
		{
		}

		IObjRW* target;
		unsigned short subTarget;
	};

	CGuided(CObject::Class object_class = CGUIDED_OBJECT);
	virtual ~CGuided();

	static CGuided* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CGUIDED_OBJECT) == CGUIDED_OBJECT ? static_cast<CGuided*>(object) : nullptr;
	}

	static CGuided* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	const Archetype::MotorData* get_motor_arch() const
	{
		return motor;
	}

	unsigned short get_sub_target() const
	{
		return subTarget;
	}

	IObjRW* get_target() const
	{
		return target.get();
	}

	void init(const CreateParms& parms);

	bool motor_on() const
	{
		return motor != nullptr && age >= motor->delay && motor->lifetime + motor->delay >= age;
	}

	bool seeker_can_see(const Vector& position) const;
	static bool seeker_can_see(const Vector& position, const Vector& direction, const Vector& target, const Archetype::Munition* munition);

	void set_sub_target(unsigned short id)
	{
		if (munitionarch()->is_guided())
		{
			subTarget = id;
		}
	}

	void set_target(IObjRW* object)
	{
		if (munitionarch()->is_guided())
		{
			target = object;
		}
	}

	virtual int update(float delta, unsigned int flags);

protected:
	virtual void expire_safe_time();
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity);

public:
	Watcher<IObjRW> target;
	unsigned short subTarget;				// SUBOBJ_ID_NONE: the target itself
	const Archetype::MotorData* motor;		// init: the munition's motor (null: none)
	float age;								// the time since launch
};

#endif // CGUIDED_H
