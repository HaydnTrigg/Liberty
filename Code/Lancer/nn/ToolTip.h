#pragma once

#ifndef LANCER_NN_TOOLTIP_H
#define LANCER_NN_TOOLTIP_H

#include <x86math/3dMath.h>

#include "cmn/Font.h"
#include "Interface/WinListBox.h"

/*
 * nn/ToolTip.h
 *
 * The tool tip window and what the interface's controls ask it for. A
 * control under the mouse requests its tip every frame (ToolTip_Request);
 * the tip shows once the mouse has rested on it for a while, until the mouse
 * leaves the control or a button is pressed (then the tip stays hidden until
 * another one is requested). Each request is passed on to the rollover
 * (nn/Rollover.h).
 */

// What a control's tip shows.
struct ToolTipInfo
{
	ToolTipInfo()
	{
		clear();
	}

	// Nothing.
	void clear()
	{
		ids = 0;
		id = -1;
		command = 0;
		text.assign(nullptr);
		hasPos = false;
	}

	int id;									// what the tip is for (-1: nothing); a dismissed tip stays hidden for its id
	unsigned int ids;						// the text's string resource (when text is empty)
	WString text;
	TextBlock block;
	int command;							// a key command: the name of its key added in brackets (0: none)
	Vector pos;								// where the tip shows (hasPos; else at the mouse)
	Vector offset;							// x and y taken off pos
	bool hasPos;
};

struct ToolTip;

// The tool tip window (main destroys it).
extern ToolTip* toolTipWindow;

struct ToolTip : public TextWin
{
	// The defaults, hidden; the window kept as toolTipWindow.
	ToolTip()
	{
		init();
		visible = false;
		toolTipWindow = this;
	}

	~ToolTip() override;

	// Never under the mouse.
	bool hit_test(const Vector& mouse) override
	{
		return false;
	}

	// Hidden until a tip is requested.
	bool setup(Win3D* parent, MsgArg param) override;
	// The box, its frame and the text.
	void draw() override;

	// The defaults.
	void init();
	// The tip of a control: its text (and the name of its command's key), the
	// colours, the position.
	void set(const ToolTipInfo& tip);
	// The window at the mouse (or at the tip's position), kept inside the
	// screen.
	void place(const ToolTipInfo& tip);
	// Every frame: hidden unless a tip was requested in the frame, the delay
	// counted down, the time the mouse rested; a button dismisses the tip.
	void tick(double dt);
	// A control's tip requested for this frame.
	void request(const ToolTipInfo& tip);

	// The tip shown is the one of the control.
	bool is_same(const ToolTipInfo& tip) const
	{
		if (info.id != tip.id || info.hasPos != tip.hasPos)
			return false;
		return !info.hasPos || (info.pos.x == tip.pos.x && info.pos.y == tip.pos.y);
	}

	void hide()
	{
		visible = false;
		dismissed = false;
	}

	float unknownEC;						// (4)
	float lineHeight;						// pixels (-42); with the text's size how far the window stays off the screen's bottom
	ToolTipInfo info;						// the tip shown (its text is not kept)
	bool wasShown;							// shown in the last frame
	bool dismissed;							// a mouse button was pressed: hidden until another tip is requested
	float delay;							// another tip shows at once while it runs
	float hoverTime;						// the time the mouse has not moved
	bool requested;							// a control requested a tip this frame
	float showDelay;						// (0.25 s)
	unsigned int unknown16C;
};

// Every frame (the windows' update).
void ToolTip_Update(double dt);
// A tip was requested in this frame.
bool ToolTip_IsRequested();
// The tip shown, its text excepted (false: no window).
bool ToolTip_GetInfo(ToolTipInfo* tip);
// A control's tip requested (every frame while the mouse is on it).
void ToolTip_Request(const ToolTipInfo& tip);
void ToolTip_Hide();
// The box of a tip or a rollover (pixels): filled in the colour, framed in
// colorLightBlueAlpha.
void ToolTip_DrawBox(float x, float y, float width, float height, const RGBA& color);

#endif // LANCER_NN_TOOLTIP_H
