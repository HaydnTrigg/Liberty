#pragma once

#ifndef TRACTORARM_H
#define TRACTORARM_H

#include <x86math/3dMath.h>

#include "BaseWatcher.h"
#include "CLoot.h"
#include "Common.h"

/*
 * TractorArm.h
 *
 * One arm of a tractor beam (CETractor): the loot it pulls in. SetTarget
 * watches the loot and turns the arm on (mode 1), TurnOff clears both. The
 * tractor tells the server about an arm whose loot arrived
 * (INotify::TRACTORED_LOOT_ARRIVED with the arm).
 */

class CETractor;

// Why a tractor did not take a target or let it go.
enum TractorFailureCode : int
{
	TRACTOR_OK = 0,
	TRACTOR_NO_TARGET = 1,					// no loot, or none left in it
	TRACTOR_OUT_OF_RANGE = 2,
	TRACTOR_NO_CARGO_ROOM = 3,
	TRACTOR_NO_BATTERY_ROOM = 4,			// no capacity left for a shield battery
	TRACTOR_NO_REPAIR_KIT_ROOM = 5,
	TRACTOR_NO_AMMO_ROOM = 6,
};

class COMMON_DEC TractorArm
{
public:
	enum Mode : int
	{
		MODE_OFF = 0,
		MODE_REACHING = 1,					// the beam grows towards the loot
		MODE_HOLDING = 2,					// it holds the loot (for ACQUIRE_DELAY, then the loot has arrived)
	};

	TractorArm(CETractor* tractor);
	~TractorArm();

	TractorFailureCode GetErrorCode() const
	{
		return errorCode;
	}

	Mode GetMode() const;

	bool IsOn() const
	{
		return mode != 0;
	}

	CLoot* GetTarget() const
	{
		return target.get();
	}

	Vector GetTipPos() const;
	void SetTarget(CLoot* loot);
	void TurnOff();
	void Update(float delta);

protected:
	static const float ACQUIRE_DELAY;
	static const float GRAB_TOLERANCE_SQUARED;

public:
	CETractor* tractor;
	Mode mode;								// GetMode; IsOn
	Watcher<CLoot> target;
	Vector reach;							// the beam's tip relative to the tractor's source
	float holdTime;							// the time left to hold the loot (from ACQUIRE_DELAY)
	TractorFailureCode errorCode;
};

#endif // TRACTORARM_H
