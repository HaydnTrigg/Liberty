#pragma once

#ifndef LANCER_INTERFACE_BUTTONCONTROL_H
#define LANCER_INTERFACE_BUTTONCONTROL_H

#include <string>

#include "cmn/RGBA.h"
#include "Interface/WinControl.h"

/*
 * Interface/ButtonControl.h
 *
 * The interface's buttons: a model, or an icon of the button montages
 * (interface\ButtonMontage.ini) drawn as a billboard, that tells its
 * parent's control what the mouse does with it and sends its key map event
 * (or WIN_CLICKED) when it is clicked. ToggleButtonControl has two states
 * that each click changes. WinControl::create_button_control and
 * create_toggle_button make them (init); a window section gives the keys to
 * setup(). The icons are drawn in one batch (ButtonControl_Load before the
 * windows are drawn, ButtonControl_Flush after them).
 */

struct Shape;

// ButtonControl's own messages (handle_message; it takes WIN_SET_SELECTED,
// WIN_MOUSE_ENTER / WIN_MOUSE_LEAVE - drawn blinking or not -,
// WIN_GET_COMMAND, WIN_SET_COLOR, WIN_SET_DRAW_DISABLED and WIN_SET_BLINK
// as well, and sends its parent's control the notifications WIN_CLICKED ...
// WIN_MOUSE_LEAVE).
enum
{
	BUTTON_SET_NO_MESH_RENDER	= 0x32,		// arg1: the model is not drawn (not 0), its wire frame is
	BUTTON_SET_DRAW_WIRE		= 0x35,		// arg1: the wire frame drawn over the model
	BUTTON_SET_ROTATE			= 0x36		// arg1: 1 turns the model while the mouse is over it
};

// ToggleButtonControl's messages (it takes WIN_SET_OFFSET too).
enum
{
	TOGGLE_GET_STATE			= 0x2F,		// arg1: an int that gets the state
	TOGGLE_SET_STATE			= 0x30,		// arg1: 0 sets state 1, anything else state 0
	TOGGLE_SET_SOUNDS			= 0x31,		// arg1 / arg2: the sounds of the two states (const char *; nullptr: kept)
	TOGGLE_CHANGED				= 0x30		// (to the parent's control, arg1 the button) arg2: the new state
};

// An icon of the button montages: a square of one of the montage textures
// (interface\ButtonMontage.ini's "name = [scale]" lines of a [Montage]
// section; the textures are interface\ButtonTextures.ini's shapes).
struct ButtonIcon
{
	ButtonIcon(const char* name, float u, float v, float size, Shape* shape, float scale) : name(name), u(u), v(v),
		size(size), shape(shape), scale(scale)
	{
	}

	std::string name;
	float u;					// the square's upper left corner on the texture
	float v;
	float size;					// its size (1 / the icons per row)
	Shape* shape;				// the montage's texture (nullptr: none)
	float scale;				// the radius the icon is drawn with (0: the button's model's)
};

// An icon as a billboard of the "buttons" quad group at a position of the
// interface's space (orientation: 1 mirrored left to right, 2 upside down, 3
// both); false if there is no icon or it has no texture.
bool ButtonControl_DrawIcon(const ButtonIcon* icon, const Vector& position, const RGBA& color, float size,
	int orientation, float angle);
void ButtonControl_Load();						// the montages read (once)
void ButtonControl_Flush();						// the icons added so far drawn (over everything)
void ButtonControl_Unload();					// (at the end)
ButtonIcon* ButtonControl_FindIcon(std::string name);	// the icon of the name (nullptr: none)

struct ButtonControl : public WinControl
{
	ButtonControl();

	~ButtonControl() override
	{
		if (pressed)
			Win3D_ReleaseCapture(this);
	}

	void move_to(const Vector& position) override;
	void turn_to(const Matrix& orientation) override;
	bool setup(Win3D* parent, MsgArg param) override;	// param: the window section's INI_Reader, or 0
	void update() override;
	void draw() override;
	void on_mouse_enter(const Vector& mouse) override;
	void on_mouse_leave(const Vector& mouse) override;
	bool on_mouse_button(const WinEvent* event) override;
	void show_tool_tip() override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// Clicked: the key map event sent, or - without one - WIN_CLICKED to the
	// parent's control.
	virtual void click();

