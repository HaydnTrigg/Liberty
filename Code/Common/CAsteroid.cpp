#include <string.h>

#include "Archetype.h"
#include "CAsteroid.h"
#include "CDynamicAsteroid.h"
#include "PhySys.h"

/*
 * CAsteroid.cpp
 *
 * The asteroids of the asteroid fields (CAsteroid; all but immovable) and the
 * asteroids that move (CDynamicAsteroid).
 */

// The two flags (mine, instantKill) are set by init; unknownE4 is neither
// set nor read anywhere.
CAsteroid::CAsteroid() : CSimple(CObject::CASTEROID_OBJECT), asteroidID(0), cubeID(0), asteroidSystem(0),
	ownerField(nullptr)
{
}

CAsteroid::~CAsteroid()
{
	PhySys::SetCollisionState(this, false);
}

const Archetype::Asteroid* CAsteroid::asteroidarch() const
{
	return static_cast<const Archetype::Asteroid*>(archetype);
}

// An asteroid does not move.
Vector CAsteroid::get_velocity() const
{
	return Vector(0.0f, 0.0f, 0.0f);
}

int CAsteroid::update(float delta, unsigned int flags)
{
	return CSimple::update(delta, flags);
}

void CAsteroid::init(const CreateParms& parms)
{
	CSimple::init(parms);
	asteroidID = parms.asteroidID;
	cubeID = parms.cubeID;
	mine = parms.mine;
	instantKill = parms.instantKill;
	ownerField = parms.ownerField;
}

// The velocities are not used: an asteroid is all but immovable (mass 1000,
// damping 1e6).
void CAsteroid::init_physics(const Vector&, const Vector&)
{
	PhySys::CreateParms parms;
	strcpy(parms.collisionGroup, "Asteroid");
	parms.unmoveable = true;
	parms.mass = 1000.0f;
	parms.linearDamping = 1000000.0f;
	parms.angularDamping.set(1000000.0f, 1000000.0f, 1000000.0f);
	parms.system = asteroidSystem;
	PhySys::BuildIVP_Real(this, parms);
}

CDynamicAsteroid::CDynamicAsteroid() : CObject(CObject::CDYNAMICASTEROID_OBJECT)
{
}

CDynamicAsteroid::~CDynamicAsteroid()
{
	PhySys::SetCollisionState(this, false);
}

const Archetype::DynamicAsteroid* CDynamicAsteroid::dynamicAsteroidArch() const
{
	return static_cast<const Archetype::DynamicAsteroid*>(archetype);
}

int CDynamicAsteroid::update(float delta, unsigned int flags)
{
	return CObject::update(delta, flags);
}

void CDynamicAsteroid::init(const CreateParms& parms)
{
	init_physics(parms.velocity, parms.angularVelocity, parms.system);
}

// The velocities are not used.
void CDynamicAsteroid::init_physics(const Vector&, const Vector&, unsigned int system)
{
	PhySys::CreateParms parms;
	strcpy(parms.collisionGroup, "DynAst");
	parms.unmoveable = false;
	parms.mass = 1.0f;
	parms.linearDamping = 0.00001f;
	parms.angularDamping.zero();
	parms.system = system;
	PhySys::BuildIVP_Real(this, parms);
}
