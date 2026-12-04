#pragma once

#ifndef LANCER_NN_NN_PAUSE_H
#define LANCER_NN_NN_PAUSE_H

#include "Interface/Event.h"
#include "Interface/WinControl.h"

/*
 * nn/NN_Pause.h
 *
 * The pause window (the escape key's menu: resume, save, load, options,
 * quit) and the two functions the neural net's dialogs share around it: the
 * game is paused while such a dialog is open (NN_Exit, NN_GeneralDialogs,
 * NN_LoadSave, NN_MissionMessage, NN_Preferences, NN_StoryStar).
 */

struct TextControl;
struct WireButtonControl;

// What a button of the pause window does.
enum PauseAction : int
{
	PAUSE_CLOSE		= 0,
	PAUSE_RESUME	= 1,
	PAUSE_SAVE		= 2,
	PAUSE_LOAD		= 3,
	PAUSE_OPTIONS	= 4,
	PAUSE_QUIT		= 5,	// confirmed first (IDS_QUIT_TO_MAIN_MENU)
	PAUSE_MP6		= 6,	// multiplayer; key event 0xC5
	PAUSE_MP7		= 7		// multiplayer; confirmed first (string resource 0x76B)
};

class NN_Pause : public WinControl, private Event::Handler
{
public:
	NN_Pause();
	~NN_Pause() override;

	// The black plane, the frame, the title and the buttons of the game's state
	// made; the game paused, the keys' events handled.
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void draw() override;
	bool handle_command(int message, MsgArg arg1, MsgArg arg2) override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	bool handle(int event) override;

	// A button's action (PauseAction).
	void action(int action);
	// The window closed: the game resumed, the window destroyed.
	void close();

	// The index of a button (-1: none of the window's).
	int find_button(MsgArg button)
	{
		for (int i = 0; i < 5; i++)
		{
			if (button == reinterpret_cast<MsgArg>(buttons[i]))
				return i;
		}
		return -1;
	}

	bool mouseShown;						// Pause_Suspend's answer, given back to Pause_Resume
	bool closing;							// destroyed in the next update (handle_message's 0x3006)
	TextControl* title;
	WireButtonControl* buttons[5];
	TextControl* buttonTexts[5];
	int actions[5];							// PauseAction of each button
};

// The pause window opened (the escape key) - not while a neural net dialog is
// open, the game is paused or the location controller blocks it, nor in space
// without the player's ship; never twice.
void Pause_Open();

// The timing suspended and the mouse shown; returns the mouse's previous state.
bool Pause_Suspend();

// The timing resumed and the mouse put back to the state Pause_Suspend gave.
void Pause_Resume(bool mouse);

#endif // LANCER_NN_NN_PAUSE_H
