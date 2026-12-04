#include "cmn/FadeToBlack.h"
#include "cmn/Mouse.h"
#include "gf/LocationController.h"
#include "gf/NavBar.h"
#include "gf/RoomButton.h"
#include "gf/ShipObject.h"
#include "Interface/Win3D.h"
#include "nn/MissionVendor.h"
#include "supt/Support.h"

/*
 * gf/RoomVendorButtons.cpp
 *
 * The buttons of the rooms' hotspots: the exit door's and the launch's fade
 * out, the news and the mission vendor windows. RoomObject makes them
 * (gf/RoomControlHotspot.cpp).
 */

void RoomButton::set(unsigned int location, int type)
{
	this->location = location;
	this->type = type;
}

void ExitDoorButton::activate()
{
	if (state == 0)
	{
		state = 1;
		time = 0.0f;
		FadeToBlack_Fade(1.0f, 1.0 / fadeTime);
		Mouse_SetEnabled(false);
		locationController.play_room_sounds(location);
	}
}

void ExitDoorButton::update(float dt)
{
	if (state == 0)
	{
		return;
	}

	if (state == 1)
	{
		time += dt;
		if (time >= fadeTime)
		{
			state = 2;
			Mouse_SetEnabled(true);
			FadeToBlack_SetAlpha(1.0f);
		}
	}
	else if (state == 2)
	{
		// Faded out: to the location, or the launch.
		if (launch == 0)
		{
			locationController.go_to_location_later(location, 0.0f, false);
		}
		else if (launch == 1)
		{
			// Without the player's ship in the room: the base is left at once.
			ShipObject* ship = ShipObject_GetPlayer();
			if (ship != nullptr)
			{
				ship->launch();
			}
			else
			{
				Support_EndInSpaceflight();
			}
		}
		state = 0;
	}
}

namespace
{
	// The news window closed if it is open.
	void CloseNews()
	{
		Win3D* news = Win3D_Find("NN_News");
		if (news != nullptr)
		{
			NavBar_ResumePendingEntry(false);
			Win3D_Destroy(news);
		}
	}
}

NewsVendorButton::~NewsVendorButton()
{
	CloseNews();
}

void NewsVendorButton::activate()
{
	CloseNews();
	Win3D_CreateWindow("NN_News", "NN_News", nullptr, 0);
}

MissionVendorButton::~MissionVendorButton()
{
	NN_MissionVendor* vendor = static_cast<NN_MissionVendor*>(Win3D_Find("NN_MissionVendor"));
	if (vendor != nullptr)
	{
		vendor->close();
	}
}

void MissionVendorButton::activate()
{
	Win3D_CreateWindow("NN_MissionVendor", "NN_MissionVendor", nullptr, 0);
	Mouse_SetEnabled(true);
}
