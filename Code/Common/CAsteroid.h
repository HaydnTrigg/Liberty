#pragma once

#ifndef CASTEROID_H
#define CASTEROID_H

#include <x86math/3dMath.h>

#include "CBase.h"
#include "CSimple.h"
#include "CmnAsteroid.h"
#include "Common.h"

/*
 * CAsteroid.h
 *
 * An asteroid of an asteroid field (CmnAsteroid::CAsteroidField; the field's
 * cubes make them): its id in the field, whether it is a mine and whether it
 * kills on contact.
 */

namespace Archetype
{
	struct Asteroid;
}

struct COMMON_DEC CAsteroid : public CSimple
{
	// What init copies into the members.
	struct CreateParms : public CSimple::CreateParms
	{
		CreateParms() : asteroidID(0), cubeID(0), mine(false), instantKill(false), ownerField(nullptr)
		{
		}

		unsigned long asteroidID;
		unsigned int cubeID;				// the id of the asteroid cube it belongs to
		bool mine;
		bool instantKill;
		const CmnAsteroid::CAsteroidField* ownerField;
	};

	CAsteroid();
	virtual ~CAsteroid();

	const Archetype::Asteroid* asteroidarch() const;

	unsigned long get_asteroid_id()
	{
		return asteroidID;
	}

	bool is_mine()
	{
		return mine;
	}

	bool is_instant_kill()
	{
		return instantKill;
	}

	const CmnAsteroid::CAsteroidField* get_owner_field()
	{
		return ownerField;
	}

	virtual Vector get_velocity() const;
	void init(const CreateParms& parms);

	void set_system(unsigned int sys)
	{
		asteroidSystem = sys;
	}

	virtual int update(float delta, unsigned int flags);

protected:
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity);

public:
	static CAsteroid* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CASTEROID_OBJECT) == CASTEROID_OBJECT ? static_cast<CAsteroid*>(object) : nullptr;
	}

	static CAsteroid* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	unsigned int unknownE4;					// never set or read
	unsigned long asteroidID;				// get_asteroid_id
	unsigned int cubeID;					// the id of its asteroid cube (init)
	bool mine;								// is_mine
	bool instantKill;						// is_instant_kill
	unsigned int asteroidSystem;			// set_system; init_physics hands it to the physics
	const CmnAsteroid::CAsteroidField* ownerField;	// get_owner_field
};

#endif // CASTEROID_H
