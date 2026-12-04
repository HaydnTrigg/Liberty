#pragma once

#ifndef LANCER_SPACE_HUD_TARGET_BASE_H
#define LANCER_SPACE_HUD_TARGET_BASE_H

#include <Common/BaseWatcher.h>
#include <Common/IObjRW.h>
#include <x86math/3dMath.h>

#include "cmn/CachedWire.h"
#include "Interface/ButtonMover.h"
#include "Interface/Event.h"
#include "Interface/WinControl.h"
#include "space/GameCamera.h"
#include "space/GameObject.h"
#include "space/HUDItem.h"
#include "space/InstanceBox.h"

/*
 * space/HUD_Target_Base.h
 *
 * The base of the HUD's target and status windows (space/HUD_Target.h,
 * space/HUD_Status.h): the view of a ship - its wireframe, through a camera of
 * its own, in a rectangle of the window - with the sub-object under the mouse
 * picked and named in a tool tip, and the window opened and closed by its
 * open button (the buttons moved and the frame scaled: ButtonMover,
 * ButtonScaler).
 *
 * set_object, toggle, set_buttons, draw_view, show_names and object_changed
 * are the windows' own slots; the base's bodies of all but set_object are
 * empty.
 */

class CEquip;
struct Win3D;

// How long the windows' buttons move and their frames scale (seconds).
inline constexpr float HUD_WINDOW_MOVE_TIME = 0.3f;

class HUD_Target_Base : public HUDItem, public WinControl, public ButtonMover, public Event::Handler
{
public:
	HUD_Target_Base();

	// ButtonMover: the buttons' move done; shown flips.
	void MoveDone() override;

	// Win3D / WinControl: each frame the moves, and the pick while the window
	// is open; a point on the window (the view's rectangle too); drawn; a
	// click on the open button toggles the window.
	void update() override;
	bool hit_test(const Vector& mouse) override;
	void draw() override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The object shown (a simple object of the client's database, by the
	// object's id): when it changed, the view framed around its model and its
	// wireframe made; the wireframe cleared without one.
	virtual void set_object(IObjRW* object);
	virtual void toggle();									// the window opened or closed
	virtual void set_buttons(bool on);
	virtual void draw_view();
	virtual void show_names();
	virtual void object_changed();

	// The object shown and the object watched (HUDItem's target) as the
	// client's objects.
	GameObject* view_object() const
	{
		return static_cast<GameObject*>(viewObject.get());
	}

	GameObject* watched_object() const
	{
		return static_cast<GameObject*>(HUDItem::target.get());
	}

	// A control of the window moved to the offset (WIN_SET_OFFSET).
	static void set_control_offset(WinControl* control, const Vector& offset)
	{
		control->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
	}

	// The view's centre and radius from the box around the ship's model.
	void frame_ship()
	{
		if (viewObject.get())
		{
			InstanceBox box;
			const Transform& frame = viewObject.get()->get_transform();
			box.set(viewObject.get()->get_index(), frame, false);
			box.get_sphere(center);
			float width = box.max.x - box.min.x;
			float depth = box.max.z - box.min.z;
			radius = (width > depth ? width : depth) * 0.5f;
		}
	}

	// The wireframe's parts of the ship's collision groups and of its
	// attached equipment marked (the groups' alone, the equipment's with their
	// children).
	void mark_wire_parts();

	// The wireframe's parts of the ship's collision groups / attached
	// equipment shown, coloured by their damage; the picked one blinks.
	void show_group_parts();
	void show_equipment_parts();

	// The marked parts of the wireframe hidden, then the groups' and the
	// equipment's shown.
	void show_wire_parts();

	// The view of the ship shown set: the camera's pane the window's
	// rectangle moved across by a share of the screen's width; the camera
	// placed from the watched ship towards the one shown ('turned': along the
	// view's own axis instead).
	void set_view(bool turned, float shift);
	void look_from_target(float distance);
	void place_view(Transform& view, float distance);

	// The sub-object under the mouse picked and its tool tip asked for.
	void pick_under_mouse();

	// The sub-object of the ship shown under a point of the window (pixels;
	// SUBOBJ_ID_NONE: none) and how many of its kind there are; the string
	// resource of its name (0: none).
	unsigned int pick_sub_object(int x, int y, unsigned short& id, int& count);

	// The target's equipment of the sub-object (nullptr: none, or not a ship).
	CEquip* get_equipment(unsigned short id);

	float radius;							// the view's: half the box's larger width (x or z)
	Vector center;							// the view's: the box's, in the ship's frame
	Watcher<IObjRW> viewObject;				// the ship shown
	CachedWire wire;						// its wireframe
	unsigned short pickedSubObj;			// the sub-object picked (SUBOBJ_ID_NONE: none; it blinks)
	GameCamera camera;						// the view of the ship shown
	bool viewSet;							// the view is set (set_view; pick_sub_object picks only then)
	Vector viewCenter;						// the view's rectangle: its centre (interface space)
	float viewHalfWidth;
	float viewHalfHeight;
	WinControl* openButton;					// moved by the toggle from openPosition
	WinControl* frameWindow;				// scaled by the toggle
	bool shown;								// the window is open
	Vector openPosition;					// the open button's position
};

#endif // LANCER_SPACE_HUD_TARGET_BASE_H
