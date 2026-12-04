#pragma once

#ifndef PROJECTILE_H
#define PROJECTILE_H

#include "GameObject.h"

/*
 * Projectile.h
 *
 * The server's objects of what launchers fire: Projectile (mines,
 * countermeasures) and Munition (missiles, bullets) add nothing to
 * GameObject; Bullet is the shot of a gun on a multiplayer server (the
 * clients simulate their own copies from the fire message). The others have
 * headers of their own: Guided.h, Mine.h, CounterMeasure.h.
 */

struct Projectile : public GameObject
{
};

struct Munition : public Projectile
{
};

struct Bullet : public Munition
{
	// GameObject
	virtual unsigned int get_object_type() const;
	virtual bool instantiate_cobject(Archetype::Root* archetype);
	virtual bool set_cobject(const unsigned int& id);
	virtual bool update(float delta);

	// A bullet takes no damage.
	virtual void process_damage_hit(const DamageHit&, DamageList&)
	{
	}

	virtual void process_munition_impact(const MunitionImpact&, DamageList&)
	{
	}

	virtual void process_explosion_damage(const ExplosionDamageEvent&, DamageList&)
	{
	}

	// What it hits is told to the star system as a munition hit, and the
	// bullet is gone.
	virtual void process_collision(const ObjCollision& collision);
};

#endif // PROJECTILE_H