	// WinControl::create_button_control's set-up (the keys of setup()).
	// eventName ("tractor", "next", "prev", "next_subtarget",
	// "prev_subtarget") gives the event and its tool tip; toolTip / toolTip2 /
	// event are stored after it.
	void init(const char* model, const char* mesh2, const char* sound, const char* eventName, const Vector& offset,
		const char* hardpoint, const Vector& size, bool noMeshRender, bool actionButton, bool noColorChange,
		bool zEnable, int toolTip, int toolTip2, int event);
	void set_unknown335(bool value);

	// The icon of the model file's name, if the montages have one.
	void find_icon();
	// The mouse came onto / left the button: the parent's control told.
	void notify_enter();
	void notify_leave();

	int toolTip2;				// tooltip2 (ToggleButtonControl: the tool tip of state 1)
	bool hover;					// the mouse is over it (on_mouse_enter / on_mouse_leave)
	bool flash;					// drawn in the blinking colour (WIN_MOUSE_ENTER / WIN_MOUSE_LEAVE)
	bool inside;				// held, and the mouse is on it
	bool actionButton;			// action_button
	bool pressed;				// held (it has the mouse capture)
	bool noColorChange;			// no_color_change: the model drawn white
	bool selected;				// drawn yellow (WIN_SET_SELECTED; cleared while the button is not active)
	bool doubleClick;			// the press was a double click
	bool noMeshRender;			// no_mesh_render
	bool enabled;				// (true) takes the mouse's events
	bool pressHighlight;		// (true) drawn yellow while inside
	bool hoverBlink;			// (true) drawn in the blinking colour while the mouse is over it
	bool drawDisabled;			// drawn although it is not active (WIN_SET_DRAW_DISABLED)
	bool rotate;				// the model turns while the mouse is over it (BUTTON_SET_ROTATE)
	bool blink;					// shown and hidden by turns (WIN_SET_BLINK)
	bool blinkOff;				// hidden now
	bool unknown335;			// (set_unknown335; ToggleButtonControl: true)
	bool useCustomColor;		// (WIN_SET_COLOR)
	bool drawWire;				// the wire frame drawn too (BUTTON_SET_DRAW_WIRE)
	ButtonIcon* icon;			// the montages' icon of the model file's name (nullptr: none)
	float angle;				// the model's yaw while it turns, degrees
	float rotationSpeed;		// degrees per second (180)
	float blinkTimer;
	DWORD wireColor;			// the colour the wire frame was drawn with this frame (0: not drawn)
	int event;					// the key map event sent when clicked (0: none)
	std::string mesh2;			// mesh2 (ToggleButtonControl's model of state 1)
	std::string sound;			// button_sound
	RGBA customColor;
	int soundId;				// the interface sound of button_sound (-1: none of them)
};

// A button with two states, changed by each click (state 1 shows the model
// of mesh2 and tooltip2).
struct ToggleButtonControl : public ButtonControl
{
	void move_to(const Vector& position) override;
	void turn_to(const Matrix& orientation) override;
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void draw() override;
	bool on_mouse_button(const WinEvent* event) override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;
	void click() override;

	// ButtonControl::init without an event, then the second model.
	void init(const char* model, const char* mesh2, const char* sound, const char* eventName, const Vector& offset,
		const char* hardpoint, const Vector& size, bool noMeshRender, bool actionButton, bool noColorChange,
		bool zEnable, int toolTip, int toolTip2);

	Object3D object2;			// the model of mesh2
	int state;					// (0 / 1)
	std::string soundOn;		// the sound of a click in state 0 (button_sound; TOGGLE_SET_SOUNDS)
	std::string soundOff;		// the sound of a click in state 1
	int soundOnId;				// their interface sounds (-1: none)
	int soundOffId;
};

// A button with a rich text (only its factory is used; nothing reads the two
// members: an empty list).
class RichTextButtonControl : public ButtonControl
{
public:
	RichTextButtonControl() : head(nullptr), tail(&head)
	{
	}

	void* head;
	void** tail;
};

#endif // LANCER_INTERFACE_BUTTONCONTROL_H
