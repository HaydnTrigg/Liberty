#include <algorithm>
#include <list>

#include <Common/BaseData.h>
#include <Common/Common.h>
#include <Common/CShip.h>
#include <Common/ObjectType.h>
#include <Common/Reputation.h>

#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/Win3D.h"
#include "Interface/WireControls.h"
#include "cmn/Font.h"
#include "cmn/Mouse.h"
#include "cmn/RGBA.h"
#include "cmn/Timing.h"
#include "gf/LocationController.h"
#include "gf/NavBar.h"
#include "gf/RoomControl.h"
#include "nn/InfocardMap.h"
#include "nn/KnowledgeMap.h"
#include "nn/NN_ArrivalText.h"
#include "nn/NN_Buttons.h"
#include "nn/NN_Messaging.h"
#include "nn/NN_MissionMessage.h"
#include "nn/NN_StoryStar.h"
#include "nn/NN_Trade.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/Rollover.h"
#include "nn/ToolTip.h"
#include "space/ClientHandlers.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * nn/NeuroNet.cpp
 *
 * The neural net's glue: the main buttons' window made and destroyed with
 * the knowledge and infocard maps, the voice, the arrival text, the story
 * star and the mission message; a click on a character or a button; the
 * colours and levels of the reputations; the objects the HUD watches.
 */

std::list<WatchedObject> watchedObjects;
bool interfaceMoving = false;
bool keepStoryObjectives = false;

namespace
{
	// Between the hostile and the friendly attitude: a reputation at this or
	// less is unfriendly, over the other friendly.
	const float UNFRIENDLY_REPUTATION = -0.2f;
	const float LIKED_REPUTATION = 0.2f;

	// The tip of a click in a base, and in its cityscape.
	const unsigned int IDS_CLICK_TIP = 0x45E;
	const unsigned int IDS_CLICK_TIP_CITYSCAPE = 0x3A0;

	// The object types and their names' string resources.
	const struct
	{
		unsigned int type;
		unsigned int ids;
	} TYPE_NAMES[] =
	{
		{ OBJ_NONE, 0x708 },
		{ OBJ_MOON, 0x708 },
		{ OBJ_PLANET, 0x709 },
		{ OBJ_SUN, 0x70A },
		{ OBJ_BLACKHOLE, 0x70B },
		{ OBJ_SATELLITE, 0x70C },
		{ OBJ_DOCKING_RING, 0x70D },
		{ OBJ_JUMP_GATE, 0x70E },
		{ OBJ_TRADELANE_RING, 0x70F },
		{ OBJ_STATION, 0x710 },
		{ OBJ_WAYPOINT, 0x711 },
		{ OBJ_AIRLOCK_GATE, 0x712 },
		{ OBJ_JUMP_HOLE, 0x713 },
		{ OBJ_WEAPONS_PLATFORM, 0x714 },
		{ OBJ_DESTROYABLE_DEPOT, 0x715 },
		{ OBJ_NON_TARGETABLE, 0x716 },
		{ OBJ_MISSION_SATELLITE, 0x717 },
		{ OBJ_FIGHTER, 0x718 },
		{ OBJ_FREIGHTER, 0x719 },
		{ OBJ_GUNBOAT, 0x71A },
		{ OBJ_CRUISER, 0x71B }
	};

	// The player is in the base's cityscape.
	bool InCityscape()
	{
		RoomObject* room = locationController.get_current_room();
		BaseData* base = locationController.get_current_base_data();
		return room != nullptr && base != nullptr && room->room == MakeLocationID(base->get_base_id(), "Cityscape");
	}
}

void NeuroNet_Create(bool createButtons)
{
	if (openMainButton != nullptr)
		return;

	keepStoryObjectives = false;
	KnowledgeMap_Create();
	InfocardMap_Create();
	if (createButtons)
		Win3D_CreateWindow("NN_MainButton", "NN_MainButton", nullptr, 0);
	Messaging_Init();
}

void NeuroNet_Destroy()
{
	if (openMainButton != nullptr)
	{
		openMainButton->on_close();
		delete openMainButton;
	}
	if (tradeWindow != nullptr)
		tradeWindow->handle_message(WIN_COMMAND_HIDE, 0, 0);
	KnowledgeMap_Destroy();
	InfocardMap_Destroy();
	ArrivalText_Close();
	StoryStar_ClearObjectives();
	MissionMessage_Close();
}

bool NeuroNet_IsUnavailable()
{
	if (neuroNetDialogOpen || !Mouse_IsEnabled() || Timing_IsSuspended() || locationController.changing_location)
		return true;
	if (Player_InBase())
		return false;
	return Space_GetPlayer() == nullptr;
}

bool NeuroNet_IsWindowOpen()
{
	return openMainButton != nullptr && openMainButton->is_window_open();
}

void NeuroNet_CloseWindow()
{
	if (openMainButton != nullptr)
		openMainButton->close_window();
}

