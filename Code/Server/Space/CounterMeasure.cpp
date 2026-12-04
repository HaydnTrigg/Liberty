#include <stdlib.h>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include <Common/Archetype.h>
#include <Common/CCounterMeasure.h>
#include <Common/CGuided.h>
#include <Common/PhySys.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/CounterMeasure.h"

/*
 * CounterMeasure.cpp
 *
 * The server's object of a countermeasure.
 */

namespace
{
	// The most objects a countermeasure looks at.
	const int MAX_MISSILES = 30;
}

unsigned int CounterMeasure::get_object_type() const
{
	return OBJ_COUNTERMEASURE;
}

bool CounterMeasure::instantiate_cobject(Archetype::Root* archetype)
{
	cobj = CObject::Alloc(CObject::CCOUNTERMEASURE_OBJECT);
	archetype->create_instance(cobj);
	DALib::Engine->update_instance(cobj->index, 0, 0.0f);
	cobj->open(archetype);
	advise(true);
	return get_index() != -1;
}

bool CounterMeasure::set_cobject(const unsigned int&)
{
	return false;
}

bool CounterMeasure::update(float delta)
{
	if (!GameObject::update(delta))
	{
		return false;
	}

	CCounterMeasure* counterMeasure = CObjectCast<CCounterMeasure>(cobj);
	counterMeasure->update(delta, CObject::UPDATE_DEFAULT);
	if (!counterMeasure->is_alive())
	{
		object_destroyed(VANISH, 0);
	}
	return !is_dead();
}

void CounterMeasure::start()
{
	// The missiles of other owners within the range turn to the
	// countermeasure, each by the archetype's chance.
	const Archetype::CounterMeasure* archetype = static_cast<const Archetype::CounterMeasure*>(cobj->get_archetype());
	CObject* objects[MAX_MISSILES];
	const int count = PhySys::FindSphereCollisions(starSystem->get_id(), get_position(), archetype->range, objects, MAX_MISSILES);
	for (int i = 0; i < count; i++)
	{
		CGuided* guided = CObjectCast<CGuided>(objects[i]);
		if (guided == nullptr || guided->get_owner() == CObjectCast<CCounterMeasure>(cobj)->get_owner())
		{
			continue;
		}

		GameObject* missile = starSystem->find(guided->get_id());
		if (missile != nullptr)
		{
			const int chance = 100 * rand() / 0x8000;
			if (chance <= archetype->diversionPctg)
			{
				missile->set_target(this, SUBOBJ_ID_NONE, 0);
			}
		}
	}
}

bool CounterMeasure::object_destroyed(DestroyType type, unsigned int killer)
{
	GameObject::object_destroyed(type, killer);

	const Archetype::Root* archetype = cobj->get_archetype();
	if (type == FUSE && !archetype->explosionArch.IsEmpty())
	{
		const Archetype::Explosion* explosion = Archetype::GetExplosion(archetype->explosionArch);
		if (IsDamagingExplosion(explosion))
		{
			ExplosionDamageEvent event;
			event.projectileID = get_id();
			event.attackerID = CObjectCast<CProjectile>(cobj)->get_owner();
			event.cause = DC_EXPLOSION;
			event.position = get_position();
			event.explosion = explosion;
			starSystem->explosion(event);
		}
	}
	return true;
}

void CounterMeasure::process_damage_hit(const DamageHit&, DamageList& damage)
{
	damage.set_destroyed(true);
}

void CounterMeasure::process_munition_impact(const MunitionImpact&, DamageList& damage)
{
	damage.set_destroyed(true);
}
