#pragma once

#ifndef LANCER_INTERFACE_WINLISTBOX_H
#define LANCER_INTERFACE_WINLISTBOX_H

#include "cmn/Font.h"
#include "cmn/RGBA.h"
#include "Interface/Win3D.h"

/*
 * Interface/WinListBox.h
 *
 * Two plain windows of text: TextWin, one text block in a box at the
 * window's position (the base of the rollover, the tool tip and the text
 * buttons), and ListBox, a list of up to 256 lines of text (the base of
 * UIListBox; the load / save dialog holds two). Interface/WinListBox.cpp
 * defines what is not inline.
 */

// ListBox's commands to its parent (handle_command: arg1 the line's text,
// a const wchar_t *, arg2 its index).
enum
{
	LISTBOX_CLICKED			= 0xF001,
	LISTBOX_DOUBLECLICKED	= 0xF002
};

// A text on the screen: one TextBlock in a box of width x height units at the
// window's position, blinking while the mouse is over it, grey while it is
// disabled.
struct TextWin : public Win3D
{
	~TextWin() override;

	bool setup(Win3D* parent, MsgArg param) override
	{
		Win3D_SetParent(this, parent);
		Win3D_Open(this);
		closed = false;
		active = true;
		visible = true;
		init();
		width = 0.1f;
		height = 0.1f;
		return true;
	}

	// The mouse on the box.
	bool hit_test(const Vector& mouse) override
	{
		Vector p = mouse * (transform.translation.z / mouse.z);
		float dx = p.x - transform.translation.x;
		if (dx >= 0.0f && dx <= width)
		{
			float dy = transform.translation.y - p.y;
			if (dy >= 0.0f && dy <= height)
				return true;
		}
		return false;
	}

	void on_close() override;				// the text cleared
	void draw() override;					// (option 6) in its colour

	virtual void set_text(const wchar_t* str);

	// The defaults (setup()): the colours, the text's size, enabled.
	void init();
	// The font (each line's string gets it) and the text's size.
	void set_font(const char* nickname, float size);

	float get_width() const
	{
		return width;
	}

	float get_height() const
	{
		return height;
	}

	TextBlock text;
	float size;					// the text's size (0.002)
	float width;
	float height;
	float left;					// the box as it was drawn: 0, 0, width, -height
	float top;
	float right;
	float bottom;
	RGBA color;					// (colorLightBlue)
	RGBA blinkColor;			// (colorYellow: blinking while the mouse is over the window)
	RGBA unknownD4;
	RGBA backColor;				// the background's (the tool tip's)
	RGBA disabledColor;			// (colorGrey)
	bool unknownE0;
	bool background;			// a background is drawn (the tool tip's)
	bool unknownE2;				// (true)
	bool unknownE3;
	bool unknownE4;
	bool unknownE5;
	bool enabled;				// (true)
	int halign;					// TextBox::ALIGN_*
};

// A reference to a string, released by the destructor.
struct StringRef
{
	StringRef() : str(nullptr)
	{
	}

	~StringRef();

	Font::String* str;
};

// Two clocks (seconds) that ListBox::update advances every frame;
// on_mouse_over sets both to 10.
struct ListClocks
{
	ListClocks() : time1(0.0f), time2(0.0f)
	{
	}

	void advance(float dt)
	{
		time1 += dt;
		time2 += dt;
	}

	float time1;
	float time2;
};

// A list of up to 256 lines of text (a value with each), 'lines' of them
// shown from 'top' on; the line under the mouse blinks, the selected one is
// yellow. A click / double click selects the line under the mouse and tells
// the parent (LISTBOX_CLICKED / LISTBOX_DOUBLECLICKED).
struct ListBox : public Win3D
{
	enum
	{
		MAX_ITEMS = 256
	};

	ListBox();
	~ListBox() override;
	bool hit_test(const Vector& mouse) override;		// the mouse on the list
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;								// the line under the mouse
	void draw() override;

	void on_mouse_over(const Vector& mouse) override
	{
		clocks.time1 = clocks.time2 = 10.0f;
	}

	bool on_mouse_button(const WinEvent* event) override;	// a click selects

	bool set_text(int index, const wchar_t* str);
	intptr_t get_value(int index);						// (0: none)
	int add(const wchar_t* str, intptr_t value);		// the index (-1: full)

	void reset()
	{
		selected = -1;
		mouseOver = -1;
		blinkLine = -1;
		count = 0;
		lines = 16;
		top = 0;
		frame = true;
		grid = false;
		selectable = true;
	}

	void set_value(int index, intptr_t value)
	{
		if (index < count && index < MAX_ITEMS)
			values[index] = value;
	}

	const wchar_t* get_text(int index)
	{
		if (index >= 0 && index < count && index < MAX_ITEMS && items[index].str != nullptr)
			return items[index].str->get_text();
		return nullptr;
	}

	// The selected line and the line that blinks (-1: none; another index
	// only if the list has that line).
	void set_selected(int index)
	{
		if (index >= -1 && index < count)
			selected = index;
	}

	void set_blink_line(int index)
	{
		if (index >= -1 && index < count)
			blinkLine = index;
	}

	int mouseOver;				// the line under the mouse (-1: none)
	int blinkLine;				// the line drawn blinking (-1: none)
	IFont* font;				// ("ListText")
	float textSize;				// (0.002)
	intptr_t values[MAX_ITEMS];
	StringRef items[MAX_ITEMS];
	int top;					// the first line shown
	ListClocks clocks;
	float width;
	float height;
	bool frame;					// a frame drawn round the list
	bool grid;					// lines drawn between the lines
	bool selectable;			// clicks select
	int count;
	int lines;					// shown (16)
	int selected;				// (-1: none)
};

#endif // LANCER_INTERFACE_WINLISTBOX_H
