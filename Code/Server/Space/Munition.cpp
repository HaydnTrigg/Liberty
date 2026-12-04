#include <math.h>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include <Common/Archetype.h>
#include <Common/CBeam.h>
#include <Common/CEqObj.h>
#include <Common/CGuided.h>
#include <Common/PhySys.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/Guided.h"
#include "Space/Projectile.h"

/*
 * Munition.cpp
 *
 * The server's objects of missiles (Guided) and gun shots (Bullet).
 */

namespace
{
	// How fast a missile turns towards its target's relative motion.
	const float GUIDED_TURN_RATE = 3.0f;

	const Archetype::Munition* MunitionArch(const CObject* object)
	{
		return static_cast<const Archetype::Munition*>(object->get_archetype());
	}

	// The motor burns from its delay for its lifetime.
	bool MotorOn(const CGuided* guided)
	{
		const Archetype::MotorData* motor = guided->get_motor_arch();
		return motor != nullptr && guided->age >= motor->delay && motor->lifetime + motor->delay >= guided->age;
	}
}

//-----------------------------------------------------------------------------
// Guided
//-----------------------------------------------------------------------------

Guided::Guided() : phantom(nullptr), triggered(false), killer(0)
{
}

Guided::~Guided()
{
	kill();
	PhySys::DestroyPhantom(phantom);
	phantom = nullptr;
}

unsigned int Guided::get_object_type() const
{
	return OBJ_GUIDED;
}

bool Guided::instantiate_cobject(Archetype::Root* archetype)
{
	cobj = CObject::Alloc(CObject::CGUIDED_OBJECT);
	archetype->create_instance(cobj);
	DALib::Engine->update_instance(cobj->index, 0, 0.0f);
	cobj->open(archetype);
	advise(true);
	return get_index() != -1;
}

bool Guided::set_cobject(const unsigned int& id)
{
	cobj = CObject::Find(id, CObject::CGUIDED_OBJECT);
	advise(true);
	return cobj != nullptr;
}

void Guided::get_target_position(Vector& position)
{
	const CGuided* guided = CObjectCast<CGuided>(cobj);
	IObjRW* target = guided->get_target();
	if (target != nullptr)
	{
		CEqObj* eqobj = CObjectCast<CEqObj>(const_cast<CObject*>(target->cobject()));
		if (eqobj == nullptr || guided->get_sub_target() == SUBOBJ_ID_NONE ||
			!eqobj->get_sub_obj_center_of_mass(guided->get_sub_target(), position))
		{
			position = target->get_center_of_mass();
		}
	}
}

void Guided::get_target_velocity(Vector& velocity)
{
	const CGuided* guided = CObjectCast<CGuided>(cobj);
	IObjRW* target = guided->get_target();
	if (target != nullptr)
	{
		CEqObj* eqobj = CObjectCast<CEqObj>(const_cast<CObject*>(target->cobject()));
		if (eqobj == nullptr || guided->get_sub_target() == SUBOBJ_ID_NONE ||
			!eqobj->get_sub_obj_velocity(guided->get_sub_target(), velocity))
		{
			velocity = target->get_velocity();
		}
	}
}

bool Guided::update(float delta)
{
	if (!GameObject::update(delta))
	{
		return false;
	}

	CGuided* guided = CObjectCast<CGuided>(cobj);
	guided->update(delta, CObject::UPDATE_DEFAULT);
	if (!guided->is_alive())
	{
		object_destroyed(FUSE, 0);
		return !is_dead();
	}

	// The phantom is on from the first update; what touched it sets the
	// missile off.
	if (!PhySys::GetCollisionStatePhantom(phantom))
	{
		PhySys::SetCollisionStatePhantom(phantom, true);
	}
	else if (triggered)
	{
		object_destroyed(FUSE, killer);
	}

	wakeup();

	// A missile that locks on steers while its seeker sees the target, and
	// loses the target when it does not.
	if (MunitionArch(cobj)->seeker == Archetype::Munition::SeekerType::Lock && guided->get_target() != nullptr)
	{
		Vector position;
		get_target_position(position);
		if (guided->seeker_can_see(position))
		{
			Vector velocity;
			get_target_velocity(velocity);
			steer(position, velocity);
		}
		else
		{
			set_target(nullptr, SUBOBJ_ID_NONE, 0);
		}
	}
	return !is_dead();
}