void NeuroNet_SetWindowPosition(unsigned int id, const Vector& position)
{
	if (openMainButton != nullptr)
		openMainButton->set_window_position(id, position);
}

Win3D* NeuroNet_GetButton(unsigned int id)
{
	if (openMainButton == nullptr)
		return nullptr;
	return openMainButton->get_button(id);
}

void NeuroNet_OnClick(unsigned int message, unsigned int wParam, unsigned int lParam)
{
	if (!Mouse_IsEnabled() || neuroNetDialogOpen)
		return;

	if (!Player_InBase())
	{
		HUD_WindowMessage(message, wParam, lParam);
		return;
	}

	if (openMainButton == nullptr || NavBar_IsVendorOpen() || openMainButton->is_window_open())
		return;

	static const unsigned int clickSound = CreateID("click_on_characters_and_buttons");
	ToolTipInfo tip;
	tip.ids = IDS_CLICK_TIP;
	if (InCityscape())
		tip.ids = IDS_CLICK_TIP_CITYSCAPE;
	tip.id = tip.ids;
	Rollover_ShowTip(tip, 8.0f);
	Messaging_Say(clickSound, false);
}

void NeuroNet_FlushControls()
{
	WireControls_Flush();
	WireControls_Begin();
	ButtonControl_Flush();
	ButtonControl_Load();
	Font_Flush();
}

// ---- Colours and names --------------------------------------------------

RGBA NeuroNet_GetGaugeColor(float share)
{
	if (share < 0.25f)
		return colorLightBlueAlpha;
	if (share < 0.5f)
		return RGBA(0xFF, 0x80, 0x40, 0xFF);
	if (!(share > 0.75f))
		return RGBA(0xFF, 0x40, 0x40, 0xFF);

	// Above three quarters: grey fading in and out with the blinking.
	float phase = Win3D_GetBlinkTime();
	float level = Win3D_GetBlink() ? 1.0f - phase : phase;
	RGBA color;
	color.a = 0xFF;
	color.r = static_cast<BYTE>(255.0f * level);
	color.g = static_cast<BYTE>(color.r * level);
	color.b = color.g;
	return color;
}

int NeuroNet_GetAttitude(GameObject* player, GameObject* object)
{
	float attitude;
	if (player != nullptr && object != nullptr && object->get_attitude_towards(attitude, player) == 0)
	{
		if (attitude <= Reputation::HOSTILE_REPUTATION)
			return -1;
		if (attitude >= Reputation::FRIENDLY_REPUTATION)
			return 1;
	}
	return 0;
}

// The player's own ship is taken for a CShip without a test: it always is
// one.
RGBA NeuroNet_GetObjectColor(GameObject* player, GameObject* object)
{
	if (object == nullptr || player == nullptr)
		return colorWhite;

	GameObject* found = ObjDB_FindByID(object->get_id(), OBJDB_SHIP);
	if (found != nullptr)
	{
		if (static_cast<Ship*>(found)->tradeRequested)
			return colorPurple;
		if (found->is_player())
		{
			CShip* ship = CShip::cast(found);
			if (ship != nullptr && ship->groupID != 0)
			{
				GameObject* own = Space_GetPlayer();
				if (own != nullptr && CShip::cast(own)->groupID == ship->groupID)
					return colorPink;
			}
		}
	}

	float attitude;
	if (object->get_attitude_towards(attitude, player) != 0)
		return colorWhite;
	return NeuroNet_GetReputationColor(attitude);
}

RGBA NeuroNet_GetReputationColor(float reputation)
{
	if (reputation <= Reputation::HOSTILE_REPUTATION)
		return colorRed;
	if (reputation >= Reputation::FRIENDLY_REPUTATION)
		return colorGreen;
	return colorWhite;
}

int NeuroNet_GetReputationLevel(float reputation)
{
	if (reputation <= Reputation::HOSTILE_REPUTATION)
		return 0;
	if (reputation <= UNFRIENDLY_REPUTATION)
		return 1;
	if (reputation >= Reputation::FRIENDLY_REPUTATION)
		return 4;
	if (reputation > LIKED_REPUTATION)
		return 3;
	return 2;
}

unsigned int NeuroNet_GetTypeName(unsigned int type)
{
	for (const auto& name : TYPE_NAMES)
	{
		if (name.type == type)
			return name.ids;
	}
	return 0;
}

// ---- Watched objects ----------------------------------------------------

void NeuroNet_Watch(Simple* object)
{
	if (std::find(watchedObjects.begin(), watchedObjects.end(), WatchedObject(object)) == watchedObjects.end())
		watchedObjects.emplace_back(object);
}

void NeuroNet_Unwatch(Simple* object)
{
	auto it = std::find(watchedObjects.begin(), watchedObjects.end(), WatchedObject(object));
	if (it != watchedObjects.end())
		watchedObjects.erase(it);
}
