#pragma once

#ifndef LANCER_INTERFACE_WIRECONTROLS_H
#define LANCER_INTERFACE_WIRECONTROLS_H

#include <string>

#include "cmn/RGBA.h"
#include "Interface/WinControl.h"

/*
 * Interface/WireControls.h
 *
 * The neural net's wire frame controls - a rectangular frame of lines
 * (WireStaticControl), a frame that is a button (WireButtonControl), and a
 * frame button with an infocard's text (RichTextWireButtonControl) - and the
 * batch of lines they are drawn with: the lines are drawn as quads with soft
 * edges, in two batches (one in the interface camera's space, one in the
 * pixels of its pane), begun before the windows are drawn and flushed after
 * them.
 *
 * The frames take WIN_SET_SELECTED (yellow), WIN_MOUSE_ENTER /
 * WIN_MOUSE_LEAVE (blinking), WIN_SET_COLOR, WIN_SET_DRAW_DISABLED and
 * WIN_SET_BLINK; a button also WIN_GET_COMMAND and WIN_SET_TOOLTIP, and it
 * tells its parent's control WIN_CLICKED ... WIN_MOUSE_LEAVE.
 */

class RichTextWin;

// The sides of a frame (WireStaticControl::sides).
enum
{
	WIRE_TOP		= 1,
	WIRE_RIGHT		= 2,
	WIRE_BOTTOM		= 4,
	WIRE_LEFT		= 8,
	WIRE_ALL_SIDES	= 15
};

// A rectangular frame of lines: the box of the control's size round its
// position plus its offset, light blue - yellow while selected or pressed,
// blinking while highlighted or under the mouse, grey while disabled.
struct WireStaticControl : public WinControl
{
	WireStaticControl();

	// The mouse is never on a frame.
	bool hit_test(const Vector& mouse) override
	{
		return false;
	}

	void move_to(const Vector& position) override;		// the centre follows
	void turn_to(const Matrix& orientation) override;
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;								// the blinking
	void draw() override;
	void show_tool_tip() override;						// the tool tip at the frame
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The offset from the control's position, the half extents, the colour,
	// WinControl's zEnable and tool tip, the sides drawn (0: all).
	void init(const Vector& position, const Vector& size, bool white, bool zEnable, int toolTip, int sides);

	// A side of the frame is drawn (WIRE_* bits; not 0).
	int has_side(int side) const
	{
		return sides & side;
	}

	Transform center;			// the frame's place: the orientation and the position plus the offset
	bool mouseOver;				// (the button's on_mouse_enter / on_mouse_leave)
	bool highlight;				// (WIN_MOUSE_ENTER / WIN_MOUSE_LEAVE)
	bool down;					// the button is held down on it
	bool white;					// (init)
	bool selected;				// (WIN_SET_SELECTED)
	bool yellowDown;			// (true) yellow while down
	bool blinkOver;				// (true) blinking while the mouse is over it
	bool showDisabled;			// (WIN_SET_DRAW_DISABLED)
	bool flush;					// the lines are drawn as soon as the frame has added its own
	bool blink;					// (WIN_SET_BLINK)
	bool blinkOff;				// the frame is not drawn in this half of the blinking
	float blinkTime;
	int tipCommand;				// the tool tip's key command (not set here)
	std::string soundName;		// the click's sound (the button's init)
	RGBA color;					// (WIN_SET_COLOR)
	bool hasColor;
	int sound;					// the interface sound of soundName (-1: none of them - a sound archetype)
	int sides;					// WIRE_* bits
};

// A frame that is a button.
struct WireButtonControl : public WireStaticControl
{
	WireButtonControl();
	~WireButtonControl() override;

	bool hit_test(const Vector& mouse) override;		// WinControl's
	void update() override;								// while pressed, the mouse dragged off and on it
	void on_mouse_enter(const Vector& mouse) override;
	void on_mouse_leave(const Vector& mouse) override;
	bool on_mouse_button(const WinEvent* event) override;	// pressed and released
	void show_tool_tip() override;						// with the command's key
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// Clicked: the key command sent, or without one the parent's control told
	// (WIN_CLICKED).
	virtual void click();

	// WireStaticControl's, the click's sound (an interface sound's or a sound
	// archetype's nickname) and the key command (0: none).
	void init(const char* sound, const Vector& position, const Vector& size, bool white, bool zEnable, int toolTip,
		int command, int sides);

	// The mouse came onto / left the button: the parent's control told
	// (WIN_MOUSE_ENTER / WIN_MOUSE_LEAVE).
	void notify_enter();
	void notify_leave();

	bool pressed;				// the mouse button went down on it (it has the mouse capture)
	bool doubleClick;			// by a double click
	bool enabled;				// (true)
	int command;
};

// A frame button with a rich text in it.
class RichTextWireButtonControl : public WireButtonControl
{
public:
	RichTextWireButtonControl() : richText(nullptr), richTextRef(&richText)
	{
	}

	// WireButtonControl's (the sides last), and the infocard (a string
	// resource; 0: none) shown in a RichTextWin child named after the button
	// ("<name>Text") that fills the frame.
	void init(const char* sound, const Vector& position, const Vector& size, bool white, bool zEnable, int toolTip,
		unsigned int infocard, int command, int sides);

	RichTextWin* richText;
	RichTextWin** richTextRef;	// the address of richText (the chat's group window reaches the text through it)
};

// The sides each button of a column draws, so that neighbours share a line
// (each frame, by the windows of the neural net that list items, after
// their buttons' states are set).
void WireControls_ShareSides(WireButtonControl** buttons, int count);

// A line added to the batch of the screen (the HUD's brackets).
void WireControls_AddScreenLine(const Vector& from, const Vector& to, DWORD color, DWORD edgeColor, float width);
void WireControls_Startup();
void WireControls_Shutdown();
void WireControls_Begin();				// both batches emptied if they were drawn
void WireControls_Flush();				// both batches drawn

#endif // LANCER_INTERFACE_WIRECONTROLS_H
