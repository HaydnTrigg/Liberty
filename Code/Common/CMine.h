#pragma once

#ifndef CMINE_H
#define CMINE_H

#include <x86math/3dMath.h>

#include "Archetype.h"
#include "CBase.h"
#include "CProjectile.h"
#include "Common.h"

/*
 * CMine.h
 *
 * A mine a mine dropper laid. The destructor is implicit.
 */

struct COMMON_DEC CMine : public CProjectile
{
	CMine(CObject::Class object_class = CMINE_OBJECT);

	static CMine* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CMINE_OBJECT) == CMINE_OBJECT ? static_cast<CMine*>(object) : nullptr;
	}

	static CMine* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	const Archetype::Mine* minearch()
	{
		return static_cast<const Archetype::Mine*>(archetype);
	}

	virtual int update(float delta, unsigned int flags);

protected:
	virtual void expire_safe_time();
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity);
};

#endif // CMINE_H
