#pragma once

#ifndef LANCER_INTERFACE_INTRO_H
#define LANCER_INTERFACE_INTRO_H

/*
 * Interface/Intro.h
 *
 * The intro (Interface/Intro.cpp): the game flow's environment of the main
 * menu, the single player and multiplayer pages, the character pages and the
 * options, with the intro scene behind them; as the other units use it.
 *
 * The return mode: a menu that sends the game back to the intro (NN_Pause,
 * NN_StoryStar, a lost connection) sets the page the intro is entered with -
 * 0 (or 1) the main menu, 3 the server list; 2 and 4 the intro's state 0x13 (4
 * without the intro scene). The intro takes it when it starts and clears it.
 */

struct IEnvironment;
struct IImage;
struct RGBA;

// The intro's states: what its environment shows or does. The first menu's
// buttons send the state they lead to; a page that closes gives the state the
// intro goes to next (Interface/CharCreate.cpp's page too).
enum IntroState
{
	INTRO_NONE				= 0,
	INTRO_MENU				= 1,		// the first menu
	INTRO_LOGIN				= 2,		// a server chosen: its login (single player: the characters)
	INTRO_LOAD_GAME			= 3,		// (the menu's load game: INTRO_LOGIN)
	INTRO_MULTIPLAYER		= 4,		// multiplayer started: the servers, or the account first
	INTRO_SERVERS			= 5,		// the multiplayer server list
	INTRO_ACCOUNT			= 6,		// the multiplayer account
	INTRO_CHARACTER_MADE	= 8,		// back from the new character's page: the characters
	INTRO_CHARACTERS		= 9,		// the multiplayer characters of the server
	INTRO_OPTIONS			= 10,
	INTRO_EXIT				= 11,		// (the menu's exit: the exit dialog, no state)
	INTRO_START_GAME		= 12,		// the game started with the character chosen
	INTRO_QUIT				= 13,
	INTRO_NEW_CHARACTER		= 14,		// the new character's page
	INTRO_CHARACTERS_15		= 15,		// (as INTRO_CHARACTER_MADE; nothing in the intro sets it)
	INTRO_NEW_GAME			= 16,		// a new game: the character of the game's new game file
	INTRO_ACCOUNT_TOOL		= 17,		// the account tool (Flasher.exe) run
	INTRO_SINGLE_CHARACTERS	= 18,		// the single player characters
	INTRO_RETURN			= 19,		// back from a game: the character played again
	INTRO_GAME				= 20		// the game: the intro's environment is left
};

// The intro's environment (main.cpp switches to it with state 6).
IEnvironment* Intro_Get();

// The [Images] section of the intro's ini file read (main.cpp); one of the
// three intro scenes picked.
void Intro_LoadIni(const char* file);

// The page the intro is entered with after a game (Intro_SetReturnMode).
enum IntroReturnMode
{
	INTRO_RETURN_NONE			= 0,		// the first menu
	INTRO_RETURN_MENU			= 1,		// (as INTRO_RETURN_NONE; nothing sets it)
	INTRO_RETURN_CHARACTERS		= 2,		// the multiplayer characters of the server
	INTRO_RETURN_SERVER_LIST	= 3,
	INTRO_RETURN_RESPAWN		= 4			// the characters, without the intro's scene
};

// A return mode is set.
bool Intro_IsReturnPending();
void Intro_SetReturnMode(int mode);

// The multiplayer server list is the intro's page.
bool Intro_InServerSelect();

// The screen cleared to a colour.
void Intro_ClearScreen(const RGBA& color);

// A new Image (Interface/Image.h) for the loading screen.
IImage* Intro_CreateImage();

#endif // LANCER_INTERFACE_INTRO_H
