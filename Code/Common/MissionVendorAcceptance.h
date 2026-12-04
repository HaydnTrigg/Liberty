#pragma once

#ifndef MISSIONVENDORACCEPTANCE_H
#define MISSIONVENDORACCEPTANCE_H

#include "Common.h"
#include "FmtStr.h"

/*
 * MissionVendorAcceptance.h
 *
 * The answer to a player who took a mission from a base's mission vendor:
 * the mission, the base, accepted or not, and a text (sent as
 * FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE).
 */

class COMMON_DEC MissionVendorAcceptance
{
public:
	unsigned long get_key() const
	{
		return mission;
	}

	unsigned long mission = static_cast<unsigned long>(-1);	// the key
	unsigned int base = 0;
	bool accepted = false;
	FmtStr text;
};

#endif // MISSIONVENDORACCEPTANCE_H
