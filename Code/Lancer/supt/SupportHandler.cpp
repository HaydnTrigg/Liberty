#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "cmn/Mouse.h"
#include "supt/Hotspot.h"
#include "supt/SupportHandler.h"

/*
 * supt/SupportHandler.cpp
 *
 * The mouse's way to the hotspots of the bases: the enabled hotspot under the
 * mouse is the current one, and it is told when the mouse enters it, leaves
 * it and clicks it. The key map's mouse events (USER_MOVE, USER_BUTTON0)
 * come here too.
 */

namespace
{
	int suspended = 0;					// SupportHandler_Set / Clear
	Hotspot* current = nullptr;			// the hotspot under the mouse
	bool active = false;				// the mouse is tracked
	POINT lastPoint = {};				// where it was last

	// The hotspot under the point becomes the current one: the old one is
	// left, the new one entered.
	void Track(const POINT* point)
	{
		active = true;
		lastPoint = *point;
		Hotspot* found;
		Hotspot::find(point, &found);
		if (found == current)
		{
			return;
		}

		if (current)
		{
			current->hot = false;
			current->notify(Hotspot::MOUSE_LEAVE, point);
		}
		current = found;
		if (current)
		{
			current->hot = true;
			current->notify(Hotspot::MOUSE_ENTER, point);
		}
	}

	// The mouse moved; the left button (a click while it went down).
	struct LocalHandler : public Event::Handler
	{
		LocalHandler()
		{
			add(USER_MOVE);
			add(USER_BUTTON0);
		}

		bool handle(int event) override
		{
			POINT point = MousePosition;
			switch (event)
			{
			case USER_MOVE:
			{
				const bool result = SupportHandler_MouseMove(&point);
				if (!result)
				{
					SupportHandler_MouseLeave();
				}
				return result;
			}

			case USER_BUTTON0:
				if (KeyMap_GetState()->down)
				{
					return SupportHandler_MouseButton(WM_LBUTTONDOWN, &point);
				}
				break;
			}
			return false;
		}
	};

	LocalHandler handler;
}

void SupportHandler_Init()
{
	active = false;
	current = nullptr;
	suspended = 0;
}

void SupportHandler_ResetHotspot()
{
	current = nullptr;
}

void SupportHandler_ReleaseHotspot(Hotspot* hotspot)
{
	if (hotspot == current)
	{
		current = nullptr;
	}
}

bool SupportHandler_MouseMove(const POINT* point)
{
	if (suspended)
	{
		return false;
	}
	Track(point);
	return current != nullptr;
}

void SupportHandler_MouseLeave()
{
	active = false;
	if (current)
	{
		const POINT point = {};
		current->hot = false;
		current->notify(Hotspot::MOUSE_LEAVE, &point);
	}
	current = nullptr;
}

bool SupportHandler_MouseButton(UINT message, const POINT* point)
{
	if (suspended)
	{
		return false;
	}
	Track(point);
	if (current == nullptr)
	{
		return false;
	}
	if (message == WM_LBUTTONDOWN)
	{
		current->notify(Hotspot::MOUSE_CLICK, point);
	}
	return true;
}

void SupportHandler_Update(float dt)
{
	if (active)
	{
		SupportHandler_MouseMove(&lastPoint);
	}
}

void SupportHandler_Set()
{
	suspended = 1;
}

void SupportHandler_Clear()
{
	suspended = 0;
}

bool SupportHandler_KeyDown(UINT window, WPARAM wparam, LPARAM lparam)
{
	return false;
}

bool SupportHandler_KeyUp(UINT window, WPARAM wparam, LPARAM lparam)
{
	return false;
}

bool SupportHandler_Unknown04(UINT window, UINT message, UINT wparam)
{
	return false;
}
