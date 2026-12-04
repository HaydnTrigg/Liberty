#pragma once

#ifndef SRVGUN_H
#define SRVGUN_H

#include "SrvLauncher.h"

/*
 * SrvGun.h
 *
 * The server side of a gun: a missile becomes a Guided object of the star
 * system; the bullets of a multiplayer server become Bullet objects, the
 * clients simulate them from the fire message.
 */

struct SrvGun : public SrvLauncher
{
	SrvGun(CEquip* equip, EqObj* owner) : SrvLauncher(equip, owner)
	{
	}

	// SrvLauncher
	virtual bool fire(const Vector& target);
	virtual bool fire_forward(unsigned int client);
	virtual bool fire_remote(const Vector& target);

	void launch_projectiles(const Vector& target);
	void launch_munitions(const Vector& target);
};

#endif // SRVGUN_H
