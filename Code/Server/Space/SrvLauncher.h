#pragma once

#ifndef SRVLAUNCHER_H
#define SRVLAUNCHER_H

#include "ServerEquip.h"

/*
 * SrvLauncher.h
 *
 * The server side of a launcher (gun, mine dropper, countermeasure dropper):
 * fire launches the projectiles of a shot of the server's own objects,
 * fire_remote those of a shot a client reported (the client fired already).
 */

class Vector;

struct SrvLauncher : public ServerEquip
{
	SrvLauncher(CEquip* equip, EqObj* owner) : ServerEquip(equip, owner), shots(0), lastDamage(0.0)
	{
	}

	// A shot at a target; false if the launcher could not fire.
	virtual bool fire(const Vector& target) = 0;

	// A shot straight ahead of the barrels (no target, or a projectile that
	// keeps to the gun's direction).
	virtual bool fire_forward(unsigned int client);

	// A shot a client fired.
	virtual bool fire_remote(const Vector& target) = 0;

	// Whether a client's shot may be launched: on a multiplayer server the
	// launcher must have the ammunition (it is used up; a player's cargo loses
	// it).
	bool can_fire_remote(const Vector& target);

	int shots;
	double lastDamage;						// Timing::read() when it was last damaged and lived
};

#endif // SRVLAUNCHER_H
