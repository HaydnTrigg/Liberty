#pragma once

#ifndef LANCER_GF_ENVIRONMENT_H
#define LANCER_GF_ENVIRONMENT_H

#include <Core/typedefs.h>

/*
 * gf/Environment.h
 *
 * The states of the game flow (main.cpp's environments): the intro and its
 * menus (Interface/Intro.cpp), the base (gf/Gameflow.cpp), the mission
 * briefing (gf/MissionBriefing.cpp) and space (space/space.cpp). main.cpp
 * keeps the current one, gives it the frames and switches to the state its
 * update returns; the window's input goes to it through IInputEvent.
 *
 * The slots whose meaning none of the four implementations shows are
 * unknownXX (the offset of the slot).
 */

// What a game flow state gets of the window's input (true: taken).
struct IInputEvent
{
	virtual bool key_message(U32 window, U32 message, U32 wParam, U32 lParam) = 0;
	virtual bool unknown04(U32 window, U32 message, U32 wParam) = 0;
	virtual bool mouse_move(U32 window, U32 wParam, U32 lParam) = 0;
	virtual bool mouse_button(U32 window, U32 message, U32 wParam, U32 lParam) = 0;
	// (space: the mouse wheel)
	virtual bool mouse_wheel(U32 window, U32 wParam, U32 lParam) = 0;
	virtual void mouse_leave() = 0;
	virtual void unknown18(U32 unknown) = 0;
	// Which state it is: 0 space, 1 the base, 2 the intro, 3 the briefing.
	virtual int get_type() = 0;
};

// A state of the game flow.
struct IEnvironment : public IInputEvent
{
	virtual void init() = 0;
	virtual void shutdown() = 0;
	virtual void unknown28() = 0;
	// The screen's size changed (RenderMgr).
	virtual void refresh_view(U32 width, U32 height) = 0;
	// The state entered (false: it could not be).
	virtual bool enter(bool skip_arrival) = 0;
	virtual void leave() = 0;
	// A frame: the state to go to (0: stay).
	virtual int update(float dt) = 0;
};

#endif // LANCER_GF_ENVIRONMENT_H
