#pragma once

#ifndef SRVREPAIRDROID_H
#define SRVREPAIRDROID_H

#include <Common/Common.h>

#include "ServerEquip.h"

/*
 * SrvRepairDroid.h
 *
 * The server side of a repair droid (nanobots): while it is active it
 * repairs the most damaged attached equipment or collision group every two
 * seconds, at its archetype's rate, using up its own hit points.
 */

struct SrvRepairDroid : public ServerEquip
{
	SrvRepairDroid(CEquip* equip, EqObj* owner) : ServerEquip(equip, owner), timer(0.0f), target(SUBOBJ_ID_NONE)
	{
	}

	// ServerEquip
	virtual bool update(float delta);

	// The part with the lowest relative health below 1 (SUBOBJ_ID_NONE: none).
	unsigned short find_target() const;

	float timer;							// the time since the last repair
	unsigned short target;					// the part being repaired
};

#endif // SRVREPAIRDROID_H
