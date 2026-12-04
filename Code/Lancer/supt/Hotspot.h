#pragma once

#ifndef LANCER_SUPT_HOTSPOT_H
#define LANCER_SUPT_HOTSPOT_H

#include <windows.h>

#include <Common/Rect.h>

/*
 * supt/Hotspot.h
 *
 * A rectangle of the screen that reports the mouse to the object that owns it
 * (supt/Hotspot.cpp; gf/ObjectDeformable's CharacterHotspot derives from it,
 * around a character's projection). Every hotspot is in a list of all of them;
 * supt/SupportHandler finds the one under the mouse and notifies it.
 */

class SupportObject;
struct ICamera;

class Hotspot
{
public:
	// The events notify passes on.
	enum MouseEvent : int
	{
		MOUSE_ENTER = 1,
		MOUSE_LEAVE = 2,
		MOUSE_CLICK = 3,
	};

	Hotspot();
	virtual ~Hotspot();

	// To the owner's on_hotspot_enter / on_hotspot_leave / on_hotspot_click.
	void notify(int event, const POINT* point);

	// The rectangle around the target's projection (none when it is off the
	// screen).
	void update_rect(ICamera* camera);

	// The enabled hotspot under the point nearest its centre (false: none).
	static bool find(const POINT* point, Hotspot** found);

	// Warns of the hotspots not freed; true if there are none.
	static bool report_leaks();

	Rect get_rect() const
	{
		return rect;
	}

	SupportObject* owner;				// the events go to
	int id;								// passed with them (-1)
	bool enabled;
	bool hot;							// the mouse is over it (supt/SupportHandler)
	Rect rect;							// on the screen
	SupportObject* target;				// the object it follows (update_rect)
	bool offscreen;
};

#endif // LANCER_SUPT_HOTSPOT_H
