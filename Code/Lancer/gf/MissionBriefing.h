#pragma once

#ifndef LANCER_GF_MISSIONBRIEFING_H
#define LANCER_GF_MISSIONBRIEFING_H

/*
 * gf/MissionBriefing.h
 *
 * The mission briefing (gf/MissionBriefing.cpp): the game flow's state
 * between a mission's start and the flight. Once the mission's objectives
 * are there it opens the neural net's navigation map on the briefing; when
 * the map says the briefing is done, the flight follows.
 */

struct IEnvironment;

IEnvironment* MissionBriefing_Get();

// True while the briefing opens the navigation map (the map is the
// briefing's).
bool MissionBriefing_IsOpeningMap();

// (nn/NN_NavMap) The briefing is done.
void MissionBriefing_SetDone();

// The base the player is in.
void MissionBriefing_SetBase(unsigned int base);

#endif // LANCER_GF_MISSIONBRIEFING_H
