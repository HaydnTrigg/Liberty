#pragma once

#ifndef LANCER_INTERFACE_STATICCONTROL_H
#define LANCER_INTERFACE_STATICCONTROL_H

#include "cmn/EngineCamera.h"
#include "cmn/RGBA.h"
#include "Interface/WinControl.h"

/*
 * Interface/StaticControl.h
 *
 * A model shown in the interface (a control without a function of its own:
 * frames, backgrounds, pictures), optionally turning (yaw, its speed per
 * second) or drawn into a pane of its own (render_to_window: the model's box
 * projected through the interface camera, the model moved to the pane's
 * camera). WinControl::create_static makes one (init); a window section
 * gives the keys to setup().
 */

// StaticControl's messages (handle_message; WIN_SET_SELECTED and
// WIN_SET_RENDER_FLAGS are taken as well).
enum
{
	STATIC_SET_ROLL				= 0x0D,		// arg1: the angle (a float's bits; the instance turned by the change)
	STATIC_GET_ROLL				= 0x0E,		// returns the angle (a float's bits)
	STATIC_SET_PITCH			= 0x0F,
	STATIC_GET_PITCH			= 0x10,
	STATIC_SET_YAW				= 0x11,
	STATIC_GET_YAW				= 0x12,
	STATIC_SET_INSTANCE			= 0x17,		// arg1: an engine instance as the model (no rotation, at the offset)
	STATIC_SET_COLORS			= 0x18,		// arg1 / arg2: the model's / the wire's colour (const RGBA *)
	STATIC_CLICKED				= 0x1A,		// (to the parent's control, arg1 the control) clicked
	STATIC_DOUBLE_CLICKED		= 0x1B,
	STATIC_ENABLE_ROTATION		= 0x1C,		// arg1: 1 turns; otherwise the orientation is reset
	STATIC_SET_FORCE_RADIUS		= 0x4D		// arg1: the model's radius on the screen (unsigned)
};

struct StaticControl : public WinControl
{
	StaticControl();

	void move_to(const Vector& position) override;
	void turn_to(const Matrix& orientation) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: the window section's INI_Reader, or 0
	void update() override;
	void draw() override;
	bool on_mouse_button(const WinEvent* event) override;
	void show_tool_tip() override;						// the tool tip placed at the model
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// WinControl::create_static's set-up.
	void init(const char* model, const Vector& position, const char* hardpoint, const Vector& size, bool zEnable,
		bool zclear, bool noMeshRender, bool noWireRender, bool noColoring, bool renderToWindow, bool noClearRender,
		int forceRadius, int rotationSpeed, bool enableRotation, const Vector& start);

	float roll;					// the angles applied (turn_to), radians
	float pitch;
	float yaw;
	Vector start;				// starting_yaw_pitch_roll (x yaw, y pitch, z roll)
	bool noMeshRender;			// no_mesh_render
	bool noWireRender;			// no_wire_render
	bool noColoring;			// no_coloring: the mesh drawn white
	bool selected;				// (WIN_SET_SELECTED; not read)
	bool customColors;			// STATIC_SET_COLORS: the colours below, else colorLightBlue
	bool enableRotation;		// enable_rotation
	bool noClearRender;			// no_clear_render (true; not read)
	bool renderToWindow;		// render_to_window
	bool zclear;				// zclear: the mesh drawn over everything (the depth test always passes)
	EngineCamera camera;		// render_to_window's camera
	RGBA meshColor;
	RGBA wireColor;				// (grey while the control is not active)
	float forceRadius;			// force_radius (0: the model's own scale)
	float rotationSpeed;		// rotation_speed, radians per second
};

#endif // LANCER_INTERFACE_STATICCONTROL_H