void Guided::process_damage_hit(const DamageHit&, DamageList& damage)
{
	damage.set_destroyed(true);
}

void Guided::process_munition_impact(const MunitionImpact& impact, DamageList& damage)
{
	// Another missile destroys it; a bullet does its hull damage.
	if (impact.munition->seeker != Archetype::Munition::SeekerType::None)
	{
		damage.set_destroyed(true);
	}
	else
	{
		GameObject::process_munition_impact(impact, damage);
	}
}

void Guided::process_collision(const ObjCollision& collision)
{
	// A missile's hit on what is not a player's is the server's to report
	// (the clients report their own).
	if (collision.other->get_id() == 0 || collision.other->csimple()->GetOwnerPlayer() != 0)
	{
		return;
	}

	SSPMunitionCollisionInfo info;
	info.unknown00 = cobj->get_archetype()->get_id();
	info.unknown04 = CObjectCast<CGuided>(cobj)->get_owner();
	info.unknown08 = collision.other->get_id();
	info.unknown0C = collision.otherSubObj;
	starSystem->munition_collision(info);
}

void Guided::start()
{
	PhySys::Controller::Register(this, cobj);

	const float detonationDistSq = MunitionArch(cobj)->detonationDist;
	if (detonationDistSq > 0.0f)
	{
		// The phantom of the detonation distance, in the missile's own
		// collision group. (The group's name is copied; the original handed it
		// to sprintf as the format.)
		PhySys::PhantomParms parms;
		parms.system = starSystem->get_id();
		CopyTruncated(parms.collisionGroup, sizeof(parms.collisionGroup), PhySys::GetCollisionGroup(cobj));
		parms.position = get_position();
		parms.callback = this;
		parms.fullCollision = true;
		PhySys::CreatePhantom(parms, sqrtf(detonationDistSq), phantom);
		PhySys::AttachPhantom(cobj, phantom);
	}
}

bool Guided::object_destroyed(DestroyType type, unsigned int killer_id)
{
	GameObject::object_destroyed(type, killer_id);

	// A missile set off by a countermeasure does not explode.
	const Archetype::Root* archetype = cobj->get_archetype();
	if (type == FUSE && starSystem->find(killer_id, OBJ_COUNTERMEASURE) == nullptr && !archetype->explosionArch.IsEmpty())
	{
		const Archetype::Explosion* explosion = Archetype::GetExplosion(archetype->explosionArch);
		if (IsDamagingExplosion(explosion))
		{
			ExplosionDamageEvent event;
			event.projectileID = get_id();
			event.attackerID = CObjectCast<CGuided>(cobj)->get_owner();
			event.cause = MunitionArch(cobj)->cruiseDisruptor ? DC_CRUISE_DISRUPTOR : DC_MISSILE;
			event.position = get_position();
			event.explosion = explosion;
			starSystem->explosion(event);
		}
	}
	return true;
}

