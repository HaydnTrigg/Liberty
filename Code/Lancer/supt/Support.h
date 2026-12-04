#pragma once

#ifndef LANCER_SUPT_SUPPORT_H
#define LANCER_SUPT_SUPPORT_H

#include <windows.h>

/*
 * supt/Support.h
 *
 * The game flow's base state (supt/Support.cpp; gf/Gameflow's state object
 * calls it): what is started and shut down with the client, what entering and
 * leaving a base sets up and releases (the location controller, the
 * characters' scripts, the sounds, the script sequences, the fade, the
 * hotspots), and the frame: the time step, the updates of the script
 * sequences and of the room's objects, the room and the interface drawn, and
 * the state to go to.
 */

// What Support_Frame returns besides 0.
enum SupportResult : int
{
	SUPPORT_EXIT = 1,					// never set
	SUPPORT_LAUNCH = 5,					// the player's ship launched (its launch script started)
	SUPPORT_SPACEFLIGHT = 8,			// a script sequence ended in spaceflight
};

// The window is not used.
void Support_Startup(HWND window);

void Support_Shutdown();

// The base entered, at a location (0: the base's start room). skip_arrival:
// no landing script and no arrival text (the player did not land).
bool Support_EnterBase(unsigned int base, unsigned int location, bool skip_arrival);

// A script sequence ended in spaceflight: the screen black, the next frame
// returns SUPPORT_SPACEFLIGHT (gf/ScriptSequence).
void Support_EndInSpaceflight();

void Support_LeaveBase();

// No time passes for the next two frames (gf/ScriptSequence: a script
// started or ended).
void Support_FreezeTime();

// The next frame returns SUPPORT_LAUNCH (ShipObject::launch).
void Support_LaunchShip();

// Updated and drawn; the state to go to (0: stay; SupportResult).
int Support_Frame();

// The letterbox's pane set again (the arguments are not used).
void Support_RefreshView(int width, int height);

// The duration (ms) of the last script loaded (gf/ScriptSequence sets it;
// Support_EnterBase shows the arrival text after the landing's).
extern unsigned int scriptDuration;

// A point of the screen from a mouse message's lParam (gf/Gameflow's mouse
// handlers pass it to supt/SupportHandler).
struct MousePoint : public POINT
{
	MousePoint()
	{
		x = 0;
		y = 0;
	}

	void set(LPARAM lparam);
};

#endif // LANCER_SUPT_SUPPORT_H
