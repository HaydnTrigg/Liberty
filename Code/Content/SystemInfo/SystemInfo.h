#pragma once

#ifndef SYSTEMINFO_SYSTEMINFO_H
#define SYSTEMINFO_SYSTEMINFO_H

#include <map>

#include "ContentInternal.h"

/*
 * SystemInfo.h
 *
 * What the parts of SystemInfo share and nobody else uses: the encounters of
 * a system file while its zones are read, and a trade lane ring as the system
 * file describes it. SystemInfo itself is declared in NpcClasses.h.
 */

// The encounters of a system file by the id of their nickname, while
// SystemInfo::load reads the zones of the file (SystemInfo::encounter_params). The
// encounters are deleted with it.
struct SystemEncounters
{
	SystemEncounters()
	{
	}

	SystemEncounters(const SystemEncounters&) = delete;
	SystemEncounters& operator=(const SystemEncounters&) = delete;

	~SystemEncounters()
	{
		for (std::map<unsigned int, Encounter*>::iterator it = encounters.begin(); it != encounters.end(); ++it)
		{
			delete it->second;
		}
	}

	// A copy of the encounter of an id (it must be known).
	Encounter get(const unsigned int& id)
	{
		return *encounters.find(id)->second;
	}

	std::map<unsigned int, Encounter*> encounters;
};

// A trade lane ring of the system file ("Object" blocks with the archetype
// Trade_Lane_Ring): SystemInfo::load collects them by id and
// build_trade_lanes chains them into lanes. A ring whose prev_ring /
// next_ring is no id is the end of its lane.
struct TradeLaneRingInfo
{
	TradeLaneRingInfo() : ring(0), prev_ring(0), next_ring(0), reputation(static_cast<unsigned int>(-1))
	{
	}

	unsigned int ring;					// the ring's space object
	Vector position;
	Transform transform;
	unsigned int prev_ring;				// "prev_ring"
	unsigned int next_ring;				// "next_ring"
	unsigned int reputation;			// "reputation": a reputation group
};

#endif // SYSTEMINFO_SYSTEMINFO_H
