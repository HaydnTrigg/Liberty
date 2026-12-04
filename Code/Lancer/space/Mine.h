#pragma once

#ifndef LANCER_SPACE_MINE_H
#define LANCER_SPACE_MINE_H

#include <x86math/3dMath.h>

#include "space/Projectile.h"

/*
 * space/Mine.h
 *
 * The mines on the client (Common.dll's CMine; made for the server's
 * CREATEMINE). Only bullets hit a mine.
 */

struct Mine : public Projectile
{
	Mine() : Projectile(OBJDB_MINE)
	{
	}

	Vector get_velocity() const override;
	void make_cobject(Archetype::Root* arch) override;
	bool find_cobject(const unsigned int& id) override;
	void update(float dt) override;
	void hit_by_munition(const CollisionInfo& info, unsigned short subObj, GameObject* munition) override;

	// The zone looked up once.
	void update_zone(float dt) override;
};

#endif // LANCER_SPACE_MINE_H
