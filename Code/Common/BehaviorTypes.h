#pragma once

#ifndef BEHAVIORTYPES_H
#define BEHAVIORTYPES_H

#include "Common.h"

/*
 * BehaviorTypes.h
 *
 * The AI behaviours (CREATE_BEHAVIOR 0 - 20) by name: the id of a name
 * (-1 when none has it) and the name of an id.
 */

// The ids of the AI behaviours (the names BehaviorTypes knows them by), as
// IBehaviorManager::behaviorID, IObjInspect::get_behavior_id and
// pub::AI::get_behavior_id give them.
enum BehaviorId : int
{
	BEHAVIOR_NONE = -1,
	BEHAVIOR_NULL = 0,					// "NULL"
	BEHAVIOR_BUZZ = 1,
	BEHAVIOR_GOTO = 2,
	BEHAVIOR_TRAIL = 3,
	BEHAVIOR_FLEE = 4,
	BEHAVIOR_EVADE = 5,
	BEHAVIOR_IDLE = 6,
	BEHAVIOR_DOCK = 7,
	BEHAVIOR_LAUNCH = 8,
	BEHAVIOR_INSTANT_TRADE_LANE = 9,
	BEHAVIOR_FORMATION = 10,
	BEHAVIOR_LARGE_SHIP = 11,			// "Large Ship (move)"
	BEHAVIOR_CRUISE = 12,
	BEHAVIOR_STRAFE = 13,
	BEHAVIOR_GUIDE = 14,
	BEHAVIOR_FACE = 15,
	BEHAVIOR_LOOT = 16,
	BEHAVIOR_FOLLOW = 17,
	BEHAVIOR_DRASTIC_EVADE = 18,
	BEHAVIOR_FREE_FLIGHT = 19,
	BEHAVIOR_DELAY = 20,
	BEHAVIOR_COUNT = 21,
};

namespace BehaviorTypes
{
	COMMON_DEC int get_behavior_id(const char* name);
	COMMON_DEC const char* get_behavior_name(int id);
}

#endif // BEHAVIORTYPES_H
