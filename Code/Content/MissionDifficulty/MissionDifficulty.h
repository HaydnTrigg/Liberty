#pragma once

#ifndef MISSIONDIFFICULTY_MISSIONDIFFICULTY_H
#define MISSIONDIFFICULTY_MISSIONDIFFICULTY_H

#include "ContentInternal.h"

/*
 * MissionDifficulty.h
 *
 * What the files of the MissionDifficulty folder share: the difficulty of the
 * random missions (Difficulty.cpp), the mission board's description of a
 * random mission (MissionBoard.cpp) and the random missions themselves
 * (RandomMission.cpp).
 */

// What GetMissionDifficulty returns when no difficulty of the range fits; a
// new RandomMissionInfo has it, too.
const float NO_DIFFICULTY = 0.0f;

#endif // MISSIONDIFFICULTY_MISSIONDIFFICULTY_H
