#pragma once

#ifndef MEDASTEROID_H
#define MEDASTEROID_H

#include "GameObject.h"

/*
 * MedAsteroid.h
 *
 * The server's object of an asteroid of a field that a ship came near (the
 * star system makes it when Common.dll's field reports the asteroid in
 * range). It takes no damage.
 */

namespace SrvAsteroid
{
	class MedAsteroid : public GameObject
	{
	public:
		// GameObject
		virtual bool instantiate_cobject(Archetype::Root* archetype);
		virtual bool set_cobject(const unsigned int& id);

		virtual void process_damage_hit(const DamageHit&, DamageList&)
		{
		}

		virtual void process_munition_impact(const MunitionImpact&, DamageList&)
		{
		}

		virtual void process_explosion_damage(const ExplosionDamageEvent&, DamageList&)
		{
		}

		virtual void apply_damage_list(DamageList&)
		{
		}
	};
}

#endif // MEDASTEROID_H
