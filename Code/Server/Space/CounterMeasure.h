#pragma once

#ifndef COUNTERMEASURE_H
#define COUNTERMEASURE_H

#include "Projectile.h"

/*
 * CounterMeasure.h
 *
 * The server's object of a dropped countermeasure: it diverts the guided
 * missiles of other owners near it to itself (start), lives for its
 * lifetime and explodes when a fuse or a hit kills it.
 */

struct CounterMeasure : public Projectile
{
	// GameObject
	virtual unsigned int get_object_type() const;
	virtual bool object_destroyed(DestroyType type, unsigned int killer);
	virtual bool instantiate_cobject(Archetype::Root* archetype);
	virtual bool set_cobject(const unsigned int& id);
	virtual bool update(float delta);

	// Any hit destroys it.
	virtual void process_damage_hit(const DamageHit& hit, DamageList& damage);
	virtual void process_munition_impact(const MunitionImpact& impact, DamageList& damage);

	// After the star system connected it: the missiles in range may turn to it.
	void start();
};

#endif // COUNTERMEASURE_H
