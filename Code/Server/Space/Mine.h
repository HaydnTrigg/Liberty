#pragma once

#ifndef MINE_H
#define MINE_H

#include <Common/PhySys.h>

#include "Projectile.h"

/*
 * Mine.h
 *
 * The server's object of a mine. Its phantom tells it about the objects that
 * come near (the PhySys::CObjectCB part). A mine with a seeker distance
 * accelerates towards the closest ship in the phantom (the
 * PhySys::Controller part) and explodes within its detonation distance; one
 * without explodes when something that is not its owner's touches the
 * phantom.
 */

namespace Archetype
{
	struct Mine;
}

struct Mine : public Projectile, public PhySys::Controller, public PhySys::CObjectCB
{
	Mine();
	virtual ~Mine();

	// GameObject
	virtual unsigned int get_object_type() const;
	virtual bool object_destroyed(DestroyType type, unsigned int killer);
	virtual bool instantiate_cobject(Archetype::Root* archetype);
	virtual bool set_cobject(const unsigned int& id);
	virtual bool update(float delta);

	// Any hit destroys it.
	virtual void process_damage_hit(const DamageHit& hit, DamageList& damage);
	virtual void process_munition_impact(const MunitionImpact& impact, DamageList& damage);

	// PhySys::Controller: the seeking mine's drive.
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

	// PhySys::CObjectCB: the phantom.
	virtual void enter(const CObject* object);
	virtual void leave(const CObject* object);

	// After the star system connected the mine: the drive and the phantom.
	void start();

	const Archetype::Mine* mine_arch() const;

	void* phantom;							// PhySys::CreatePhantom's
	int intruders;							// the objects in the phantom (seeking mines)
	bool seeking;							// a ship is in the phantom: the drive pushes the mine
	Vector target;							// the closest ship's position
	float timer;
	bool triggered;							// something came near a mine without a seeker
	unsigned int killer;					// what it was
};

#endif // MINE_H
