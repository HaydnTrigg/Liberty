#pragma once

#ifndef LANCER_NN_ROLLOVER_H
#define LANCER_NN_ROLLOVER_H

#include <map>

#include <x86math/3dMath.h>

#include "nn/ToolTip.h"

/*
 * nn/Rollover.h
 *
 * The rollover window: the help text the neural net shows at the screen's
 * top while the mouse rests on a control whose tip has a rollover
 * (interface\Rollover.ini's [RolloverTable] "map = tip string, rollover
 * string"; the "enable_rollover" option), or that the interface shows for a
 * time (Rollover_Show...).
 */

struct Rollover : public TextWin
{
	// The defaults, hidden; the window kept as rolloverWindow.
	Rollover();
	~Rollover() override;

	// Never under the mouse.
	bool hit_test(const Vector& mouse) override
	{
		return false;
	}

	// Hidden; the colours, the position; interface\Rollover.ini read.
	bool setup(Win3D* parent, MsgArg param) override;
	// The box, its frame and the text.
	void draw() override;
	// 0xEF02 hides the window.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;

	// The defaults.
	void init();
	// interface\Rollover.ini read (the first entry of a string is kept).
	void load();
	// Every frame: the delay counted down while hidden, the time the mouse
	// rested, the time shown.
	void tick(double dt);
	// A control's tip requested (the tool tip passes it on): its rollover
	// shows once the mouse has rested on the control (at once while one is
	// shown or the delay runs), unless a timed one is shown.
	void request(const ToolTipInfo& tip);
	// A tip's string shown for a time (0: while requested); at an x of its
	// own.
	void show(const ToolTipInfo& tip, float time);
	void show(const ToolTipInfo& tip, float time, float x);

	ToolTipInfo info;						// the tip whose rollover is shown (ids: the rollover's string)
	std::map<unsigned int, unsigned int> table;	// a tip's string -> its rollover's string
	float timer;							// shown for that long (0: while requested)
	unsigned int unknown168;
	Vector position;
	bool wasShown;							// shown in the last frame
	float delay;							// another rollover shows at once while it runs
	float hoverTime;						// the time the mouse has not moved
	float x;								// the window's x (-0.51)
	float xAlternate;						// (0.2) used instead in the intro
};

// The rollover window (main destroys it: Rollover_Destroy).
extern Rollover* rolloverWindow;

// Every frame (the windows' update).
void Rollover_Update(double dt);
// A control's tip requested (the tool tip passes it on).
void Rollover_Request(const ToolTipInfo& tip);
// A tip's string, a string resource shown for a time; at an x of its own.
void Rollover_ShowTip(const ToolTipInfo& tip, float time);
void Rollover_Show(unsigned int ids, float time);
void Rollover_ShowTipAt(const ToolTipInfo& tip, float time, float x);
void Rollover_ShowAt(unsigned int ids, float time, float x);
void Rollover_Destroy();
void Rollover_Hide();

#endif // LANCER_NN_ROLLOVER_H
