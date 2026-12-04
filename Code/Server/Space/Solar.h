#pragma once

#ifndef SOLAR_H
#define SOLAR_H

#include "EqObj.h"

/*
 * Solar.h
 *
 * The server's object of a solar: a station, planet, jump gate, ... An
 * indestructible solar only tells the controllers and its AI that it was
 * hit; its shields still take the energy damage.
 */

struct CSolar;

struct Solar : public EqObj
{
	Solar();
	virtual ~Solar();

	// GameObject
	virtual bool object_destroyed(DestroyType type, unsigned int killer);
	virtual bool instantiate_cobject(Archetype::Root* archetype);
	virtual bool set_cobject(const unsigned int& id);
	virtual bool update(float delta);
	virtual void process_damage_hit(const DamageHit& hit, DamageList& damage);
	virtual void process_munition_impact(const MunitionImpact& impact, DamageList& damage);

	// EqObj
	virtual void process_explosion_damage_hull(const ExplosionDamageEvent& explosion, DamageList& damage);

	// Takes an existing CSolar as its object (single player: the client made
	// it); false if there is none.
	bool attach_cobject(CSolar* solar);

	// Where a ship that comes through this jump gate, hole or airlock appears:
	// at a gate or hole 500 m out at a random angle and 350 m down, at an
	// airlock turned around.
	void get_arrival_point(GameObject* ship, Vector& position, Matrix& orientation);
};

#endif // SOLAR_H
