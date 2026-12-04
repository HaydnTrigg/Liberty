#include <iterator>

#include <Common/RoomData.h>
#include <DACOM/DACOM.h>

#include "gf/LocationController.h"
#include "gf/RoomButton.h"
#include "gf/RoomControl.h"

/*
 * gf/RoomControlHotspot.cpp
 *
 * The room's buttons for its hotspots: one for each of the room data's
 * hotspots, by the hotspot's behaviour (Common's RoomButtonInfo: 1 exit door,
 * 2 news, 3 mission vendor, 4 launch, 5 / 6 plain buttons; 7 - 12 are the
 * dealers', which the NavBar opens, and get no button).
 */

void RoomObject::clear_buttons()
{
	for (int i = 0; i < 128; i++)
	{
		buttons[i] = nullptr;
	}
	button_count = 0;
	unknown13A8 = 0;
}

void RoomObject::create_buttons()
{
	unknown13A8 = 0;
	button_count = 0;
	for (int i = 0; i < room_data->hotspots.count(); i++)
	{
		if (button_count == static_cast<int>(std::size(buttons)))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: too many room hotspots", __FILE__, __LINE__);
			break;
		}

		const RoomButtonInfo* info = room_data->hotspots[i];
		const int type = info->behavior;
		RoomButton* button;
		switch (type)
		{
		case 1:
			button = new ExitDoorButton;
			break;
		case 2:
			button = new NewsVendorButton;
			break;
		case 3:
			button = new MissionVendorButton;
			break;
		case 4:
			button = new LaunchButton;
			break;
		case 5:
		case 6:
			button = new RoomButton;
			break;
		default:
			if (type < 7 || type > 12)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Unknown button behavior type [%d]", __FILE__, __LINE__, type);
			}
			continue;
		}

		unsigned int location = 0;
		if (info->roomSwitch != nullptr)
		{
			location = locationController.location_id(base, info->roomSwitch);
		}
		button->set(location, type);
		buttons[button_count++] = button;
	}
}

void RoomObject::delete_buttons()
{
	for (int i = 0; i < button_count; i++)
	{
		delete buttons[i];
		buttons[i] = nullptr;
	}
}

void RoomObject::update_buttons(float dt)
{
	for (int i = 0; i < button_count; i++)
	{
		buttons[i]->update(dt);
	}
}

void RoomObject::activate_buttons(int unknown, int event, unsigned int location)
{
	if (location == static_cast<unsigned int>(-1) || event != 3)
	{
		return;
	}

	for (int i = 0; i < button_count; i++)
	{
		RoomButton* button = buttons[i];
		// As shipped: a location also matches a button whose type has its value.
		if (button->location == location || static_cast<unsigned int>(button->type) == location)
		{
			button->activate();
		}
	}
}
