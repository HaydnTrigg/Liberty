#pragma once

#ifndef SHIPGUNSTATS_H
#define SHIPGUNSTATS_H

#include "Common.h"

/*
 * ShipGunStats.h
 *
 * What a ship's guns can do (CShip::get_gun_stats): the number of guns and
 * of missile launchers, the longest ranges, and the mean of the guns'
 * archetype value at +0x94.
 */

struct COMMON_DEC ShipGunStats
{
	ShipGunStats() : guns(0), gunMean(0.0f), gunRange(0.0f), missiles(0), missileRange(0.0f)
	{
	}

	void clear()
	{
		guns = 0;
		gunMean = 0.0f;
		gunRange = 0.0f;
		missiles = 0;
		missileRange = 0.0f;
	}

	int guns;
	float gunMean;
	float gunRange;							// the longest gun range
	int missiles;
	float missileRange;						// the longest missile range
};

#endif // SHIPGUNSTATS_H
