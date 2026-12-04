#pragma once

#ifndef LANCER_INTERFACE_TEXTCONTROL_H
#define LANCER_INTERFACE_TEXTCONTROL_H

#include "cmn/Font.h"
#include "cmn/RGBA.h"
#include "Interface/WinControl.h"

/*
 * Interface/TextControl.h
 *
 * The interface's text control: a text block laid out to a width at the
 * control's position plus its offset, in one of its colours, optionally
 * typed out a character at a time (with the interface's typing sound) or
 * blinking between two colours. WinControl::create_text makes one (init); a
 * window section gives the keys to setup(). Its editable form (EditControl,
 * WinControl::create_edit) is Interface/TextControl.cpp's own class.
 */

// TextControl's messages (handle_message; WIN_SET_SELECTED - drawn in
// colorYellow -, WIN_SET_COLOR and WIN_SET_BLINK are taken as well). The
// getters return their value, the others 0.
enum
{
	TEXT_SET_TEXT		= 0x1D,		// arg1: the text (const wchar_t *)
	TEXT_SET_IDS		= 0x1E,		// arg1: the text's string resource
	TEXT_GET_LENGTH		= 0x20,		// returns the text's length
	TEXT_GET_LINES		= 0x21,		// returns the lines the text had when it was drawn last
	TEXT_SET_CUT		= 0x23,		// arg1 / arg2: the pixels cut off at the left / right (floats' bits)
	TEXT_SET_CLICKABLE	= 0x24,		// arg1: not 0 - the mouse is taken (the clicks told the parent's control)
	TEXT_MOUSE_OVER		= 0x46,		// (to the parent's control, arg1 the control) the mouse is on it
	TEXT_TYPE			= 0x50		// the typing reset; arg1: 1 - the text is typed out, arg2 milliseconds a character
};

// The messages of the editable form. Both return 1.
enum
{
	EDIT_SET_ACTIVE		= 0x43,		// arg1: 0 - the keys are not taken (the cursor hidden); otherwise arg2 > 0 is
									// the longest text
	EDIT_SET_DIGITS		= 0x44,		// arg1: bit 0 - only the digits are taken
	EDIT_CHANGED		= 0x45		// (to the parent's control) arg1: the text, nullptr when it is empty after a
									// backspace; arg2: 1 - return was pressed
};

// The text controls whose typing sound plays (the sound stops with the last
// one).
extern int textTypingCount;

struct TextControl : public WinControl
{
	TextControl();
	~TextControl() override;

	bool hit_test(const Vector& mouse) override;		// the mouse on the text's box; the tool tip requested
	void move_to(const Vector& position) override;
	void turn_to(const Matrix& orientation) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: the window section's INI_Reader, or 0
	void update() override;								// the typing, the blinking
	void update_disabled() override;					// the typing stopped
	void draw() override;
	bool on_mouse_button(const WinEvent* event) override;	// the clicks
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// WinControl::create_text's set-up (unused is not read).
	void init(const char* font, const Vector& position, const char* hardpoint, float width, float height,
		float unused, unsigned int ids, int justification, int toolTip, bool topLeft);
	const wchar_t* get_text();
	void set_text(const wchar_t* text);
	// A narrow text (the HUD's numbers): the block's size set, the text
	// passed to it.
	void set_text_ascii(const char* text);
	TextBlock* get_block();
	void set_block(TextBlock* block);					// (the old one is not deleted)
	// A string resource ("IDS?" if there is none; 0: empty).
	void set_text_ids(unsigned int ids);
	void set_font(IFont* font);
	void set_font(const char* nickname);				// (nothing if there is no such font)
	// The text's place on the screen kept (centred once for the text it has
	// then); reset: worked out again.
	void keep_place(bool keep, bool reset);
	void set_width(float width);
	void set_max_lines(unsigned int count);
	// The box placed: the kept place or the justified one.
	void place_box(TextBox& box, const Vector& pos, const ScreenPoint& extent);
	// The typing sound stopped (when no other control types), the whole text
	// shown.
	void stop_typing();

	// The text from a string resource, through the message (TEXT_SET_IDS:
	// the typing's text forgotten too).
	void set_text_resource(unsigned int ids)
	{
		handle_message(TEXT_SET_IDS, ids, 0);
	}

	// Half the box.
	void get_half_size(Vector& half) const
	{
		half.x = width * 0.5f;
		half.y = height * 0.5f;
		half.z = 0.0f;
	}

	float width;				// the box (units at the text's distance; the text is wrapped to the width)
	float height;
	TextBlock* block;
	int lineCount;				// the lines drawn last
	int toolTipIds;				// the tool tip's string resource (the key tooltip; 0: none)
	RGBA color;					// (colorLightBlue, opaque)
	float cutLeft;				// pixels cut off (TEXT_SET_CUT)
	float cutRight;
	bool highlight;				// drawn in colorYellow (WIN_SET_SELECTED)
	int justification;			// TextBox::ALIGN_*
	bool clickable;				// the mouse is taken: blinks under it, the clicks told the parent
	bool customColor;			// customRGBA is the colour
	RGBA customRGBA;			// (WIN_SET_COLOR; the blinking's colour)
	bool typing;				// the text is typed out
	int typedChars;				// the characters shown so far (1)
	float typeTime;				// the time since the last character
	float typeInterval;			// seconds a character (0.05)
	WString fullText;			// the text being typed out
	bool topLeft;				// init's last argument (false: the position is the box's centre)
	bool blinking;				// (WIN_SET_BLINK)
	bool blinkState;			// toggled every second
	float blinkTime;
	bool mouseBlink;			// (true) blinks while the mouse is on it (clickable)
	RGBA blinkColor1;			// (blinkState set)
	RGBA blinkColor2;
	bool typingSound;			// its typing sound plays (counted in textTypingCount)
	ScreenPoint cachedPos;		// the text's place on the screen, kept (keepPlace) for a screen width
	bool cachedValid;
	bool keepPlace;				// the place is kept (keep_place)
	int cachedWidth;			// the screen's width the place was made for
	bool captured;				// it has the mouse capture (a button went down on it)
};

#endif // LANCER_INTERFACE_TEXTCONTROL_H
