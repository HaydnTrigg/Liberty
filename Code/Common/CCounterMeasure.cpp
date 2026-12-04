#include <stdlib.h>

#include "Archetype.h"
#include "CCounterMeasure.h"
#include "IObjDB.h"
#include "PhySys.h"
#include "Universe.h"

/*
 * CCounterMeasure.cpp
 *
 * A countermeasure a countermeasure dropper launched.
 */

CCounterMeasure::CCounterMeasure(CObject::Class object_class) : CProjectile(object_class)
{
}

int CCounterMeasure::update(float delta, unsigned int flags)
{
	return CProjectile::update(delta, flags);
}

// From now on it may hit its owner: no collision group.
void CCounterMeasure::expire_safe_time()
{
	PhySys::SetCollisionGroup(this, "");
}

// The archetype's mass and linear drag, a collision group named after the
// owner (its id in base 24: the countermeasure does not hit what launched
// it), then the launch velocity and the spin (in the object's frame).
void CCounterMeasure::init_physics(const Vector& velocity, const Vector& angular_velocity)
{
	PhySys::CreateParms parms;
	_itoa(owner, parms.collisionGroup, 24);
	parms.unmoveable = false;
	parms.mass = countermeasure_arch()->mass;
	parms.linearDamping = countermeasure_arch()->linearDrag / countermeasure_arch()->mass;
	parms.system = get_object_database()->get_system()->get_id();
	PhySys::BuildIVP_Real(this, parms);
	PhySys::AddToVelocity(this, velocity);
	PhySys::AddToAngularVelocityOS(this, get_orientation().get_transpose() * angular_velocity);
}
