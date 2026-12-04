#pragma once

#ifndef LANCER_INTERFACE_WINCONTROL_H
#define LANCER_INTERFACE_WINCONTROL_H

#include <cstdio>

#include "cmn/RGBA.h"
#include "Interface/Object3D.h"
#include "Interface/Win3D.h"

/*
 * Interface/WinControl.h
 *
 * The interface's control window: a window with a model, a mouse area and a
 * tool tip, hung on a hardpoint of its parent's model - the base of the
 * interface's controls (buttons, texts, frames, scroll bars ...) and of most
 * windows of the neural net and the HUD. Its create_* members make the
 * controls as its children.
 *
 * Controls talk through handle_message(message, arg1, arg2): the messages
 * below are the ones several kinds of control take or send (a control's own
 * are in its header). The notifications go from a control to its parent's
 * control with the control itself (as_control()) in arg1.
 */

class RichTextWin;
class UICycle;
class UIScroll;
struct ButtonControl;
struct CargoBarControl;
struct ScrollControl;
struct ShipViewControl;
struct StaticControl;
struct TextControl;
struct ToggleButtonControl;
struct UITextEdit;
struct WireButtonControl;
struct WireStaticControl;
class RichTextWireButtonControl;

// The messages of handle_message that several kinds of control share.
enum
{
	// Every control's (WinControl's own):
	WIN_HIDE				= 0x01,		// arg1: 1 hides the window, anything else shows it
	WIN_DISABLE				= 0x02,		// arg1: 0 makes the window active, anything else not
	WIN_SET_TOOLTIP			= 0x03,		// arg1: the tool tip's string resource (0: none)
	WIN_SET_MODEL			= 0x04,		// arg1 / arg2: the model's file and a material library (const char *)
	WIN_SET_POSITION		= 0x05,		// arg1: the position (const Vector *)
	WIN_SET_OFFSET			= 0x06,		// arg1: the model's offset (const Vector *); the model moved to it
	WIN_GET_OFFSET			= 0x07,		// arg1: gets the offset (Vector *)
	WIN_SET_ORIENTATION		= 0x08,		// arg1: the model's orientation (const Matrix *)
	WIN_SET_UNKNOWN2D2		= 0x09,		// arg1: unknown2D2 (not 0: true)
	WIN_GET_INSTANCE		= 0x0A,		// returns the model's engine instance (-1: none)
	WIN_GET_MODEL_FILE		= 0x0B,		// arg1: gets the model's file (char *), arg2: the size of the buffer

	// Taken by several kinds of control:
	WIN_SET_SELECTED		= 0x0C,		// arg1: drawn yellow (not 0) or not (buttons, frames, texts)
	WIN_SET_RENDER_FLAGS	= 0x19,		// arg1 / arg2: two flags each, in the low and the high word (static models:
										// no mesh / no wire, z enable / no colouring; ship views: wire frame shown;
										// cargo bars: the frame drawn while the high word of arg1 is 0)
	WIN_GET_COMMAND			= 0x2E,		// arg1: an int that gets the key map event the control sends when clicked
	WIN_SET_COLOR			= 0x33,		// arg1: a colour of its own (const RGBA *), used while arg2 is 1
	WIN_SET_DRAW_DISABLED	= 0x34,		// arg1: drawn (grey) while it is not active, or not
	WIN_SET_BLINK			= 0x51,		// arg1: blinking (not 0) or not

	// Taken by the vendors' windows (repair, ship trader, news, missions; gf/NavBar sends them):
	WIN_VENDOR_SHOW_AT		= 0x42,		// arg1: the window's offset (const Vector *); moved there (repair, news)
	WIN_VENDOR_CLOSE		= 0x4E,		// the window destroyed

