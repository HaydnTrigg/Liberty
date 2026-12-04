#pragma once

#ifndef LANCER_NN_NN_ARRIVALTEXT_H
#define LANCER_NN_NN_ARRIVALTEXT_H

#include "Interface/WinControl.h"

/*
 * nn/NN_ArrivalText.h
 *
 * The line of text naming the place the player arrives at (the base and its
 * system, the system and its region, a location and its system): it shows
 * after a delay, stays for a while and closes itself. The functions open the
 * window when it is not open.
 */

struct TextControl;

class NN_ArrivalText : public WinControl
{
public:
	// The window kept as arrivalTextWindow.
	NN_ArrivalText();
	~NN_ArrivalText() override;

	// The text made, the times set (2 s shown, 4 s delay). (As shipped: the
	// base's setup gets the window's own tree parent, not the argument.)
	bool setup(Win3D* parent, MsgArg param) override;
	// Every frame: the delay counted down, then the text shown for its time;
	// the window destroys itself when done or when the neural net, an
	// objective window or a comm is up.
	void update() override;

	// The base and its system (docked only); a positive time: the delay
	// leaves the text shown until then.
	void show_base(float time);
	// The system and its region; delayed: the 2 s delay also with a region.
	void show_system(bool delayed);
	// A location (string resource) and the system.
	void show_location(unsigned int name);
	// The text is shown.
	bool is_shown();

	TextControl* text;
	float showTime;							// the time the text stays once shown
	float delay;							// the time before it shows
	bool named;								// the system's name (show_system): hidden while a letterbox is on
};

// The open window (nullptr: none).
extern NN_ArrivalText* arrivalTextWindow;

void ArrivalText_Show(float time);
void ArrivalText_ShowSystem();
// The system, after the 2 s delay.
void ArrivalText_ShowSystemDelayed();
void ArrivalText_ShowLocation(unsigned int name);
// A string resource, shown after the delay.
void ArrivalText_ShowString(float time, int ids);
// A text waiting to show shows within a second; a shown one is closed.
void ArrivalText_Finish();
void ArrivalText_Close();

#endif // LANCER_NN_NN_ARRIVALTEXT_H
