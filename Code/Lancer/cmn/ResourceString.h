#pragma once

#ifndef LANCER_CMN_RESOURCESTRING_H
#define LANCER_CMN_RESOURCESTRING_H

#include <windows.h>

/*
 * cmn/ResourceString.h
 *
 * The strings of the resource DLLs ([Resources] of the client's ini file):
 * the high word of a string id selects the DLL (Interface/RichDisplay keeps
 * them), the low word the entry. The string table is read directly (as
 * LoadStringW does); an id without a string table entry is looked up as an
 * HTML resource (an infocard).
 */

// The string of an id into 'buffer' (at most count - 1 characters and the
// terminator); its length (0: none). 'module' is not used: the id selects the
// DLL.
int LoadResourceString(HINSTANCE module, unsigned int id, wchar_t* buffer, int count);

// resources.dll (main.cpp loads it); the callers pass it as the module of
// LoadResourceString.
extern HINSTANCE resourceModule;

// String resources several windows use.
inline constexpr unsigned int IDS_CLOSE = 0x409;				// "Close" (the close buttons' tool tip)
inline constexpr unsigned int IDS_OK = 0x411;					// "OK"
inline constexpr unsigned int IDS_WAYPOINT = 0x442;				// "Waypoint"
inline constexpr unsigned int IDS_CREDITS_PREFIX = 0x476;		// "CREDITS $" (before the player's money)
inline constexpr unsigned int IDS_YES = 0x4DC;					// "YES"
inline constexpr unsigned int IDS_NO = 0x4DD;					// "NO"
inline constexpr unsigned int IDS_RETURN_TO_GAME = 0x58B;		// "RETURN TO GAME"
inline constexpr unsigned int IDS_YOU_ARE_DEAD = 0x723;			// "You are dead.\nBetter luck next time."
inline constexpr unsigned int IDS_QUIT_TO_MAIN_MENU = 0x75B;	// "QUIT TO MAIN MENU"
inline constexpr unsigned int IDS_CANCEL = 0x2148;				// "CANCEL"

#endif // LANCER_CMN_RESOURCESTRING_H
