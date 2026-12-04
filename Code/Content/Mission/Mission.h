#pragma once

#ifndef CONTENT_MISSION_MISSION_H
#define CONTENT_MISSION_MISSION_H

#include <Common/Common.h>
#include <Common/TString.h>

#include "MissionClasses.h"

/*
 * Mission/Mission.h
 *
 * What the files of Mission\ share and nobody else uses: the ids and names
 * of the mission's own labels, the objective states the nav path sends, and
 * the conversions between the two kinds of directive list (an [ObjList]
 * section is read into a RefList, the NPC ships take a DirectiveList).
 */

// The [ObjList] nickname of directives a ship of the mission kept when the
// game was saved ([MsnShipSave] "init_objectives").
inline const unsigned int ID_LOCAL_OBJECTIVE = CreateID("LOCAL_OBJECTIVE");

// The label of the ships of the mission's random encounters.
inline const unsigned int ID_MISSION_RANDOM_ENCOUNTER = CreateID("Mission_Random_Encounter");

// The objective states of a nav path (MissionNavPath): the objective
// the player flies to, the ones after it, and the first one of a new path
// and of the arrival.
const int NAV_STATE_CURRENT = 10;
const int NAV_STATE_NEXT = 9;
const int NAV_STATE_NEW_PATH = 58;
const int NAV_STATE_ARRIVED = 26;
const int NAV_STATE_FIRST = 8;

// The directives of an [ObjList] as the list an NPC ship takes, and back
// (both hold a reference to every directive).
inline DirectiveList ToDirectiveList(const RefList& list)
{
	DirectiveList directives;
	for (RefCounted* item : list.items)
	{
		directives.add(static_cast<NpcDirective*>(item));
	}
	return directives;
}

inline void AssignDirectives(RefList& list, const DirectiveList& directives)
{
	list.release_all();
	for (NpcDirective* directive : directives)
	{
		list.add(directive);
	}
}

#endif // CONTENT_MISSION_MISSION_H
