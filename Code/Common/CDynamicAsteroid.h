#pragma once

#ifndef CDYNAMICASTEROID_H
#define CDYNAMICASTEROID_H

#include <x86math/3dMath.h>

#include "CBase.h"
#include "CObject.h"
#include "Common.h"

/*
 * CDynamicAsteroid.h
 *
 * An asteroid that moves (a CObject, not a CSimple: no hit points).
 */

namespace Archetype
{
	struct DynamicAsteroid;
}

struct COMMON_DEC CDynamicAsteroid : public CObject
{
	// What init passes to init_physics.
	struct CreateParms
	{
		unsigned int system;				// init_physics' third argument
		Vector velocity;
		Vector angularVelocity;
	};

protected:
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity, unsigned int system);

public:
	CDynamicAsteroid();
	virtual ~CDynamicAsteroid();

	const Archetype::DynamicAsteroid* dynamicAsteroidArch() const;
	void init(const CreateParms& parms);
	virtual int update(float delta, unsigned int flags);

	static CDynamicAsteroid* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CDYNAMICASTEROID_OBJECT) == CDYNAMICASTEROID_OBJECT ? static_cast<CDynamicAsteroid*>(object) : nullptr;
	}

	static CDynamicAsteroid* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}
};

#endif // CDYNAMICASTEROID_H
