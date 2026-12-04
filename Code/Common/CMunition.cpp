#include <stdlib.h>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include "Archetype.h"
#include "CBeam.h"
#include "CGuided.h"
#include "IObjDB.h"
#include "PhySys.h"
#include "Universe.h"

/*
 * CMunition.cpp
 *
 * The munitions: guided missiles (CGuided) and beams (CBeam).
 */

// The whole target; no motor. The age is set by init.
CGuided::CGuided(CObject::Class object_class) : CMunition(object_class), subTarget(SUBOBJ_ID_NONE), motor(nullptr)
{
}

CGuided::~CGuided()
{
}

// The target from the parameters; the motor the archetype names (none
// without one).
void CGuided::init(const CreateParms& parms)
{
	CProjectile::init(parms);
	target = parms.target;
	subTarget = parms.subTarget;
	age = 0.0f;
	motor = !munitionarch()->motorID.IsEmpty() ? Archetype::GetMotor(munitionarch()->motorID.get_id()) : nullptr;
}

// The time it has flown (motor_on compares it with the motor's delay and
// lifetime).
int CGuided::update(float delta, unsigned int flags)
{
	age += delta;
	return CProjectile::update(delta, flags);
}

// From now on it may hit its owner: no collision group.
void CGuided::expire_safe_time()
{
	PhySys::SetCollisionGroup(this, "");
}

// The seeker at 'from' looking along 'heading' sees 'to': within its range
// and its cone (the cosine of the angle between the heading and the
// direction at least the archetype's seeker_fov_deg, which is kept as its
// cosine).
bool CGuided::seeker_can_see(const Vector& from, const Vector& to, const Vector& heading, const Archetype::Munition* munition)
{
	Vector direction = to - from;
	if (dot_product(direction, direction) < munition->seekerRange * munition->seekerRange)
	{
		direction.normalize();
		return dot_product(direction, heading) >= munition->seekerFovDeg;
	}
	return false;
}

// From the missile's position along its heading (-k of the orientation).
bool CGuided::seeker_can_see(const Vector& position) const
{
	return seeker_can_see(get_position(), position, -get_orientation().get_k(), munitionarch());
}

// The archetype's mass, no damping, a collision group named after the owner
// (its id in base 24), then the launch velocity and the spin (in the
// object's frame).
void CGuided::init_physics(const Vector& velocity, const Vector& angular_velocity)
{
	PhySys::CreateParms parms;
	_itoa(owner, parms.collisionGroup, 24);
	parms.unmoveable = false;
	parms.mass = archetype->mass;
	parms.linearDamping = 0.0f;
	parms.angularDamping.zero();
	parms.system = get_object_database()->get_system()->get_id();
	PhySys::BuildIVP_Real(this, parms);
	PhySys::AddToVelocity(this, velocity);
	PhySys::AddToAngularVelocityOS(this, get_orientation().get_transpose() * angular_velocity);
}

CBeam::CBeam(CObject::Class object_class) : CMunition(object_class), moved(false)
{
}

// A live beam steps along its velocity; the first step keeps the start,
// every step the position before it.
void CBeam::move(float delta)
{
	if (is_alive())
	{
		if (!moved)
		{
			moved = true;
			startPosition = get_position();
		}
		lastPosition = get_position();
		transform.translation += velocity * delta;
	}
}

Vector CBeam::get_velocity() const
{
	return velocity;
}

// A beam has no mass.
float CBeam::get_mass() const
{
	return 0.0f;
}

// No physics: the engine instance answers the object, the collision group is
// the owner's id in base 24, and a beam does not spin.
void CBeam::init_physics(const Vector& velocity, const Vector&)
{
	DALib::Engine->set_user_data(index, reinterpret_cast<intptr_t>(this));
	_itoa(owner, collisionGroup, 24);
	this->velocity = velocity;
}

// From now on it may hit its owner: no collision group.
void CBeam::expire_safe_time()
{
	collisionGroup[0] = '\0';
}