	// Notifications to the parent's control (arg1: the control):
	WIN_MOUSE_OVER			= 0x25,		// the mouse is on the control (each time hit_test finds it)
	WIN_CLICKED				= 0x26,		// clicked (a button without a key map event)
	WIN_DOUBLE_CLICKED		= 0x27,
	WIN_PRESSED				= 0x28,		// a mouse button went down on it
	WIN_RELEASED_OUTSIDE	= 0x29,		// the mouse button was released off it
	WIN_DRAGGED_OUT			= 0x2A,		// the mouse left it while the button is held
	WIN_DRAGGED_IN			= 0x2B,		// and came back
	WIN_MOUSE_ENTER			= 0x2C,		// the mouse came onto it. To a button or frame: drawn blinking
	WIN_MOUSE_LEAVE			= 0x2D,		// the mouse left it. To a button or frame: not blinking
	WIN_HANDLES_TOOLTIP		= 0x4F		// the parent answers not 0 when it shows the control's tool tip itself
};

// The second base of WinControl (two slots nothing calls).
struct IDataViewOwner
{
	virtual void unknown00(unsigned int unknown1, unsigned int unknown2) = 0;
	virtual void unknown04(unsigned int unknown) = 0;
};

// A box's half extents (a control's mouse area).
struct WinSize : public Vector
{
	WinSize()
	{
	}

	WinSize(float x, float y, float z) : Vector(x, y, z)
	{
	}

	WinSize& operator=(const Vector& v)
	{
		Vector::operator=(v);
		return *this;
	}

	// From the model's bounding box: its first and third values, z 0. False
	// (unchanged) when the model has no instance.
	bool set(const Object3D* model);

	// The mouse (the direction from the camera) hits the box of these half
	// extents placed by the transform: the line from the camera crosses the
	// box's x plane within y and z, or its y plane within x and z, or its z
	// plane within x and y. Never when the extents are all 0.
	bool hit(const Transform& transform, const Vector& mouse) const;
};

struct WinControl : public Win3D, public IDataViewOwner
{
	WinControl();
	~WinControl() override;

	// ---- Win3D --------------------------------------------------------------

	WinControl* as_control() override
	{
		return this;
	}

	// The mouse on the mouse area (the box of size at the model, or at the
	// position plus the offset). The parent's control is told
	// (WIN_MOUSE_OVER), and the tool tip shown unless the parent does that.
	bool hit_test(const Vector& mouse) override;
	// The model (at the offset while attached) and the children moved too.
	void move_to(const Vector& position) override;
	// The model and the children turned too.
	void turn_to(const Matrix& orientation) override;
	// The model released, the children closed and deleted.
	void on_close() override;
	// The model (draw_model), the children, then post_draw().
	void draw() override;
	// While the control has the mouse capture every mouse event is its own;
	// otherwise whether the mouse is on it.
	bool on_mouse_button(const WinEvent* event) override;
	// WIN_COMMAND_SHOW (moved to the parent's position, shown) and
	// WIN_COMMAND_HIDE.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;

	// ---- WinControl ---------------------------------------------------------

