#pragma once

#ifndef GUIDED_H
#define GUIDED_H

#include <Common/PhySys.h>

#include "Projectile.h"

/*
 * Guided.h
 *
 * The server's object of a guided missile. A seeking missile steers towards
 * its target while its seeker sees it (update, steer), its motor pushes it
 * (the PhySys::Controller part) and its phantom sets it off when something
 * that is not its owner's touches it (the PhySys::CObjectCB part).
 */

struct Guided : public Munition, public PhySys::Controller, public PhySys::CObjectCB
{
	Guided();
	virtual ~Guided();

	// IObjAffect: the lock of the player or the AI that fired it.
	virtual int set_target(IObjRW* target, unsigned short sub_obj, int client);

	// GameObject
	virtual unsigned int get_object_type() const;
	virtual bool object_destroyed(DestroyType type, unsigned int killer);
	virtual bool instantiate_cobject(Archetype::Root* archetype);
	virtual bool set_cobject(const unsigned int& id);
	virtual bool update(float delta);
	virtual void process_damage_hit(const DamageHit& hit, DamageList& damage);
	virtual void process_munition_impact(const MunitionImpact& impact, DamageList& damage);
	virtual void process_collision(const ObjCollision& collision);

	// PhySys::Controller: the motor.
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

	// PhySys::CObjectCB: the phantom (what leaves it does not matter).
	virtual void enter(const CObject* object);

	virtual void leave(const CObject*)
	{
	}

	// After the star system connected the missile: the motor and the
	// phantom.
	void start();

	// Turns the missile towards where the target goes.
	void steer(const Vector& position, const Vector& velocity);

	// The target's position (its sub-target's centre if it has one) and
	// velocity.
	void get_target_position(Vector& position);
	void get_target_velocity(Vector& velocity);

	void* phantom;							// PhySys::CreatePhantom's
	bool triggered;							// something that is not the owner's came into the phantom
	unsigned int killer;					// what it was
};

#endif // GUIDED_H
