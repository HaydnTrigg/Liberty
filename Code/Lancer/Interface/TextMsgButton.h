#pragma once

#ifndef LANCER_INTERFACE_TEXTMSGBUTTON_H
#define LANCER_INTERFACE_TEXTMSGBUTTON_H

#include "Interface/InterfaceSound.h"
#include "Interface/WinListBox.h"

/*
 * Interface/TextMsgButton.h
 *
 * A text that sends a command to its parent window when it is clicked (the
 * intro's first menu has five; UITextMsgButton, Interface/UIWin.h, sends the
 * same command). Interface/Intro.cpp defines what is not inline.
 */

// What a text button sends its parent (handle_command: arg1 the button's
// message, arg2 0).
enum
{
	TEXTMSGBUTTON_CLICKED	= 0x3004
};

// The messages the pages' buttons are given (the page files' 12300 / 12301):
// back or cancel, and on or OK.
enum
{
	TEXTMSGBUTTON_BACK		= 0x300C,
	TEXTMSGBUTTON_NEXT		= 0x300D
};

struct TextMsgButton : public TextWin
{
	TextMsgButton() : message(0)
	{
		enabled = true;
	}

	// A press of the left button: the parent told.
	bool on_mouse_button(const WinEvent* event) override
	{
		if (event->type == WINEVENT_PRESSED && enabled && event->key == -1 && parent != nullptr)
			return parent->handle_command(TEXTMSGBUTTON_CLICKED, message, 0);
		return false;
	}

	void on_mouse_enter(const Vector& mouse) override
	{
		if (enabled)
			InterfaceSound_PlayRollover();
	}

	// unknownE3 set, unknownE4 and unknownE5 to the values (the intro's first
	// menu: true, true).
	void set_unknownE4(bool unknownE4, bool unknownE5);
	// The button made under a window: its message, size and text (the
	// "ButtonText" font).
	void create(Win3D* parent, const wchar_t* str, float width, float height, int message);

	int message;
};

#endif // LANCER_INTERFACE_TEXTMSGBUTTON_H
