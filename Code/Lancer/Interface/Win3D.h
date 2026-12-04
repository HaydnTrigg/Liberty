#pragma once

#ifndef LANCER_INTERFACE_WIN3D_H
#define LANCER_INTERFACE_WIN3D_H

#include <cstdint>

#include <Common/TString.h>
#include <x86math/3dMath.h>

/*
 * Interface/Win3D.h
 *
 * The windows of the game's interface: every window of the HUD, the neural
 * net and the menus is a Win3D, a node of a tree of windows placed in the
 * interface camera's space (Interface/Win3D.cpp keeps the camera, the list of
 * the open windows and the window factories, and passes the user's events on).
 *
 * A window is made by the factory of its type (Win3D_CreateWindow,
 * Interface/WinFactory.h), which calls setup() with the parent and a value
 * of the type's own (a description, an INI_Reader, or 0). on_close() runs
 * before the window is deleted. Every frame the open top windows are updated
 * (update() while active, update_disabled() otherwise; each passes it on to
 * its children) and the visible ones drawn (draw()). The mouse goes to the
 * window under it - hit_test() decides - or to the window that has the
 * capture; the keys to the window that has the focus, else to every window
 * until one takes them.
 *
 * The windows' virtual functions are overridden by every window of the game;
 * the slots whose meaning is not known are unknownXX (XX: their place in the
 * vtable). WinControl (Interface/WinControl.h) adds the controls' slots.
 */

struct ICamera;
struct EngineCamera;
struct WinControl;

// A node of a tree: the parent, the next sibling and the first child.
template <class T>
struct LinkTree
{
	LinkTree() : parent(nullptr), next(nullptr), child(nullptr)
	{
	}

	// A child put at the end of the children.
	void link(T* item)
	{
		T* last = nullptr;
		T* node = child;
		while (node != nullptr)
		{
			last = node;
			node = node->next;
		}
		if (last != nullptr)
		{
			last->next = item;
			item->next = node;
		}
		else
		{
			item->next = child;
			child = item;
		}
	}

	// A child taken out of the children.
	void unlink(T* item)
	{
		T* last = nullptr;
		for (T* node = child; node != nullptr; node = node->next)
		{
			if (node == item)
			{
				if (last != nullptr)
					last->next = node->next;
				else
					child = node->next;
				return;
			}
			last = node;
		}
	}

	T* parent;
	T* next;
	T* child;
};

// A mouse button's event (on_mouse_button).
struct WinEvent
{
	int key;			// the key map's button key (KEY_BUTTON0 = -1: the left button)
	int type;			// WINEVENT_*
};

// WinEvent::type
enum
{
	WINEVENT_RELEASED		= 1,
	WINEVENT_PRESSED		= 2,
	WINEVENT_DOUBLE_CLICKED	= 3
};

// A key's event as the windows get it (on_key): the key map's state.
struct WinKey
{
	WinKey() : up(false), down(false), shift(false), control(false), alt(false)
	{
	}

	bool up;
	bool down;
	bool shift;
	bool control;
	bool alt;
};

// An argument of the windows' messages: handle_command, WinControl's
// handle_message and whatever passes their arguments on. Pointer-sized, as
// Win32's WPARAM: an argument is as often a pointer (a control, a text, a
// vector) as a number or a flag.
typedef uintptr_t MsgArg;

// The commands of handle_command that the interface's own windows know.
// (ListBox's, the scroll bar's and the text buttons' are in their headers.)
enum
{
	WIN_COMMAND_SHOW		= 0xEF01,	// (WinControl) shown at its parent's position
	WIN_COMMAND_HIDE		= 0xEF02	// (WinControl) hidden
};

struct Win3D;

// ---- Interface/Win3D.cpp: what the windows' own members use -------------

extern int win3DCount;				// the windows constructed and not destroyed

// Put on the list of the open windows.
bool Win3D_Open(Win3D* window);
// Closed: the focus, capture and mouse-over dropped if they are it, taken out
// of its parent, off the open windows at the next update (false: it was not
// open). A window is closed once.
bool Win3D_Close(Win3D* window);
// Taken out of the old parent's children, put at the end of the new one's.
void Win3D_SetParent(Win3D* window, Win3D* parent);

struct Win3D : public LinkTree<Win3D>
{
	Win3D() : type(nullptr), nextCapture(nullptr), active(false), visible(false), closed(false), pickable(true),
		zOrder(0), pickOrder(0), layer(0)
	{
		win3DCount++;
	}

