#pragma once

#ifndef SRVCOUNTERMEASUREDROPPER_H
#define SRVCOUNTERMEASUREDROPPER_H

#include "SrvLauncher.h"

/*
 * SrvCounterMeasureDropper.h
 *
 * The server side of a countermeasure dropper: each countermeasure of a shot
 * becomes a CounterMeasure object of the star system. The dropper of an AI
 * ship fires on its own when it asks to (COUNTERMEASURE_AUTOFIRE).
 */

struct SrvCounterMeasureDropper : public SrvLauncher
{
	SrvCounterMeasureDropper(CEquip* equip, EqObj* owner) : SrvLauncher(equip, owner)
	{
	}

	// INotify
	virtual void notify(Event event, void* data);

	// SrvLauncher
	virtual bool fire(const Vector& target);
	virtual bool fire_remote(const Vector& target);

	void launch(const Vector& target);
};

#endif // SRVCOUNTERMEASUREDROPPER_H
