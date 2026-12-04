#include <Common/CCounterMeasure.h>
#include <Common/CObject.h>

#include "space/CounterMeasure.h"

/*
 * space/CounterMeasure.cpp
 *
 * The countermeasures on the client (space/CounterMeasure.h): their
 * Common.dll object made from the archetype or found by id, the player's own
 * simulated, the others' (multiplayer) carried on between the server's
 * updates.
 */

void CounterMeasure::make_cobject(Archetype::Root* arch)
{
	create_cobject(CObject::CCOUNTERMEASURE_OBJECT, arch);
	CCounterMeasure::cast(CBase::cobject())->open(arch);
}

bool CounterMeasure::find_cobject(const unsigned int& id)
{
	CBase::cobject(CObject::Find(id, CObject::CCOUNTERMEASURE_OBJECT));
	advise(true);
	return CBase::cobject() != nullptr;
}

void CounterMeasure::update(float dt)
{
	Projectile::update(dt);
	update_cobject(dt);
}

void CounterMeasure::update_zone(float dt)
{
	find_zone_once();
}
