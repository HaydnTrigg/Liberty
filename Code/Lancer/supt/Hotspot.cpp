#include <Core/Immortal.h>
#include <math.h>

#include <list>

#include <Common/Common.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include "supt/Hotspot.h"
#include "supt/SupportHandler.h"
#include "supt/SupportObject.h"

/*
 * supt/Hotspot.cpp
 *
 * The hotspots and the list of all of them: rectangles of the screen (a
 * character's around its projection) that supt/SupportHandler finds under
 * the mouse and notifies.
 */

namespace
{
	// Every hotspot, from its construction to its destruction (made on its
	// first use).
	std::list<Hotspot*>& Hotspots()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<std::list<Hotspot*>> hotspotsStorage;
		static std::list<Hotspot*>& hotspots = hotspotsStorage;
		return hotspots;
	}
}

Hotspot::Hotspot()
{
	owner = nullptr;
	id = -1;
	enabled = false;
	hot = false;
	rect.init(0, 0, 0, 0);
	Hotspots().push_back(this);
}

Hotspot::~Hotspot()
{
	SupportHandler_ReleaseHotspot(this);
	Hotspots().remove(this);
}

void Hotspot::notify(int event, const POINT* point)
{
	if (owner == nullptr)
	{
		return;
	}

	switch (event)
	{
	case MOUSE_ENTER:
		owner->on_hotspot_enter(id, point);
		break;
	case MOUSE_LEAVE:
		owner->on_hotspot_leave(id, point);
		break;
	case MOUSE_CLICK:
		owner->on_hotspot_click(id, point);
		break;
	}
}

void Hotspot::update_rect(ICamera* camera)
{
	const Vector position = DALib::Engine->get_position(target->get_instance());
	float x, y, radius, depth;
	if (get_projected_bounding_sphere(camera, position, 1.0f, x, y, radius, depth))
	{
		offscreen = false;
		const int left = static_cast<int>(floor(x - radius * (1.2f * 0.5) + 0.5));
		const int top = static_cast<int>(floor(y - radius + 0.5));
		const int width = static_cast<int>(floor(radius * 1.2f + 0.5));
		const int height = static_cast<int>(floor(radius * 2 + 0.5));
		rect = Rect(left, top, width, height);
	}
	else
	{
		offscreen = true;
		rect = Rect();
	}
}

bool Hotspot::find(const POINT* point, Hotspot** found)
{
	Hotspot* best = nullptr;
	float best_distance = 0.0f;
	for (Hotspot* hotspot : Hotspots())
	{
		if (!hotspot->enabled || !hotspot->rect.point_is_inside(point->x, point->y))
		{
			continue;
		}

		// The distance from the centre in units of the rectangle's size.
		int cx, cy;
		hotspot->rect.get_center(&cx, &cy);
		float distance = 1.0f;
		const int width = hotspot->rect.width();
		const int height = hotspot->rect.height();
		if (width > 0 && height > 0)
		{
			const float dx = static_cast<float>(point->x - cx) / width;
			const float dy = static_cast<float>(point->y - cy) / height;
			distance = dx * dx + dy * dy;
		}
		if (best == nullptr || distance < best_distance)
		{
			best_distance = distance;
			best = hotspot;
		}
	}

	*found = best;
	return best != nullptr;
}

bool Hotspot::report_leaks()
{
	for (Hotspot* hotspot : Hotspots())
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: hotspot = %p id = %d not freed\n", __FILE__,
			__LINE__, hotspot, hotspot->id);
	}
	return Hotspots().empty();
}
