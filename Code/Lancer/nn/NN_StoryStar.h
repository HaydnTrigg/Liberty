#pragma once

#ifndef LANCER_NN_NN_STORYSTAR_H
#define LANCER_NN_NN_STORYSTAR_H

#include <Common/FmtStr.h>

/*
 * nn/NN_StoryStar.h
 *
 * The story star: the neural net's mission log and the mission messages.
 * A message comes with its kind (0 - 10); depending on it the message is
 * logged, queued for the objective window (a small window that shows one
 * objective at a time once nothing else holds the screen) or both, and 10
 * cuts the log. The mission log is kept on the server in single player and
 * sent back with SET_MISSION_LOG.
 */

struct MissionLogData;
class MissionObjectiveWindow;

// The open objective window (nullptr: none).
extern MissionObjectiveWindow* missionObjectiveWindow;

// The kinds of mission message: the server's (pub::Player::DisplayMissionMessage,
// MissionMessageType of Server/pub.h, which the client cannot include) and the
// client's own lost ship.
enum StoryMessageKind : unsigned int
{
	STORY_MESSAGE_FAILED			= 0,	// the result (string 1: "Failure"); the story's neural net opens
	STORY_MESSAGE_SUCCEEDED			= 1,	// the result (string 1: "Success")
	STORY_MESSAGE_FAILURE			= 2,	// the objectives forgotten; the message
	STORY_MESSAGE_SUCCESS			= 3,	// the objectives forgotten; the message and "Success"
	STORY_MESSAGE_SHIP_LOST			= 5,	// logged; the story's neural net opens
	STORY_MESSAGE_OBJECTIVE			= 7,	// queued for the objective window
	STORY_MESSAGE_HISTORY			= 8,	// logged
	STORY_MESSAGE_OBJECTIVE_HISTORY	= 9,	// both
	STORY_MESSAGE_START				= 10	// a mission starts: the log cut to its personal entries
};

// A mission message by its kind (StoryMessageKind; IClient's
// SET_MISSION_MESSAGE, the exit dialog's lost ship).
void StoryStar_SetMissionMessage(const FmtStr& message, unsigned int kind);

// The mission log the server sent (SET_MISSION_LOG): the log replaced by its
// texts.
void StoryStar_SetMissionLog(const MissionLogData& log);

// The changed objectives shown (the window and the queue reset first when an
// objective has its bit 7).
void StoryStar_ShowChangedObjectives();

// Every frame (the main buttons): the next objective shown in the objective
// window - with the new rank first when one is pending - once nothing holds
// the screen.
void StoryStar_ShowNextObjective();

// The queued objectives forgotten (unless they are kept over a respawn), the
// objective window closed.
void StoryStar_ClearObjectives();

// The last objective (the one kept back, string 0x549C) queued again: once,
// not while an objective window is open.
void StoryStar_RequeueLastObjective();
// That objective forgotten (a base entered).
void StoryStar_ForgetLastObjective();

// The rank the player reached (MISCOBJUPDATE_3 in single player; 0: none):
// announced in the next objective window.
void StoryStar_SetNewRank(unsigned int rank);

#endif // LANCER_NN_NN_STORYSTAR_H
