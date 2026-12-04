#pragma once

#ifndef LANCER_INTERFACE_UIWIN_H
#define LANCER_INTERFACE_UIWIN_H

#include <string>

#include <Common/RenderDisplayList.h>
#include <Common/TextRenderAttributes.h>

#include "cmn/EngineCamera.h"
#include "Interface/EngineCharacter.h"
#include "Interface/RichTextEditWin.h"
#include "Interface/RichTextWin.h"
#include "Interface/ShipViewControl.h"
#include "Interface/TextMsgButton.h"
#include "Interface/UIPage.h"
#include "Interface/WinListBox.h"
#include "Interface/WinObject.h"

/*
 * Interface/UIWin.h
 *
 * The controls a menu page's description can name (Interface/UIPage.h): each
 * is one of the interface's windows whose setup() takes the type's
 * parameters (UIPage::SizeParams and the structures derived from it: the box,
 * width x height, and what it shows), and whose place() sizes or places the
 * window for the transform it is given. The menus keep pointers to them and
 * use their members (Interface/CharCreate.cpp: UITextMsgButton, UITextEdit,
 * UIRichTextWin, UIWinDeform).
 */

// A layer between TextWin and UIStaticText that adds nothing.
struct StaticText : public TextWin
{
};

// A text in a box.
struct UIStaticText : public StaticText
{
	void place(const Transform& transform) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::TextParams *
	void draw() override;

	float boxWidth = 0.0f;		// (set by setup() from a description only)
	float boxHeight = 0.0f;
};

// A text that is a button: it blinks while the mouse is over it and tells
// its parent (TEXTMSGBUTTON_CLICKED with its message) when it is clicked. An
// optional model behind it.
struct UITextMsgButton : public RichTextWin
{
	void move_to(const Vector& position) override;
	void turn_to(const Matrix& orientation) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::TextMsgButtonParams *
	void draw() override;
	void on_mouse_enter(const Vector& mouse) override;
	bool on_mouse_button(const WinEvent* event) override;

	// The display list made again from the prefix, the style, the colour and
	// the text (a page that changes text calls it).
	void rebuild();

	bool enabled;				// (a disabled button is grey and tells nothing)
	float boxWidth;
	float boxHeight;
	int message;				// what the parent's handle_command gets with TEXTMSGBUTTON_CLICKED
	RenderDisplayList prefix;	// (nothing here fills it)
	RenderDisplayList text;		// the button's text
	TextRenderAttributes attributes;	// the text's colour
};

// A line of text to edit, in a box.
struct UITextEdit : public RichTextEditWin
{
	bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::TextParams *

	float boxWidth;
	float boxHeight;
};

// A list in a box.
struct UIListBox : public ListBox
{
	void place(const Transform& transform) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::SizeParams *
	void draw() override;

	float boxWidth = 0.0f;		// (set by setup() from a description only)
	float boxHeight = 0.0f;
};

// A model in a box: placed so that the box, seen at the description's
// distance, covers what it covers at the window's place.
struct UIWinObject : public WinObject
{
	void move_to(const Vector& position) override;
	void place(const Transform& transform) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::WinObjectParams *
	void draw() override;

	float boxWidth;
	float boxHeight;
	float distance;
	Transform base;				// the transform the window was placed with
	Vector origin;				// the box's upper left corner ...
	Vector extent;				// ... and its lower right corner, as placed
};

// A character in a box (the box's middle is the window's place), drawn
// through a camera of its own whose pane is the box on the screen.
struct UIWinDeform : public Win3D
{
	UIWinDeform();
	~UIWinDeform() override;

	void move_to(const Vector& position) override;
	void place(const Transform& transform) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::SizeParams *
	void update() override;
	void draw() override;

	// The character of a costume (the one before is destroyed; none if the
	// costume is not known).
	void set_costume(const char* name);

	// The character destroyed, if there is one.
	void release_character()
	{
		if (character.is_valid())
			character.destroy();
	}

	// The character at its place in front of the camera, turned to it.
	void place_character()
	{
		Transform t;
		t.set_orientation(0.0f, 0.0f, 180.0f);
		character.set_floor_height(floorHeight);
		t.set_position(0.0f, 0.0f, distance);
		character.set_position(t.translation);
		character.set_orientation(t);
	}

	std::string costume;
	EngineCharacter character;
	EngineCamera camera;
	float boxWidth;
	float boxHeight;
	float distance;				// (-5) the character's z in front of the camera
	float floorHeight;			// (-1)
};

// A rich text in a box.
struct UIRichTextWin : public RichTextWin
{
	UIRichTextWin();
	~UIRichTextWin() override;

	bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::SizeParams *
};

// A ship view in a box.
struct UIShipViewControl : public ShipViewControl
{
	UIShipViewControl();
	~UIShipViewControl() override;

	void place(const Transform& transform) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::SizeParams *

	// From the box's upper left corner to its middle (set by setup() from a
	// description only).
	Vector half = Vector(0.0f, 0.0f, 0.0f);
};

#endif // LANCER_INTERFACE_UIWIN_H