	// The control's ini file: the keys of its [BaseFrame] section (mesh,
	// offset, mouse_size, no_z_enable, z_order, tooltip), then each further
	// section as a child window of the section's name and the type of its
	// class_name key (Win3D_CreateWindow with the reader as the param).
	virtual void read_ini(const char* file);
	// The control written to an open file as an ini section (nothing).
	virtual void write_ini(FILE* file);
	virtual void unknown78(unsigned int unknown);
	// The model's offset; the children's hardpoints moved by the change, the
	// control placed again.
	virtual void set_offset(const Vector& offset);
	// The control takes / gives up the mouse capture (hasCapture).
	virtual void capture_mouse();
	virtual void release_mouse();
	// The tool tip (toolTip) requested; hit_test calls it while the mouse is
	// on the control.
	virtual void show_tool_tip();
	// The hardpoints looked up again: each child control's, then the one the
	// control hangs on on its parent's model; the parent placed again.
	virtual void update_hardpoint();
	// A hardpoint of the control's model, moved by the offset (false: none -
	// the offset only).
	virtual bool get_hardpoint_transform(const char* hardpoint, Transform& transform);
	// The child control of the name (nullptr: none).
	virtual WinControl* find_child(const char* name);
	// The model (nothing if it is the one loaded), placed at the position plus
	// the offset; the hardpoints looked up again.
	virtual void set_model(const char* file, const char* materials);
	// Called at the end of draw() (nothing).
	virtual void post_draw();
	// The orientation / position of the hardpoint the control hangs on, if its
	// parent is a control and has one (identity / zero otherwise).
	virtual Matrix get_hardpoint_orientation();
	virtual Vector get_hardpoint_position();
	// A message (WIN_* above, and each control's own).
	virtual int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2);
	// The hardpoint's transform moved by the vector.
	virtual void move_hardpoint(const Vector& delta);
	// The control's name is the string.
	virtual bool has_name(const char* name);

	// ---- IDataViewOwner (nothing) ---------------------------------------------

	void unknown00(unsigned int unknown1, unsigned int unknown2) override;
	void unknown04(unsigned int unknown) override;
	using Win3D::unknown04;

	// WIN_HIDE with the value to each child control; the control hidden (true)
	// or shown.
	void set_hidden(bool hidden);
	// The model drawn (option 0x15) in the interface's colour, without the
	// depth test.
	void draw_model();

	// The controls as children: each makes a window of the control's type
	// under this one (Win3D_CreateWindow) and, if that worked, sets it up with
	// the other arguments - the ini keys of the control's section.
	ButtonControl* create_button_control(const char* name, const char* model, const char* mesh2, const char* sound,
		const char* eventName, const Vector& offset, const char* hardpoint, const Vector& size, bool noMeshRender,
		bool actionButton, bool noColorChange, bool zEnable, int toolTip, int toolTip2, int event);
	WireButtonControl* create_button(const char* name, const char* sound, const Vector& position, const Vector& size,
		bool white, bool zEnable, int toolTip, int command, int sides);
	WireStaticControl* create_wire_static(const char* name, const Vector& position, const Vector& size, bool white,
		bool zEnable, int toolTip, int sides);
	StaticControl* create_static(const char* name, const char* model, const Vector& position, const char* hardpoint,
		const Vector& size, bool zEnable, bool zclear, bool noMeshRender, bool noWireRender, bool noColoring,
		bool renderToWindow, bool noClearRender, int forceRadius, int rotationSpeed, bool enableRotation,
		const Vector& start);
	// A TextControl; hardpoint is the hardpoint it hangs on (nullptr: none),
	// unused is not read; topLeft: the position is the text box's upper left
	// corner (false: its centre).
	TextControl* create_text(const char* name, const char* font, const Vector& position, const char* hardpoint,
		float width, float height, float unused, int ids, int justification, int toolTip, bool topLeft);
	// A TextControl that is typed into (TextControl.cpp's EditControl).
	TextControl* create_edit(const char* name, const char* font, const Vector& position, const char* hardpoint,
		float width, float height, float unused, int ids, int justification, int toolTip);
	ScrollControl* create_scroll_control(const char* name, const char* backMesh, const Vector& backOffset,
		const char* backHp, const Vector& backMouse, bool backNoMeshRender, const char* nextbMesh,
		const Vector& nextbOffset, const char* nextbHp, const Vector& nextbMouse, bool nextbNoMeshRender,
		const char* prevbMesh, const Vector& prevbOffset, const char* prevbHp, const Vector& prevbMouse,
		bool prevbNoMeshRender, const char* thumbMesh, const Vector& thumbOffset0, const Vector& thumbOffset1,
		const char* thumbHp0, const char* thumbHp1, const Vector& thumbMouse, bool thumbNoMeshRender, int minRange,
		int maxRange, int pageSize, bool sliderBehavior, bool zEnable);
	ToggleButtonControl* create_toggle_button(const char* name, const char* model, const char* mesh2,
		const char* sound, const char* eventName, const Vector& offset, const char* hardpoint, const Vector& size,
		bool noMeshRender, bool actionButton, bool noColorChange, bool zEnable, int toolTip, int toolTip2);
	ShipViewControl* create_ship_view(const char* name, const Vector& rotSpeed, const Vector& offset,
		const Vector& ypr, const Vector& viewSize, const char* hardpoint, bool showRect, bool showWireframe,
		const RGBA& rectColor, const RGBA& wireColor);
	CargoBarControl* create_cargobar(const char* name, const char* model, const Vector& offset,
		const char* hardpointName, const Vector& mouseSize, bool horizontal, int labelIds, RGBA color,
		RGBA highlight);
	// A rich text of the size at the position; autoScrollBar: it gets a scroll
	// bar when the text needs one. (As shipped: the window is not tested.)
	RichTextWin* create_rich_text(const char* name, float width, float height, const Vector& position,
		bool autoScrollBar);
	// A scroll bar (UIScroll; its description - the ints as floats, step 1 -
	// is the factory's param) at the position, its position 0. It tells its
	// parent's control SCROLL_CHANGED; SCROLL_SET_RANGE sets its range.
	UIScroll* create_scroll(const char* name, const Vector& position, float width, float height, int first, int last,
		int page, bool horizontal);
	// The same as a UICycle (the scroll bar's two arrows only).
	UICycle* create_cycle(const char* name, const Vector& position, float width, float height, int first, int last,
		int page, bool horizontal);
	// An edit box of Interface/UIWin.h with the text.
	UITextEdit* create_text_edit(const char* name, const Vector& position, float width, float height,
		const wchar_t* text);
	// A frame button with an infocard's text.
	RichTextWireButtonControl* create_rich_text_button(const char* name, const char* sound, const Vector& position,
		const Vector& size, bool white, bool zEnable, int toolTip, unsigned int infocard, int command, int sides);

	// Where the control is: its position plus the offset.
	Vector get_position() const
	{
		return transform.translation + offset;
	}

	// A hardpoint of the parent's model (identity when the parent is no
	// control or has no such hardpoint).
	void get_parent_hardpoint(const char* name, Transform& hardpoint)
	{
		hardpoint.set_identity();
		if (parent != nullptr)
		{
			WinControl* control = parent->as_control();
			if (control != nullptr)
				control->get_hardpoint_transform(name, hardpoint);
		}
	}

	// A notification to the parent's control (arg1: this control).
	void notify_parent(unsigned int message, MsgArg arg2)
	{
		if (parent != nullptr)
		{
			WinControl* control = parent->as_control();
			if (control != nullptr)
				control->handle_message(message, reinterpret_cast<MsgArg>(as_control()), arg2);
		}
	}

	Object3D object;				// the control's model
	Vector offset;					// the model's offset from the control's position (set_offset, WIN_SET_OFFSET)
	WinSize size;					// the mouse area's half extents
	Vector mouseAreaOffset;			// the mouse area's centre from the control's position (hit_test)
	int toolTip;					// the tool tip's string resource (0: none)
	char modelFile[256];			// the model's file (set_model)
	char hardpoint[256];			// the parent's hardpoint the control hangs on
	bool hasCapture;				// the control has the mouse capture (capture_mouse)
	bool zEnable;					// the depth test is on while the model is drawn (ini no_z_enable)
	bool unknown2D2;				// (WIN_SET_UNKNOWN2D2)
	bool mouseAreaUnrotated;		// (true) hit_test tests the mouse area without the model's rotation
	// Where the owner created the control: the neural net's windows open from
	// it and close back to it, the HUD's texts reset their offset to it.
	Vector homePosition;
	Vector position;				// the control's position as move_to got it (0, 0, 10000)
	intptr_t userData1;				// a value of the owner's (NavBar: the string id and flags; the inventory: the row; trade: the icon control)
	intptr_t userData2;				// a value of the owner's (trade: the line or list the control belongs to)
	bool attached;					// (true) the model is at the position plus the offset
	Transform hardpointTransform;	// the hardpoint the control hangs on (get_hardpoint_transform)
	bool hardpointFound;
};

#endif // LANCER_INTERFACE_WINCONTROL_H