	virtual ~Win3D()
	{
		win3DCount--;
		Win3D::on_close();
	}

	virtual bool unknown04(unsigned int unknown1, unsigned int unknown2)	// false
	{
		return false;
	}

	// The window as a control (nullptr: it is none).
	virtual WinControl* as_control()
	{
		return nullptr;
	}

	// The window is below the other one in the tree.
	virtual bool is_descendant_of(Win3D* window)
	{
		if (parent == window)
			return true;
		if (parent != nullptr)
			return parent->is_descendant_of(window);
		return false;
	}

	// The mouse is on the window. The argument is the direction from the
	// interface camera to the mouse (Win3D_GetMousePosition).
	virtual bool hit_test(const Vector& mouse)
	{
		return false;
	}

	virtual void move_to(const Vector& position)
	{
		transform.translation = position;
	}

	// The window can be at the position (ShipViewControl: its pane lies on the
	// screen there).
	virtual bool can_place_at(const Vector& position)
	{
		return true;
	}

	virtual void turn_to(const Matrix& orientation)
	{
		static_cast<Matrix&>(transform) = orientation;
	}

	// The window placed: the orientation, then the position. (A page's
	// windows size themselves to the box their description gives here.)
	virtual void place(const Transform& transform)
	{
		turn_to(transform);
		move_to(transform.translation);
	}

	// The set-up after the factory made the window: linked under the parent,
	// opened, active and visible. param is the window type's own (a
	// description, an INI_Reader, or 0). False: the window is deleted.
	virtual bool setup(Win3D* parent, MsgArg param)
	{
		Win3D_SetParent(this, parent);
		Win3D_Open(this);
		closed = false;
		active = true;
		visible = true;
		return true;
	}

	// Before the window is deleted: hidden, the children closed, taken off the
	// open windows (Win3D_Close).
	virtual void on_close()
	{
		active = false;
		visible = false;
		for (Win3D* window = child; window != nullptr; window = window->next)
			window->on_close();
		Win3D_Close(this);
	}

	// Every frame while active: each child's update() while it is active, its
	// update_disabled() otherwise.
	virtual void update()
	{
		Win3D* window = child;
		while (window != nullptr)
		{
			Win3D* next = window->next;
			if (window->active)
				window->update();
			else
				window->update_disabled();
			window = next;
		}
	}

	// Every frame while not active: the children's that are not active either.
	virtual void update_disabled()
	{
		for (Win3D* window = child; window != nullptr; window = window->next)
		{
			if (!window->active)
				window->update_disabled();
		}
	}

	// The window drawn: its visible children, in their order
	// (Interface/Win3D.cpp).
	virtual void draw();

	// The mouse is over the window (each time it moves) / came onto it / left
	// it. The argument is hit_test's.
	virtual void on_mouse_over(const Vector& mouse)
	{
	}

	virtual void on_mouse_enter(const Vector& mouse)
	{
	}

	virtual void on_mouse_leave(const Vector& mouse)
	{
	}

	virtual void unknown44()
	{
	}

	// The mouse wheel turned (true: taken).
	virtual bool on_mouse_wheel(int delta)
	{
		return false;
	}

	// A mouse button went down or up on the window, or anywhere while it has
	// the capture (true: taken). The default passes it on to the parent.
	virtual bool on_mouse_button(const WinEvent* event)
	{
		if (parent != nullptr)
			return parent->on_mouse_button(event);
		return false;
	}

	// A key went down or up (true: taken).
	virtual bool on_key(int key, const WinKey& state)
	{
		return false;
	}

	// (false)
	virtual bool unknown54(unsigned int unknown1, unsigned int unknown2, unsigned int unknown3, unsigned int unknown4)
	{
		return false;
	}

	// A character was typed: the WM_CHAR message's wParam and lParam (true:
	// taken).
	virtual bool on_char(unsigned int wParam, long lParam)
	{
		return false;
	}

	// A command from a child window, or one for every open window
	// (Win3D_Broadcast). True: taken.
	virtual bool handle_command(int command, MsgArg arg1, MsgArg arg2)
	{
		return false;
	}

	virtual void unknown60(unsigned int unknown)		// passed on to each child
	{
		for (Win3D* window = child; window != nullptr; window = window->next)
			window->unknown60(unknown);
	}

