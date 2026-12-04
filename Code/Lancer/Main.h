#pragma once

#ifndef LANCER_MAIN_H
#define LANCER_MAIN_H

#include <windows.h>

/*
 * Main.h
 *
 * The game's main unit (main.cpp) as the other units see it: the command
 * line, the window and the module, the game flow's environment of the moment,
 * the message pump the waiting dialogs keep the game alive with, the state of
 * the connection to the server and the requests that send the game back to the
 * intro or onto a saved character.
 *
 * Every frame WinMain's loop advances the game time (UpdateGameTime), pumps
 * the messages and runs the environment, which answers with the state to go
 * to next: 1 quit, 2 space, 3 a base, 4 / 5 the base's / space's refresh, 6
 * the intro, 7 a saved character (Main_SetCharacter), 8 the mission briefing.
 */

struct CHARACTER_ID;
struct IEnvironment;

// The states an environment's update (and Main_Update) asks for.
enum GameState : int
{
	STATE_NONE = 0,						// stay
	STATE_QUIT = 1,
	STATE_SPACE = 2,
	STATE_BASE = 3,
	STATE_REFRESH_BASE = 4,				// the base environment's unknown28
	STATE_REFRESH_SPACE = 5,			// the space environment's unknown28
	STATE_INTRO = 6,
	STATE_CHARACTER = 7,				// the server joined again on a saved character (Main_SetCharacter)
	STATE_BRIEFING = 8,
};

// The command line split into its words: blanks and tabs separate them, a
// quoted part is kept whole without its quotes.
struct CommandLine
{
	CommandLine()
	{
		count = 0;
	}

	// The line copied into the buffer (cut at its size) and split into at
	// most 16 words.
	void parse(const char* line);

	unsigned int count;
	const char* words[16];
	char buffer[512];					// the words' text
};

extern HWND mainWindow;					// the game's window
extern HINSTANCE exeModule;				// WinMain's instance

// The game flow's environment of the moment (the intro, a base, space, the
// mission briefing); NULL once the game quits.
extern IEnvironment* currentEnvironment;

// The exe's version as one number: (major << 8 | minor) << 16 | build. The
// local server of single player gets it, and the server filter compares the
// servers' versions with it.
extern unsigned int clientVersion;

// The -g / +g switch of the command line: the single player login asks the
// server for a difficulty scale of 0 instead of the option's.
extern bool commandLineG;

// The connection to the server: it accepted the client (IClient's connect
// message), it dropped the client. Main_Update reports a lost connection on
// line and goes back to the intro.
extern bool serverConnected;
extern bool serverConnectionLost;

// Set to go back to the intro at the next frame (space/space.cpp sets it when
// the server does not answer; Main_ReturnToIntro).
extern bool returnToIntro;

// The game's time in seconds (the server's once the character is verified).
extern double gameTime;

// The mouse's events and the waiting window messages dispatched, each to the
// IME's hot keys and the key map first. False at WM_QUIT, its exit code in
// *exitCode. (The dialogs that wait for an answer call it in their loops.)
bool Main_PumpMessages(int* exitCode);

// A frame's timing: the game time advanced (by the raw delta on line, where
// the server's clock runs on).
void UpdateGameTime();

// The intro is the environment of the moment.
bool Main_InIntro();

// The game goes back to the intro at the next frame / is about to.
void Main_ReturnToIntro();
bool Main_IsReturningToIntro();

// The game starts again on a saved character (a valid one): the server
// joined and logged in again and the character selected at the next frame;
// the server told to skip the autosave when asked.
void Main_SetCharacter(const CHARACTER_ID& id, bool skipAutosave);

// The FPU's invalid / divide by zero / overflow exceptions switched on, or
// all of them off with 53-bit precision (cmn/RenderMgr.cpp, around the scene
// with the +X switch).
void Main_EnableFPExceptions(bool on);

#endif // LANCER_MAIN_H
