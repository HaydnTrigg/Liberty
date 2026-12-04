#pragma once

#ifndef SRVMINEDROPPER_H
#define SRVMINEDROPPER_H

#include "SrvLauncher.h"

/*
 * SrvMineDropper.h
 *
 * The server side of a mine dropper: each mine of a shot becomes a Mine
 * object of the star system.
 */

struct SrvMineDropper : public SrvLauncher
{
	SrvMineDropper(CEquip* equip, EqObj* owner) : SrvLauncher(equip, owner)
	{
	}

	// SrvLauncher
	virtual bool fire(const Vector& target);
	virtual bool fire_remote(const Vector& target);

	void launch(const Vector& target);
};

#endif // SRVMINEDROPPER_H
