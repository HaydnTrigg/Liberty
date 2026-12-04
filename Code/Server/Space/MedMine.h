#pragma once

#ifndef MEDMINE_H
#define MEDMINE_H

#include <x86math/3dMath.h>

#include <Common/PhySys.h>

#include "GameObject.h"

/*
 * MedMine.h
 *
 * The server's object of an asteroid mine of a field: a phantom of the
 * archetype's detect radius around it notes the ships that come in (the
 * PhySys::CObjectCB part); charged and with a ship inside, the mine
 * explodes and recharges. It takes no damage.
 */

namespace Archetype
{
	struct Explosion;
}

namespace SrvAsteroid
{
	class MedMine : public GameObject, public PhySys::CObjectCB
	{
	public:
		MedMine();
		virtual ~MedMine();

		// GameObject
		virtual bool instantiate_cobject(Archetype::Root* archetype);
		virtual bool set_cobject(const unsigned int& id);
		virtual bool update(float delta);

		virtual void process_damage_hit(const DamageHit&, DamageList&)
		{
		}

		virtual void process_munition_impact(const MunitionImpact&, DamageList&)
		{
		}

		virtual void process_explosion_damage(const ExplosionDamageEvent&, DamageList&)
		{
		}

		// PhySys::CObjectCB
		virtual void enter(const CObject* object);
		virtual void leave(const CObject* object);

		// The phantom and the archetype's values (after the star system made
		// the object).
		void init(float radius, unsigned int system);

		void* phantom;						// PhySys::CreatePhantom's
		unsigned int ships;					// the ships in the phantom
		Vector direction;					// towards the last ship that came in
		Archetype::Explosion* explosion;
		float timer;						// the time since the last explosion
		float interval;						// the recharge time
		float scale;						// the offset of the explosion's effect
	};
}

#endif // MEDMINE_H