void Guided::steer(const Vector& position, const Vector& velocity)
{
	// Turns the missile towards where the target is going, at most at the
	// archetype's angular velocity.
	const Vector offset = position - get_position();
	const Vector relative = velocity - get_velocity();
	if (dot_product(relative, offset) < 0.0f)
	{
		const Vector axis = cross_product(offset, relative);
		const float distanceSq = offset.magnitude_squared();
		if (distanceSq >= 0.0001f)
		{
			Vector rate = axis * static_cast<float>(1.0 / distanceSq) * GUIDED_TURN_RATE;
			const float maxRate = MunitionArch(cobj)->maxAngularVelocity;
			if (rate.magnitude() > maxRate)
			{
				rate.normalize();
				rate = rate * maxRate;
			}

			const Vector spin = -PhySys::GetAngularVelocityOS(cobj);
			const Matrix rotation = cobj->get_orientation().get_transpose();
			PhySys::AddToAngularVelocityOS(cobj, spin + rotation * rate);
		}
	}

	// The sideways part of the velocity is taken out: it all goes along the
	// missile.
	const Vector current = get_velocity();
	const Vector forward = -get_orientation().get_k();
	if (dot_product(forward, current) > 0.0)
	{
		const float speed = sqrtf(current.magnitude_squared());
		const Vector k = get_orientation().get_k();
		PhySys::AddToVelocity(cobj, -k * speed + -current);
	}
}

void Guided::enter(const CObject* object)
{
	// Anything that is not the owner's, or the owner's once the owner is no
	// longer safe, sets the missile off at its next update.
	CSimple* root = CObjectCast<CSimple>(GetRoot(object));
	const unsigned int id = root != nullptr ? root->get_id() : 0;
	CGuided* guided = CObjectCast<CGuided>(cobj);
	if (id == 0 || id != guided->get_owner() || !guided->is_owner_safe())
	{
		triggered = true;
		killer = id;
	}
}

void Guided::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	// The motor pushes the missile forward while it burns.
	CGuided* guided = CObjectCast<CGuided>(cobj);
	if (MotorOn(guided))
	{
		const Archetype::MotorData* motor = guided->get_motor_arch();
		push(get_orientation().get_k(), -(get_mass() * motor->accel * event->delta_time));
	}
}

int Guided::set_target(IObjRW* target, unsigned short sub_obj, int client)
{
	if (client == -1)
	{
		client = 0;
	}

	CGuided* guided = CObjectCast<CGuided>(cobj);
	if (guided->munitionarch()->seeker == Archetype::Munition::SeekerType::None)
	{
		return -3;
	}

	bool changed = false;
	if (!SinglePlayer() || client == 0)
	{
		if (guided->get_target() != target || guided->get_sub_target() != sub_obj)
		{
			changed = true;
			guided->target = target;
			guided->subTarget = sub_obj;
		}
	}

	if (client != 0 || changed)
	{
		starSystem->set_gun_target(get_id(), SUBOBJ_ID_NONE, target, sub_obj, client);
	}
	return 0;
}

//-----------------------------------------------------------------------------
// Bullet
//-----------------------------------------------------------------------------

unsigned int Bullet::get_object_type() const
{
	return OBJ_BULLET;
}

bool Bullet::instantiate_cobject(Archetype::Root* archetype)
{
	cobj = CObject::Alloc(CObject::CBEAM_OBJECT);
	archetype->create_instance(cobj);
	DALib::Engine->update_instance(cobj->index, 0, 0.0f);
	cobj->open(archetype);
	advise(true);
	return get_index() != -1;
}

bool Bullet::set_cobject(const unsigned int&)
{
	return false;
}

bool Bullet::update(float delta)
{
	if (!GameObject::update(delta))
	{
		return false;
	}

	CBeam* beam = CObjectCast<CBeam>(cobj);
	beam->update(delta, CObject::UPDATE_DEFAULT);
	if (!beam->is_alive())
	{
		object_destroyed(VANISH, 0);
	}
	return !is_dead();
}

void Bullet::process_collision(const ObjCollision& collision)
{
	SSPMunitionCollisionInfo info;
	info.unknown00 = cobj->get_archetype()->get_id();
	info.unknown04 = CObjectCast<CBeam>(cobj)->get_owner();
	info.unknown08 = collision.other->get_id();
	info.unknown0C = collision.otherSubObj;
	starSystem->munition_collision(info);
	object_destroyed(FUSE, collision.other->get_id());
}
