#pragma once

#ifndef LANCER_SPACE_COUNTERMEASURE_H
#define LANCER_SPACE_COUNTERMEASURE_H

#include "space/Projectile.h"

/*
 * space/CounterMeasure.h
 *
 * The countermeasures on the client (Common.dll's CCounterMeasure; made for
 * the server's CREATECOUNTER). Nothing hits a countermeasure.
 */

struct CounterMeasure : public Projectile
{
	CounterMeasure() : Projectile(OBJDB_COUNTERMEASURE)
	{
	}

	void make_cobject(Archetype::Root* arch) override;
	bool find_cobject(const unsigned int& id) override;
	void update(float dt) override;

	void hit_by_munition(const CollisionInfo& info, unsigned short subObj, GameObject* munition) override
	{
	}

	// The zone looked up once.
	void update_zone(float dt) override;
};

#endif // LANCER_SPACE_COUNTERMEASURE_H