	virtual float unknown64()							// 1
	{
		return 1.0f;
	}

	virtual float unknown68()							// 1
	{
		return 1.0f;
	}

	// The window's order among the windows under the mouse (0: how deep it is
	// in the tree).
	virtual int get_pick_order()
	{
		return pickOrder;
	}

	// Updated and drawn, or neither.
	void show()
	{
		active = true;
		visible = true;
	}

	void hide()
	{
		active = false;
		visible = false;
	}

	const char* type;			// the factory's type name
	TString<32> name;
	Win3D* nextCapture;			// the window that had the mouse capture before this one (Win3D_SetCapture)
	Transform transform;
	bool active;				// updated through update() (else update_disabled()); takes the mouse
	bool visible;				// drawn, and found by the mouse
	bool closed;				// Win3D_Close was called
	bool pickable;				// (true) the mouse finds only windows that have it
	unsigned int zOrder;		// the order the windows are drawn in (0: at once); ini z_order
	unsigned int pickOrder;		// get_pick_order's
	unsigned int layer;			// the windows of a frame are drawn layer by layer (0 - 7)
};

// ---- Interface/Win3D.cpp ------------------------------------------------

// While it is set (the neural net's dialogs count it up and down) only the
// modal window is updated: the first open one whose control has the mouse
// capture (Win3D_HasCapture).
extern int win3DModalCount;
extern bool neuroNetDialogOpen;		// a dialog of the neural net is open (the game's keys are off)
extern EngineCamera interfaceCamera;	// the camera the interface is seen through

// At the start: the camera for a screen of the size, the mouse's cursors,
// the frames' lines, the interface's materials. At the end: every window
// closed, the model cache and the materials released.
void Win3D_Init(int width, int height);
void Win3D_Shutdown();
// The screen's size changed: the camera's pane.
void Win3D_Resize(int width, int height);

// Every frame: the blinking, the tool tip and the rollover, the window under
// the mouse, the windows updated, the closed ones dropped.
void Win3D_Update(double dt);
// Every frame: the visible top windows drawn, in their layers and order, then
// the buttons' icons, the frames' lines, the fonts, the IME and the mouse.
void Win3D_Draw();
// The render states of the interface's drawing, and back.
void Win3D_BeginDraw();
void Win3D_EndDraw();
// A window's children drawn (what Win3D::draw does).
void Win3D_DrawChildren(Win3D* window);

// The window made by the factory of the type (Interface/WinFactory.h),
// named, under the parent; param goes to its setup() (nullptr: no factory of
// the type, or the set-up failed).
Win3D* Win3D_CreateWindow(const char* name, const char* type, Win3D* parent, MsgArg param);

// A window, its children first, closed and deleted.
inline void Win3D_Destroy(Win3D* window)
{
	if (window != nullptr)
	{
		Win3D* child = window->child;
		while (child != nullptr)
		{
			Win3D* next = child->next;
			Win3D_Destroy(child);
			child = next;
		}
		window->on_close();
		delete window;
	}
}

// The open window of the name / an open window of the type (no case;
// nullptr: none); the first of the open windows.
Win3D* Win3D_Find(const char* name);
Win3D* Win3D_FindByType(const char* type);
Win3D* Win3D_GetFirst();

// The window that gets the keys (nullptr: every window until one takes them).
void Win3D_SetFocus(Win3D* window);
// The window gets the mouse's events until it gives the capture up; the
// window that had it before gets it back then.
void Win3D_SetCapture(Win3D* window);
void Win3D_ReleaseCapture(Win3D* window);
Win3D* Win3D_GetCapture();
// An open window's control has the mouse capture (WinControl::hasCapture).
bool Win3D_HasCapture();

// The command to every open window until one takes it.
bool Win3D_Broadcast(int command, MsgArg arg1, MsgArg arg2);

ICamera* Win3D_GetCamera();					// interfaceCamera
Win3D* Win3D_GetMouseOver();				// the window under the mouse
Vector Win3D_GetMousePosition();			// the direction from the camera to the mouse

// The blinking of the interface (Interface/Colors.h's BlinkColor): its state,
// the part of the state's time that has passed (0 - 1), and a new start.
bool Win3D_GetBlink();
float Win3D_GetBlinkTime();
void Win3D_ResetBlink();

#endif // LANCER_INTERFACE_WIN3D_H
