#pragma once

#ifndef CCOUNTERMEASURE_H
#define CCOUNTERMEASURE_H

#include <x86math/3dMath.h>

#include "Archetype.h"
#include "CBase.h"
#include "CProjectile.h"
#include "Common.h"

/*
 * CCounterMeasure.h
 *
 * A countermeasure (a decoy that diverts missiles). The destructor is
 * implicit.
 */

struct COMMON_DEC CCounterMeasure : public CProjectile
{
	CCounterMeasure(CObject::Class object_class = CCOUNTERMEASURE_OBJECT);

	static CCounterMeasure* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CCOUNTERMEASURE_OBJECT) == CCOUNTERMEASURE_OBJECT ? static_cast<CCounterMeasure*>(object) : nullptr;
	}

	static CCounterMeasure* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	const Archetype::CounterMeasure* countermeasure_arch()
	{
		return static_cast<const Archetype::CounterMeasure*>(archetype);
	}

	virtual int update(float delta, unsigned int flags);

protected:
	virtual void expire_safe_time();
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity);
};

#endif // CCOUNTERMEASURE_H
