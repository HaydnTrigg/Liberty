#pragma once

#ifndef MBASES_MBASES_H
#define MBASES_MBASES_H

#include "MissionBases.h"

/*
 * MBases/MBases.h
 *
 * What the parts of the mission bases share beyond MissionBases.h.
 */

// Whether the NPCs of the bases offer missions in this game (single player
// or multiplayer).
inline bool AreMissionOffersOn()
{
	return pub::SinglePlayer() ? g_mission_offers_sp : g_mission_offers_mp;
}

#endif // MBASES_MBASES_H
