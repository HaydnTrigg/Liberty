#pragma once

#ifndef LANCER_INTERFACE_CARGOBARCONTROL_H
#define LANCER_INTERFACE_CARGOBARCONTROL_H

#include "cmn/RGBA.h"
#include "Interface/WinControl.h"

/*
 * Interface/CargoBarControl.h
 *
 * A bar of a capacity filled to an amount (the cargo hold's), horizontal or
 * vertical, in a box of the control's mouse area, with two highlighted parts
 * and a frame; its tool tip shows "used/capacity" after a label from a
 * string resource. WinControl::create_cargobar makes one (init).
 */

// CargoBarControl's own messages (handle_message; it takes WIN_HIDE,
// WIN_SET_TOOLTIP, WIN_SET_RENDER_FLAGS - the frame -, WIN_MOUSE_ENTER and
// WIN_MOUSE_LEAVE as well, and tells its parent's control the last two).
enum
{
	CARGOBAR_SET_INVISIBLE		= 0x02,		// arg1: the bar is not drawn
	CARGOBAR_SET_COLOR			= 0x3F,		// arg1: the bar's colour (an RGBA by value)
	CARGOBAR_SET_AMOUNT			= 0x40,		// arg1: the capacity, arg2: the amount used
	CARGOBAR_SET_HIGHLIGHTS		= 0x41		// arg1: the highlight at the amount's end, arg2: the one at the start
};

struct CargoBarControl : public WinControl
{
	CargoBarControl();

	bool hit_test(const Vector& mouse) override;
	void move_to(const Vector& position) override;
	void turn_to(const Matrix& orientation) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: the window section's INI_Reader, or 0
	void update() override;
	void draw() override;
	void on_mouse_enter(const Vector& mouse) override;
	void on_mouse_leave(const Vector& mouse) override;

	int get_pick_order() override
	{
		return 100;
	}

	void update_hardpoint() override
	{
	}

	Matrix get_hardpoint_orientation() override;
	Vector get_hardpoint_position() override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// WinControl::create_cargobar's set-up.
	void init(const char* model, const Vector& offset, const char* hardpointName, const Vector& mouseSize,
		bool horizontal, int labelIds, RGBA color, RGBA highlight);

	int labelIds;				// the string resource of the tool tip's label (ini tooltip2; 0: none)
	float capacity;
	float used;
	float endHighlight;			// the amount highlighted at the end of the amount used (CARGOBAR_SET_HIGHLIGHTS arg1)
	float startHighlight;		// the amount highlighted at the bar's start (CARGOBAR_SET_HIGHLIGHTS arg2)
	RGBA color;					// the amount's
	RGBA highlight;				// the highlighted parts' (drawn opaque; yellow)
	bool horizontal;
	bool mouseOver;
	bool hasTip;				// a tool tip is requested while the mouse is over the bar
	bool flash;					// (WIN_MOUSE_ENTER / WIN_MOUSE_LEAVE, as ButtonControl's flash; never read)
	bool frame;
	bool barVisible;			// (CARGOBAR_SET_INVISIBLE)
};

#endif // LANCER_INTERFACE_CARGOBARCONTROL_H
