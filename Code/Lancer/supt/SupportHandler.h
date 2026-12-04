#pragma once

#ifndef LANCER_SUPT_SUPPORTHANDLER_H
#define LANCER_SUPT_SUPPORTHANDLER_H

#include <windows.h>

/*
 * supt/SupportHandler.h
 *
 * The mouse's way to the hotspots of the bases (supt/SupportHandler.cpp;
 * supt/Hotspot.h): the enabled hotspot under the mouse is the current one; it
 * is told when the mouse enters it, leaves it and clicks it. gf/Gameflow passes
 * the mouse's moves and buttons in, supt/Support updates it every frame (the
 * hotspots move with their objects), gf/ScriptSequence suspends it while a
 * cutscene plays. It also takes the events 5 (the mouse moved) and 6 (a click)
 * itself.
 */

class Hotspot;

// Not tracking, no current hotspot, not suspended (a base entered).
void SupportHandler_Init();

// No current hotspot (the room entered).
void SupportHandler_ResetHotspot();

// A hotspot that goes away (Hotspot's destructor).
void SupportHandler_ReleaseHotspot(Hotspot* hotspot);

// The mouse moved; true: it is over a hotspot.
bool SupportHandler_MouseMove(const POINT* point);

// The mouse left: the current hotspot is left.
void SupportHandler_MouseLeave();

// A mouse button: WM_LBUTTONDOWN clicks the hotspot under the mouse; true:
// there is one.
bool SupportHandler_MouseButton(UINT message, const POINT* point);

// Every frame: the hotspots moved under the mouse (dt is not used).
void SupportHandler_Update(float dt);

// Suspended while a script sequence plays (gf/ScriptSequence), and resumed.
void SupportHandler_Set();
void SupportHandler_Clear();

// The game flow state's key messages and its message slot 04: nothing handles
// them (false).
bool SupportHandler_KeyDown(UINT window, WPARAM wparam, LPARAM lparam);
bool SupportHandler_KeyUp(UINT window, WPARAM wparam, LPARAM lparam);
bool SupportHandler_Unknown04(UINT window, UINT message, UINT wparam);

#endif // LANCER_SUPT_SUPPORTHANDLER_H
