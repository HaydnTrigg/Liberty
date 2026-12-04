#pragma once

#ifndef LANCER_NN_NN_BUTTONS_H
#define LANCER_NN_NN_BUTTONS_H

#include <x86math/3dMath.h>

#include "Interface/ButtonMover.h"
#include "Interface/Event.h"
#include "Interface/WinControl.h"

/*
 * nn/NN_Buttons.h
 *
 * The neural net's main buttons: the box on the HUD with the buttons of the
 * nav map, the inventory, the mission log, the player's information, the
 * chat, the group and the help. A button opens its window: the button moves
 * to where the window goes and scales up into the window's background, the
 * window opens there; closing it plays the move back. Only one window is open
 * at a time; one asked for while another is open waits until that one is
 * closed.
 *
 * The windows are known by their ids (99 - 106); the tables below are
 * indexed by the button's slot of the id.
 */

struct ButtonControl;
struct StaticControl;

class NN_MainButton : public WinControl, public Event::Handler, public ButtonMover, public ButtonScaler
{
public:
	// The window kept as the open main button (openMainButton).
	NN_MainButton();
	~NN_MainButton() override;

	// The neural net's background (five buttons in single player, seven in
	// multiplayer), the buttons (hidden: they are what moves and scales) and
	// their roots (the events, the tool tips), the tables filled.
	bool setup(Win3D* parent, MsgArg param) override;
	// Every frame: outside single player with the story's flag set, no window
	// open and the game running, the neural net opened; the moves and scales
	// updated, the queued voice lines; the dealer's event sent.
	void update() override;
	// The children drawn - the open window its own way while it moves.
	void draw() override;
	// 0x4F refused while a button moves or scales.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The buttons' events: a window opened, the open one closed.
	bool handle(int event) override;
	// (ButtonMover) a button is where it moves to.
	void MoveDone() override;
	// (ButtonScaler) a button has its scale.
	void ScaleDone() override;

	// The open window hidden and dropped, its background destroyed, the
	// moves finished.
	void close();
	// A window opened - unless a dialog is open, the buttons move or the
	// window is open already. A trade ends; with another window open that one
	// is closed first and this one waits.
	void open_window(WinControl* window, unsigned int id);
	// The open window closed (not while the buttons move): its button scales
	// back from the window's background.
	void close_window();
	// A window is open.
	bool is_window_open();
	// Where the window of the id goes; the button of the id.
	void set_window_position(unsigned int id, const Vector& position);
	Win3D* get_button(unsigned int id);
	// The open window's background made again at the scale.
	void make_background(float scale);
	void destroy_background();
	// The group button's two models red (or not).
	void set_group_red(bool red);
	// The group button's two icons by the request (0 none, 1 trade, 2 group).
	void set_group_request(int request);
	// The inventory's window opens on the big information card (the dealer).
	void use_info_card();
	// The story's neural net is to open (update opens it).
	void set_story_pending(bool pending);
	bool is_story_pending();

	// The scale a window's background starts from.
	float open_scale(int index)
	{
		if (infoCard)
			return 0.05f;
		return closeScales[index];
	}

	// Where a button moves to when its window opens.
	Vector open_position(int index)
	{
		if (infoCard)
			return Vector(0.0f, -0.075f, -1.25f);
		return buttonPositions[index];
	}

	// The roots of the open window and of the one closing selected, the
	// others not.
	void select_roots()
	{
		for (int i = 0; i < 7; i++)
		{
			if (roots[i])
			{
				bool selected = buttons[i] == openWindow || buttons[i] == closingWindow;
				roots[i]->handle_message(WIN_SET_SELECTED, selected, 0);
			}
		}
	}

	// The buttons (hidden; what moves and scales - buttons[] by slot); the
	// chat and group buttons are nullptr in single player.
	ButtonControl* navMapButton;
	ButtonControl* inventoryButton;
	ButtonControl* missionLogButton;
	ButtonControl* playerInfoButton;
	ButtonControl* chatButton;
	ButtonControl* groupButton;				// red and its model swapped for a request
	ButtonControl* helpButton;
	// Their roots (the events, the tool tips; roots[]).
	ButtonControl* navMapRoot;
	ButtonControl* inventoryRoot;
	ButtonControl* missionLogRoot;
	ButtonControl* playerInfoRoot;
	ButtonControl* chatRoot;
	ButtonControl* groupRoot;
	ButtonControl* helpRoot;
	WinControl* openWindow;					// nullptr: none
	int openId;								// the open window's id (USER_*)
	int openToolTip;						// the open window's root's tool tip (cleared while it is open)
	StaticControl* background;				// the neural net's box on the HUD
	WinControl* buttons[7];					// by slot: a window opens under its button
	WinControl* roots[7];					// selected while their button's window is open
	Vector buttonPositions[7];				// where the buttons move to
	Vector windowPositions[7];				// where the windows go
	float closeScales[7];					// the scale the windows close to
	Vector backgroundPositions[7];
	StaticControl* windowBackground;		// the open window's background
	WinControl* closingWindow;				// not drawn while its button scales
	unsigned int closingId;
	int closingToolTip;
	Vector closingPosition;					// where the closing window starts its move back (its open position)
	WinControl* waitingWindow;				// opened once the open one is closed
	unsigned int waitingId;
	bool infoCard;							// use_info_card
	bool dealerOpen;						// handle: NN_Dealer open
	bool moving;							// handle: a button still moves
	bool storyPending;						// set_story_pending
};

// The main buttons' window (nullptr: none).
extern NN_MainButton* openMainButton;

#endif // LANCER_NN_NN_BUTTONS_H
