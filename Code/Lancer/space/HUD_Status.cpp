#include <stdio.h>
#include <string.h>
#include <wchar.h>

#include <iterator>
#include <vector>

#include <Common/Archetype.h>
#include <Common/BehaviorTypes.h>
#include <Common/CEGun.h>
#include <Common/CELauncher.h>
#include <Common/CEqObj.h>
#include <Common/CEquipTraverser.h>
#include <Common/CLoot.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/CacheString.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/IBehaviorManager.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <Server/IServer.h>

#include "cmn/Letterbox.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/MouseRay.h"
#include "Interface/ShipViewControl.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "network/ServerConnect.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/ToolTip.h"
#include "space/ClientHandlers.h"
#include "space/HUD.h"
#include "space/HUD_Status.h"
#include "space/HUD_Targetable_Objects.h"
#include "space/ObjDB.h"
#include "space/ShipKeyCommand.h"
#include "space/Space.h"
#include "space/WeaponGroups.h"

/*
 * space/HUD_Status.cpp
 *
 * The HUD's status window: the player's ship in the view of
 * space/HUD_Target_Base.cpp, the weapon list (ten rows of a number, a name
 * and the ammunition, with a scroll bar), the nanobots' and the shield
 * batteries' buttons and counts, the loot button, and the texts of the
 * special views. It takes the keys of the player's weapons, the weapon
 * groups, the afterburner, auto level and auto avoidance, the repair items,
 * the loot and the views. Collapsed, the window is its open button and a bar
 * with the repair buttons; opening moves them out of the bar and scales the
 * frame up, closing does the reverse.
 */

HUD_Status* hudStatus = nullptr;

unsigned int nanobotsID = CreateID("ge_s_repair_01");
unsigned int batteriesID = CreateID("ge_s_battery_01");

namespace
{
	HUDFACTORY<HUD_Status> factory("Status");

	// The refresh of the counts and the list (seconds).
	const float REFRESH_TIME = 1.0f;

	// The square of how near loot must be to be tractored in.
	const float LOOT_RANGE_SQUARED = 1000000.0f;

	// The player's auto level and auto avoidance as the keys toggle them.
	bool autoLevel = true;
	bool autoAvoidance = false;

	// The HUD's states the window's update last saw.
	bool hudShown = false;
	bool hudMouseSteering = false;
}

HUD_Status::HUD_Status(INI_Reader& ini)
{
	hudStatus = this;
	openPosition = Vector(0.295f, -0.367f, 0.0f);
	weaponListShown = 1;
	weaponListState = 1;
	HUDItem::name = "Test_Status";
	setup(nullptr, 0);
	Win3D::name = "HUD_Status";
	viewCenter = Vector(0.418f, -0.29f, -1.0f);
	type = "HUD_Status";
	viewHalfWidth = 0.11f;
	viewHalfHeight = 0.11f;
	groupsPending = true;
	fireAllGroup = 0;
	refreshTimer = REFRESH_TIME;
	turretView = false;
	rearView = false;
	firstWeapon = 0;

	static const int EVENTS[] =
	{
		USER_STATUS, USER_LAUNCH_MISSILES, USER_LAUNCH_TORPEDOS, USER_LAUNCH_CRUISE_DISRUPTORS, USER_LAUNCH_MINES,
		USER_LAUNCH_COUNTERMEASURES, USER_AFTERBURN, USER_AFTERBURN_ON, USER_AFTERBURN_OFF, USER_TOGGLE_AUTO_LEVEL,
		USER_TOGGLE_AUTO_AVOIDANCE, USER_SWITCH_TO_PLAYER_SHIP, USER_SWITCH_TO_WEAPON_LIST,
		USER_FIRE_WEAPON1, USER_FIRE_WEAPON2, USER_FIRE_WEAPON3, USER_FIRE_WEAPON4, USER_FIRE_WEAPON5,
		USER_FIRE_WEAPON6, USER_FIRE_WEAPON7, USER_FIRE_WEAPON8, USER_FIRE_WEAPON9, USER_FIRE_WEAPON10,
		USER_TOGGLE_WEAPON1, USER_TOGGLE_WEAPON2, USER_TOGGLE_WEAPON3, USER_TOGGLE_WEAPON4, USER_TOGGLE_WEAPON5,
		USER_TOGGLE_WEAPON6, USER_TOGGLE_WEAPON7, USER_TOGGLE_WEAPON8, USER_TOGGLE_WEAPON9, USER_TOGGLE_WEAPON10,
		USER_FIRE_WEAPON_GROUP1, USER_FIRE_WEAPON_GROUP2, USER_FIRE_WEAPON_GROUP3, USER_FIRE_WEAPON_GROUP4,
		USER_FIRE_WEAPON_GROUP5, USER_FIRE_WEAPON_GROUP6,
		USER_ASSIGN_WEAPON_GROUP1, USER_ASSIGN_WEAPON_GROUP2, USER_ASSIGN_WEAPON_GROUP3, USER_ASSIGN_WEAPON_GROUP4,
		USER_ASSIGN_WEAPON_GROUP5, USER_ASSIGN_WEAPON_GROUP6,
		USER_WEAPON_GROUP1, USER_WEAPON_GROUP2, USER_WEAPON_GROUP3, USER_WEAPON_GROUP4, USER_WEAPON_GROUP5,
		USER_WEAPON_GROUP6,
		USER_REPAIR_HEALTH, USER_REPAIR_SHIELD, USER_CANCEL,
		USER_REMAPPABLE_LEFT, USER_REMAPPABLE_RIGHT, USER_REMAPPABLE_UP, USER_REMAPPABLE_DOWN, USER_COLLECT_LOOT
	};
	for (int event : EVENTS)
		add(event);

	modeTextShown = false;
	firstUpdate = true;
}

HUD_Status::~HUD_Status()
{
	hudStatus = nullptr;
}

bool HUD_Status::setup(Win3D* parent, MsgArg param)
{
	frameWindow = create_static("StatusBackground", "Interface\\hud\\HUD_shipinfo.cmp",
		Vector(0.3387f, -0.243f, -0.91f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false,
		true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
	minimizedFrame = create_static("StatusMinimizedFrame", "Interface\\hud\\HUD_shipinfo_min.cmp",
		Vector(0.4101f, -0.37f, -1.0f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false,
		true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
	size = WinSize(0.105f, 0.02f, 0.0f);
	mouseAreaOffset = Vector(0.4f, -0.371f, 0.0f);
	openButton = create_button_control("HudStatusOpen", "interface\\hud\\hud_ShipInfo_button.3db", nullptr,
		"ui_window_open", nullptr, openPosition, nullptr, Vector(0.02f, 0.02f, 0.0f), false, true, false, false, 0x3FF,
		0, 0);
	openButton->handle_message(BUTTON_SET_ROTATE, 1, 0);

	// The weapon list's rows (their number texts' string resources from
	// 0x515 on, the ammunition's 0x514), clickable, hidden.
	char name[256];
	for (int i = 0; i < 10; i++)
	{
		float y = -0.199f - i * 0.018f;
		sprintf(name, "WeaponNumberText%d", i);
		numberTexts[i] = create_text(name, "HudSmall", Vector(0.27f, y, 0.0f), nullptr, 0.02f, 0.018f - 0.001f, 1.0f,
			0x515 + i, 1, 0, true);
		numberTexts[i]->handle_message(TEXT_SET_CLICKABLE, 1, 0);
		sprintf(name, "WeaponText%d", i);
		nameTexts[i] = create_text(name, "HudSmall", Vector(0.288f, y, 0.0f), nullptr, 0.165f, 0.018f - 0.001f, 1.0f, 0,
			0, 0, true);
		nameTexts[i]->handle_message(TEXT_SET_CLICKABLE, 1, 0);
		sprintf(name, "AmmoText%d", i);
		ammoTexts[i] = create_text(name, "HudSmall", Vector(0.458f, y, 0.0f), nullptr, 0.04f, 0.017f, 1.0f, 0x514, 0,
			0, true);
		ammoTexts[i]->handle_message(TEXT_SET_CLICKABLE, 1, 0);
		numberTexts[i]->handle_message(WIN_HIDE, 1, 0);
		nameTexts[i]->handle_message(WIN_HIDE, 1, 0);
		ammoTexts[i]->handle_message(WIN_HIDE, 1, 0);
	}

	closeButton = create_button_control("StatusCloseButton", "interface\\NeuroNet\\Inventory\\x.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.383f, -0.307f, -0.5f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, IDS_CLOSE, 0, 0);
	repairButton = create_button_control("HudRepairButton", "interface\\hud\\HUD_repairactivate.3db", nullptr,
		"ui_item_select", nullptr, Vector(0.341f, -0.371f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0x43E, 0, USER_REPAIR_HEALTH);
	repairCount = create_text("RepairCountText", "HudSmall", Vector(0.347f, -0.359f, 0.0f), nullptr, 0.034f, 0.03f,
		0.8f, 0, 1, 0x4B2, true);
	repairCount->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(L"123"), 0x10);
	batteryButton = create_button_control("UseBatteryButton", "interface\\hud\\HUD_shieldgaugeicon.3db", nullptr,
		"ui_item_select", nullptr, Vector(0.397f, -0.371f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0x4B5, 0, USER_REPAIR_SHIELD);
	batteryCount = create_text("BatteryCountText", "HudSmall", Vector(0.404f, -0.359f, 0.0f), nullptr, 0.034f, 0.03f,
		0.8f, 0, 1, 0x4B3, true);
	batteryCount->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(L"123"), 0x10);
	weaponScroll = create_scroll("WeaponListScroll", Vector(0.49f, -0.234f, -1.0f), 0.016f, 0.118f, 0, 5, 10, false);
	set_buttons(true);

	modeText = create_text("SpecialModeText", "PageHeader", Vector(-0.513f, -0.29f, 0.0f), nullptr, 1.022f, 0.03f, 1.5f,
		0, 1, 0, true);
	cancelText = create_text("SpecialModeTextCancel", "Normal", Vector(-0.513f, -0.321f, 0.0f), nullptr, 1.028f, 0.03f,
		1.3f, 0, 1, 0, true);
	modeText->hide();
	cancelText->hide();
	list_weapons();

	lootButton = create_button_control("LootButton", "interface\\HUD\\HUD_loot_bw.3db", nullptr, "ui_select_item",
		nullptr, Vector(0.21f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true, false, false, 0x3A2,
		0, USER_COLLECT_LOOT);
	lootButton->hide();
	set_offset(Vector(0.0f, 0.0f, -1.0f));
	move_to(transform.translation);
	return WinControl::setup(parent, param);
}

void HUD_Status::set_target(IObjRW* object)
{
	HUDItem::set_target(object);
	set_object(object);
	weaponGroups.set_ship(viewObject.get());
}

void HUD_Status::set_buttons(bool on)
{
	if (weaponListShown)
	{
		for (int i = 0; i < 10; i++)
		{
			nameTexts[i]->handle_message(WIN_HIDE, on, 0);
			numberTexts[i]->handle_message(WIN_HIDE, on, 0);
			ammoTexts[i]->handle_message(WIN_HIDE, on, 0);
		}
		weaponScroll->handle_message(WIN_HIDE, on, 0);
	}
	frameWindow->handle_message(WIN_HIDE, on, 0);
	closeButton->handle_message(WIN_HIDE, on, 0);
}

int HUD_Status::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_CLICKED:
		if (arg1 == reinterpret_cast<MsgArg>(closeButton))
		{
			toggle();
			return 1;
		}

		// A click on a weapon's row toggles the weapon.
		for (unsigned int i = 0; i < 10; i++)
		{
			if (arg1 == reinterpret_cast<MsgArg>(nameTexts[i]) ||
				arg1 == reinterpret_cast<MsgArg>(numberTexts[i]) ||
				arg1 == reinterpret_cast<MsgArg>(ammoTexts[i]))
			{
				if (firstWeapon + i < weapons.size())
				{
					toggle_weapon(weapons[firstWeapon + i].subObj);
					refreshTimer = REFRESH_TIME;
				}
				break;
			}
		}
		break;

	case SCROLL_CHANGED:
		if (!NeuroNet_IsUnavailable() && arg1 == reinterpret_cast<MsgArg>(weaponScroll))
		{
			firstWeapon = static_cast<unsigned int>(arg2);
			refreshTimer = REFRESH_TIME;
		}
		break;
	}
	return HUD_Target_Base::handle_message(message, arg1, arg2);
}

void HUD_Status::draw()
{
	if (Space_IsLoading() || Letterbox_IsOn())
		return;

	// While the parts move the loot button is drawn, while the frame scales
	// the frame alone.
	if ((ButtonMover::IsActive() || ButtonScaler::IsActive()) && lootButton != nullptr && lootButton->visible)
		lootButton->draw();
	if (ButtonScaler::IsActive())
		frameWindow->draw();
	else
	{
		color_weapon_rows();
		HUD_Target_Base::draw();
	}
}

void HUD_Status::update()
{
	// Opened or closed once as the interface state says, as soon as a ship
	// is shown.
	if (firstUpdate && viewObject.get() != nullptr)
	{
		firstUpdate = false;
		if (HUD_HasInterfaceState(INTERFACE_STATUS_OPEN) != shown)
			toggle();
	}
	if (HUD_IsShown() != hudShown)
	{
		show_mode_texts();
		hudShown = HUD_IsShown();
	}
	if (HUD_IsMouseSteering() != hudMouseSteering)
	{
		show_mode_texts();
		hudMouseSteering = HUD_IsMouseSteering();
	}

	// Docking shows its text with the docking target's name as the cancel
	// text, a trade lane its name.
	CShip* ship = CShip::cast(Space_GetPlayer());
	if (ship != nullptr)
	{
		IBehaviorManager* behavior = ship->get_behavior_interface();
		if (behavior != nullptr)
		{
			if (!behavior->port.steerable && !ship->is_using_tradelane() && behavior->port.kind)
			{
				modeText->handle_message(TEXT_SET_IDS, 0x63B, 0);
				modeText->show();
				cancelText->hide();
				modeTextShown = true;
				IObjRW* target = ship->get_target();
				if (target != nullptr)
				{
					CSimple* simple = CSimple::cast(const_cast<CObject*>(target->cobject()));
					if ((simple->type & OBJ_TRADELANE_RING) &&
						HUD_Targetable_Objects_GetText(simple, cancelName, 1, false))
					{
						cancelText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(cancelName.str), 0);
						cancelText->show();
					}
				}
			}
			else if (modeTextShown || ship->is_using_tradelane())
			{
				if (ship->is_using_tradelane())
				{
					cancelText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(cancelName.str), 0);
					cancelText->show();
					modeTextShown = true;
				}
				else
				{
					modeTextShown = false;
					modeText->hide();
					cancelText->hide();
					show_mode_texts();
				}
			}
		}
	}

	HUD_Target_Base::update();
	ButtonScaler::Update();
	if (ButtonMover::IsActive() || ButtonScaler::IsActive())
	{
		openButton->handle_message(WIN_HIDE, shown && !ButtonMover::IsActive(), 0);
		return;
	}

	if (weaponListShown != weaponListState)
	{
		weaponListState = weaponListShown;
		refreshTimer = REFRESH_TIME;
		int hide = weaponListShown ? 0 : 1;
		for (int i = 0; i < 10; i++)
		{
			numberTexts[i]->handle_message(WIN_HIDE, hide, 0);
			nameTexts[i]->handle_message(WIN_HIDE, hide, 0);
			ammoTexts[i]->handle_message(WIN_HIDE, hide, 0);
		}
		weaponScroll->handle_message(WIN_HIDE, hide, 0);
	}

	// Weapon group 0 made, or activated, once a ship is shown.
	if (groupsPending && viewObject.get() != nullptr)
	{
		groupsPending = false;
		if (weaponGroups.find(0) == -1)
		{
			weaponGroups.store(0);
			weaponGroups.set_current(0);
		}
		else
			weaponGroups.activate(0);
	}

	// Each second: the counts, the loot button, the list.
	if (HUDItem::target.get() != nullptr)
	{
		refreshTimer += static_cast<float>(Timing_GetDelta());
		if (refreshTimer > REFRESH_TIME)
		{
			refreshTimer -= REFRESH_TIME;
			if (!ButtonMover::IsActive() && !ButtonScaler::IsActive())
			{
				show_repair_counts();
				if (has_loot_in_range())
					lootButton->show();
				else
					lootButton->hide();
				if (shown)
					show_weapon_list();
			}
		}
	}
	openButton->handle_message(WIN_HIDE, shown && !ButtonMover::IsActive(), 0);
}

bool HUD_Status::on_mouse_button(const WinEvent* event)
{
	if (event->key == KEY_BUTTON0)
	{
		ToolTip_Hide();
		if (pickedSubObj != SUBOBJ_ID_NONE && event->type == WINEVENT_PRESSED)
			toggle_weapon(pickedSubObj);
	}
	return true;
}

void HUD_Status::toggle_weapon(unsigned short id)
{
	CEquip* equip = get_equipment(id);
	if (equip == nullptr || CELauncher::cast(equip) == nullptr)
		return;

	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WEAPON_SELECT);
	ShipKeyCommand command;
	command.event = USER_ACTIVATE_ITEM;
	command.subTarget = ACTIVATE_TOGGLE;
	command.target = id;
	Space_KeyCommand(&command);

	// A gun that is on aims at the ship's target and sub-target.
	CShip* ship = CShip::cast(watched_object());
	CSimple* simple = nullptr;
	if (ship->get_target() != nullptr)
		simple = CSimple::cast(const_cast<CObject*>(ship->get_target()->cobject()));
	CEGun* gun = CEGun::cast(equip);
	if (equip->IsActive() && gun != nullptr)
		gun->SetTarget(simple, ship->get_sub_target());
	weaponGroups.store(weaponGroups.get_current());
}

void HUD_Status::fire_kind(unsigned int kind)
{
	GameObject* object = Space_GetPlayer();
	if (object == nullptr)
		return;
	CEqObj* eqobj = CEqObj::cast(object->cobj);
	if (eqobj == nullptr)
		return;

	// No more than 32 fired.
	unsigned short ids[32];
	int count = 0;
	CEquipTraverser traverser(kind);
	for (CEquip* equip = eqobj->equipManager.Traverse(traverser); equip != nullptr && count < 32;
		 equip = eqobj->equipManager.Traverse(traverser))
		ids[count++] = equip->GetID();
	if (count != 0)
		object->fire_weapons(ids, count, nullptr, clientID);
}

void HUD_Status::fire_weapon(unsigned int index)
{
	if (weapons.size() <= index)
		return;
	GameObject* object = Space_GetPlayer();
	if (object == nullptr)
		return;
	unsigned short id = weapons[index].subObj;
	Vector aim = targetableObjects->get_aim();
	object->fire_weapons(&id, 1, &aim, clientID);
}

void HUD_Status::pick_weapon(unsigned int index)
{
	if (weapons.size() <= index)
		return;
	toggle_weapon(weapons[index].subObj);
	refreshTimer = REFRESH_TIME;
}

void HUD_Status::choose_group(int group)
{
	weaponGroups.store(weaponGroups.get_current());
	weaponGroups.set_current(group);
	weaponGroups.activate(group);
	fireAllGroup = group;
	refreshTimer = REFRESH_TIME;
}

void HUD_Status::store_group(int group)
{
	weaponGroups.store(group);
}

bool HUD_Status::handle(int event)
{
	if (g_pServer == nullptr)
		return false;
	if (NeuroNet_IsUnavailable())
	{
		// The afterburner is let go all the same.
		if (event == USER_AFTERBURN && !KeyMap_GetState()->down)
			HUD_SetAfterburner(false);
		return false;
	}
	GameObject* player = Space_GetPlayer();
	if (player == nullptr || Ship::cast(player) == nullptr)
		return false;
	CShip* ship = CShip::cast(player);
	if (ship == nullptr)
		return false;

	switch (event)
	{
	case USER_COLLECT_LOOT:
		tractor_loot();
		return true;

	// The four directions turn the turret's view, else the ship (not in the
	// rear view).
	case USER_REMAPPABLE_LEFT:
		if (!rearView)
			KeyMap_SendEvent(turretView ? USER_LOOK_ROTATE_CAMERA_LEFT : USER_Y_ROTATE, true);
		return true;
	case USER_REMAPPABLE_RIGHT:
		if (!rearView)
			KeyMap_SendEvent(turretView ? USER_LOOK_ROTATE_CAMERA_RIGHT : USER_Y_UNROTATE, true);
		return true;
	case USER_REMAPPABLE_UP:
		if (!rearView)
			KeyMap_SendEvent(turretView ? USER_LOOK_ROTATE_CAMERA_UP : USER_X_ROTATE, true);
		return true;
	case USER_REMAPPABLE_DOWN:
		if (!rearView)
			KeyMap_SendEvent(turretView ? USER_LOOK_ROTATE_CAMERA_DOWN : USER_X_UNROTATE, true);
		return true;

	case USER_MINIMIZE_HUD:
	case USER_STATUS:
		toggle();
		return true;

	case USER_LAUNCH_MISSILES:
		fire_seeking(0);
		return true;
	case USER_LAUNCH_TORPEDOS:
		fire_seeking(1);
		return true;
	case USER_LAUNCH_CRUISE_DISRUPTORS:
		fire_seeking(2);
		return true;
	case USER_LAUNCH_MINES:
		fire_kind(CEquip::MINE_DROPPER_TYPE);
		return true;
	case USER_LAUNCH_COUNTERMEASURES:
		fire_kind(CEquip::COUNTERMEASURE_DROPPER_TYPE);
		return true;

	case USER_AFTERBURN:
		KeyMap_SendEvent(KeyMap_GetState()->down ? USER_AFTERBURN_ON : USER_AFTERBURN_OFF, false);
		return true;
	case USER_AFTERBURN_ON:
		HUD_SetAfterburner(true);
		return true;
	case USER_AFTERBURN_OFF:
		HUD_SetAfterburner(false);
		return true;
	case USER_TOGGLE_AUTO_LEVEL:
		autoLevel = !autoLevel;
		HUD_SetAutoLevel(autoLevel);
		return true;
	case USER_TOGGLE_AUTO_AVOIDANCE:
		autoAvoidance = !autoAvoidance;
		HUD_SetAutoAvoidance(autoAvoidance);
		return true;

	case USER_SWITCH_TO_PLAYER_SHIP:
		if (!shown)
			toggle();
		weaponListShown = 0;
		HUD_SetInterfaceStateBits(INTERFACE_WEAPON_LIST, false);
		return true;
	case USER_SWITCH_TO_WEAPON_LIST:
		if (!shown)
			toggle();
		weaponListShown = 1;
		HUD_SetInterfaceStateBits(INTERFACE_WEAPON_LIST, true);
		return true;

	case USER_FIRE_WEAPON1:
	case USER_FIRE_WEAPON2:
	case USER_FIRE_WEAPON3:
	case USER_FIRE_WEAPON4:
	case USER_FIRE_WEAPON5:
	case USER_FIRE_WEAPON6:
	case USER_FIRE_WEAPON7:
	case USER_FIRE_WEAPON8:
	case USER_FIRE_WEAPON9:
	case USER_FIRE_WEAPON10:
		fire_weapon(event - USER_FIRE_WEAPON1);
		return true;

	case USER_TOGGLE_WEAPON1:
	case USER_TOGGLE_WEAPON2:
	case USER_TOGGLE_WEAPON3:
	case USER_TOGGLE_WEAPON4:
	case USER_TOGGLE_WEAPON5:
	case USER_TOGGLE_WEAPON6:
	case USER_TOGGLE_WEAPON7:
	case USER_TOGGLE_WEAPON8:
	case USER_TOGGLE_WEAPON9:
	case USER_TOGGLE_WEAPON10:
		pick_weapon(event - USER_TOGGLE_WEAPON1);
		return true;

	case USER_WEAPON_GROUP1:
	case USER_WEAPON_GROUP2:
	case USER_WEAPON_GROUP3:
	case USER_WEAPON_GROUP4:
	case USER_WEAPON_GROUP5:
	case USER_WEAPON_GROUP6:
		choose_group(event - USER_WEAPON_GROUP1);
		return true;

	case USER_FIRE_WEAPON_GROUP1:
	case USER_FIRE_WEAPON_GROUP2:
	case USER_FIRE_WEAPON_GROUP3:
	case USER_FIRE_WEAPON_GROUP4:
	case USER_FIRE_WEAPON_GROUP5:
	case USER_FIRE_WEAPON_GROUP6:
		fire_group(event - USER_FIRE_WEAPON_GROUP1);
		return true;

	case USER_ASSIGN_WEAPON_GROUP1:
	case USER_ASSIGN_WEAPON_GROUP2:
	case USER_ASSIGN_WEAPON_GROUP3:
	case USER_ASSIGN_WEAPON_GROUP4:
	case USER_ASSIGN_WEAPON_GROUP5:
	case USER_ASSIGN_WEAPON_GROUP6:
		store_group(event - USER_ASSIGN_WEAPON_GROUP1);
		return true;

	case USER_REPAIR_HEALTH:
	{
		// The nanobots used while the hull is damaged.
		EquipDesc* nanobots = Player_FindCargo(nanobotsID);
		if (nanobots != nullptr && ship->get_relative_health() != 1.0f)
		{
			player->use_item(nanobots->get_id(), nanobots->get_count(), clientID);
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_USE_NANOBOTS_SUCCESS);
		}
		else
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_USE_NANOBOTS_FAILURE);
		return true;
	}

	case USER_REPAIR_SHIELD:
	{
		// The shield batteries used while a shield is damaged.
		EquipDesc* batteries = Player_FindCargo(batteriesID);
		CEquip* shield = nullptr;
		if (batteries != nullptr)
		{
			CEquipTraverser traverser(CEquip::SHIELD_TYPE);
			for (shield = ship->equipManager.Traverse(traverser); shield != nullptr;
				 shield = ship->equipManager.Traverse(traverser))
			{
				if (shield->GetRelativeHealth() < 1.0f && shield->GetMaxHitPoints() > 0.0f)
					break;
			}
		}
		if (shield != nullptr)
		{
			player->use_item(batteries->get_id(), batteries->get_count(), clientID);
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_USE_SHIELD_BATTERY_SUCCESS);
		}
		else
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_USE_SHIELD_BATTERY_FAILURE);
		return true;
	}

	default:
		return false;
	}
}

void HUD_Status::show_mode_texts()
{
	bool tradelane = false;
	bool formation = false;
	CShip* ship = CShip::cast(Space_GetPlayer());
	if (ship != nullptr)
	{
		if (ship->is_using_tradelane())
			tradelane = true;
		IBehaviorManager* behavior = ship->get_behavior_interface();
		if (behavior != nullptr && behavior->behaviorID == BEHAVIOR_FORMATION)
			formation = true;
	}

	// The texts show for the turret's view, the rear view, a trade lane, the
	// HUD switched off without the mouse steering, and a formation.
	bool hide;
	bool hideCancel;
	if (!turretView && (HUD_IsShown() || formation) && !tradelane)
	{
		hideCancel = true;
		hide = !rearView && (!HUD_IsMouseSteering() || formation);
	}
	else
	{
		hideCancel = false;
		hide = false;
	}
	modeText->handle_message(WIN_HIDE, hide, 0);
	cancelText->handle_message(WIN_HIDE, hideCancel, 0);
	if (hide)
		return;

	if (turretView)
		modeText->handle_message(TEXT_SET_IDS, HUD_IsShown() ? 0x615 : 0x633, 0);
	else if (rearView)
		modeText->handle_message(TEXT_SET_IDS, 0x62B, 0);
	else if (tradelane)
		modeText->hide();
	else
		modeText->handle_message(TEXT_SET_IDS, 0x62C, 0);
	if (tradelane)
		return;

	// The cancel text with its key's name ("???" without one): the turret's
	// key, else the ship's turn without the HUD, else the cancel key.
	LoadResourceString(resourceModule, 0x62D, NeuroNet_Buffer(), neuroNetBufferSize);
	wchar_t key[256];
	wcscpy(key, L"???");
	int command;
	if (turretView)
		command = USER_AUTO_TURRET;
	else if (!HUD_IsShown())
		command = USER_TURN_SHIP;
	else
		command = USER_CANCEL;
	KeyBinding binding;
	if (KeyMap_FindBinding(command, &binding))
		KeyMap_GetKeyName(&binding, key, static_cast<int>(std::size(key)));
	swprintf(NeuroNet_Text(), neuroNetBufferSize, NeuroNet_Buffer(), key);
	cancelText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(NeuroNet_Text()), 0);
}

void HUD_Status::fire_group(int group)
{
	GameObject* player = Space_GetPlayer();
	if (player == nullptr)
		return;
	Vector aim = targetableObjects->get_aim();
	if (group == fireAllGroup)
		player->fire_weapons(nullptr, 0, &aim, clientID);
	else
	{
		unsigned short ids[16];
		int count = weaponGroups.get_weapons(group, ids, 16);
		if (count > 0)
			player->fire_weapons(ids, count, &aim, clientID);
	}
}

void HUD_Status::toggle()
{
	if (ButtonMover::IsActive() || ButtonScaler::IsActive())
		return;
	if (!shown)
	{
		// The open button, the minimised frame and the repair controls moved
		// out of the bar; MoveDone scales the frame up.
		ButtonMover::Begin(HUD_WINDOW_MOVE_TIME);
		ButtonMover::Add(openButton, openPosition, Vector(0.371f, -0.27f, 0.0f));
		ButtonMover::Add(minimizedFrame, Vector(0.4101f, -0.37f, -1.0f), Vector(0.4101f, -0.4f, -1.0f));
		ButtonMover::Add(repairButton, Vector(0.341f, -0.371f, 0.0f), Vector(0.341f, -0.4f, 0.0f));
		ButtonMover::Add(repairCount, Vector(0.347f, -0.359f, 0.0f), Vector(0.347f, -0.4f, 0.0f));
		ButtonMover::Add(batteryButton, Vector(0.397f, -0.371f, 0.0f), Vector(0.397f, -0.4f, 0.0f));
		ButtonMover::Add(batteryCount, Vector(0.404f, -0.359f, 0.0f), Vector(0.404f, -0.4f, 0.0f));
		refreshTimer = REFRESH_TIME;
	}
	else
	{
		// The frame scaled down; ScaleDone moves the controls back.
		set_buttons(true);
		ButtonScaler::Begin(HUD_WINDOW_MOVE_TIME);
		ButtonScaler::Add(frameWindow, 1.0f, 0.1f);
		for (int i = 0; i < 10; i++)
		{
			numberTexts[i]->handle_message(WIN_HIDE, 1, 0);
			nameTexts[i]->handle_message(WIN_HIDE, 1, 0);
			ammoTexts[i]->handle_message(WIN_HIDE, 1, 0);
		}
		weaponScroll->handle_message(WIN_HIDE, 1, 0);
	}
}

void HUD_Status::MoveDone()
{
	refreshTimer = REFRESH_TIME;
	if (!shown)
	{
		set_buttons(true);
		openButton->hide();
		minimizedFrame->hide();
		ButtonScaler::Begin(HUD_WINDOW_MOVE_TIME);
		ButtonScaler::Add(frameWindow, 0.1f, 1.0f);
		ButtonScaler::Update();
	}
	else
	{
		shown = false;
		HUD_SetInterfaceStateBits(INTERFACE_STATUS_OPEN, false);
		size = Vector(0.105f, 0.02f, 0.0f);
		mouseAreaOffset = Vector(0.4f, -0.371f, 0.0f);
	}
}

void HUD_Status::ScaleDone()
{
	if (!shown)
	{
		shown = true;
		HUD_SetInterfaceStateBits(INTERFACE_STATUS_OPEN, true);
		set_buttons(false);
		set_control_offset(repairButton, Vector(0.3f, -0.171f, 0.0f));
		set_control_offset(repairCount, Vector(0.306f, -0.16f, 0.0f));
		set_control_offset(batteryButton, Vector(0.357f, -0.171f, 0.0f));
		set_control_offset(batteryCount, Vector(0.365f, -0.16f, 0.0f));
		if (weaponListShown)
		{
			for (int i = 0; i < 10; i++)
			{
				numberTexts[i]->handle_message(WIN_HIDE, 0, 0);
				nameTexts[i]->handle_message(WIN_HIDE, 0, 0);
				ammoTexts[i]->handle_message(WIN_HIDE, 0, 0);
			}
			weaponScroll->handle_message(WIN_HIDE, 0, 0);
		}
		minimizedFrame->handle_message(WIN_HIDE, 1, 0);
		size = Vector(0.131f, 0.117f, 0.0f);
		mouseAreaOffset = Vector(0.376f, -0.267f, 0.0f);
	}
	else
	{
		minimizedFrame->handle_message(WIN_HIDE, 0, 0);
		ButtonMover::Begin(HUD_WINDOW_MOVE_TIME);
		ButtonMover::Add(openButton, Vector(0.371f, -0.27f, 0.0f), openPosition);
		set_control_offset(repairButton, Vector(0.341f, -0.4f, 0.0f));
		set_control_offset(repairCount, Vector(0.347f, -0.4f, 0.0f));
		set_control_offset(batteryButton, Vector(0.397f, -0.4f, 0.0f));
		set_control_offset(batteryCount, Vector(0.404f, -0.4f, 0.0f));
		ButtonMover::Add(repairButton, Vector(0.341f, -0.4f, 0.0f), Vector(0.341f, -0.371f, 0.0f));
		ButtonMover::Add(repairCount, Vector(0.347f, -0.4f, 0.0f), Vector(0.347f, -0.359f, 0.0f));
		ButtonMover::Add(batteryButton, Vector(0.397f, -0.4f, 0.0f), Vector(0.397f, -0.371f, 0.0f));
		ButtonMover::Add(batteryCount, Vector(0.404f, -0.4f, 0.0f), Vector(0.404f, -0.359f, 0.0f));
		ButtonMover::Add(minimizedFrame, Vector(0.4101f, -0.4f, -1.0f), Vector(0.4101f, -0.37f, -1.0f));
		refreshTimer = REFRESH_TIME;
	}
}

void HUD_Status::fire_seeking(int kind)
{
	GameObject* player = Space_GetPlayer();
	if (player == nullptr)
		return;
	CShip* ship = CShip::cast(player->cobj);
	if (ship == nullptr)
		return;

	// No more than 32 fired.
	int count = 0;
	unsigned short weapons[32];
	CEquipTraverser traverser(CEquip::GUN_TYPE);
	for (CEGun* gun = CEGun::cast(ship->equipManager.Traverse(traverser)); gun != nullptr && count < 32;
		 gun = CEGun::cast(ship->equipManager.Traverse(traverser)))
	{
		if (gun->MunitionArch()->seeker == Archetype::Munition::SeekerType::None)
			continue;

		// A torpedo is a seeking munition on a torpedo hardpoint of the
		// ship's hp_type lists.
		bool torpedo = false;
		bool disruptor = false;
		if (gun->MunitionArch()->cruiseDisruptor)
			disruptor = true;
		else
		{
			CacheString hardpoint = gun->GetParentHPName();
			const Archetype::Ship* arch = ship->shiparch();
			for (const Archetype::Ship::HpType& hpType : arch->hpTypes)
			{
				for (const CacheString& name : hpType.hardpoints)
				{
					if (!_stricmp(name, hardpoint))
					{
						HpAttachmentType type = hpType.type;
						if (type == HP_TORPEDO || type == HP_TORPEDO_SPECIAL_1 || type == HP_TORPEDO_SPECIAL_2)
							torpedo = true;
					}
				}
			}
		}

		bool fire = false;
		switch (kind)
		{
		case 0:
			fire = !torpedo && !disruptor;
			break;
		case 1:
			fire = torpedo;
			break;
		case 2:
			fire = disruptor;
			break;
		}
		if (fire)
			weapons[count++] = gun->GetID();
	}

	if (count != 0)
	{
		Vector aim = targetableObjects->get_aim();
		player->fire_weapons(weapons, count, &aim, clientID);
	}
}

int HUD_Status::find_weapon_group(const char* hardpoint)
{
	for (const HardpointGroup& known : groups)
	{
		if (known.hardpoint.compare(hardpoint) == 0)
			return known.group;
	}

	if (hardpoint == nullptr)
		return 0;
	unsigned int archID = Player_GetShipArch();
	if (archID == 0)
		return 0;
	const Archetype::Ship* ship = Archetype::GetShip(archID);
	if (ship == nullptr)
		return 0;

	// The hardpoint's types (the ship's hp_types that list it).
	std::vector<HpAttachmentType> types;
	for (const Archetype::Ship::HpType& hpType : ship->hpTypes)
	{
		for (const CacheString& name : hpType.hardpoints)
		{
			if (!_stricmp(hardpoint, name))
				types.push_back(hpType.type);
		}
	}
	if (types.empty())
		return 0;

	// The group of the highest of the types.
	int group = 0;
	int best = 0;
	int count = GetHardpointTypeCount();
	for (int i = 0; i < count; i++)
	{
		int type = GetHardpointType(i);
		for (HpAttachmentType known : types)
		{
			if (type == known && type > best)
			{
				best = type;
				group = i;
			}
		}
	}
	groups.push_back(HardpointGroup(hardpoint, group));
	return group;
}

void HUD_Status::list_weapons()
{
	weapons.clear();
	std::vector<WeaponEntry> list;
	GameObject* player = Space_GetPlayer();
	if (player != nullptr)
	{
		CEqObj* ship = CEqObj::cast(player->cobj);
		if (ship != nullptr)
		{
			CEquipTraverser traverser(CEquip::LAUNCHER_TYPES);
			CEquipManager& equipment = ship->equipManager;
			for (CELauncher* launcher = CELauncher::cast(equipment.Traverse(traverser)); launcher != nullptr;
				 launcher = CELauncher::cast(equipment.Traverse(traverser)))
			{
				const Archetype::Equipment* arch = launcher->EquipArch();
				const char* hardpoint = nullptr;
				EquipDesc desc;
				if (launcher->GetEquipDesc(desc))
					hardpoint = desc.get_hardpoint().value;
				int group = find_weapon_group(hardpoint);
				list.push_back(WeaponEntry(launcher->GetID(), launcher->GetAmmoCount(), arch->idsName,
					launcher->IsActive(), hardpoint, group));
			}
		}
	}

	// Ordered by group and hardpoint, descending (an exchange sort of the
	// indices), and kept from the last to the first.
	int count = static_cast<int>(list.size());
	std::vector<int> order;
	for (int i = 0; i < count; i++)
		order.push_back(i);
	bool sorted;
	do
	{
		sorted = true;
		for (int i = 0; i < count - 1; i++)
		{
			const WeaponEntry& a = list[order[i]];
			const WeaponEntry& b = list[order[i + 1]];
			if (a.group < b.group || (a.group == b.group && _stricmp(a.hardpoint.c_str(), b.hardpoint.c_str()) < 0))
			{
				std::swap(order[i], order[i + 1]);
				sorted = false;
			}
		}
	}
	while (!sorted);

	for (int i = count - 1; i >= 0; i--)
		weapons.push_back(list[order[i]]);
}

void HUD_Status::show_weapon_list()
{
	list_weapons();
	int count = static_cast<int>(weapons.size());
	int last = count > 10 ? count - 10 : 0;
	if (static_cast<int>(firstWeapon) > last)
		firstWeapon = last;

	int row = 0;
	for (int i = firstWeapon; i < count; i++)
	{
		const WeaponEntry& entry = weapons[i];
		NeuroNet_Text()[0] = 0;
		LoadResourceString(resourceModule, entry.idsName, NeuroNet_Text(), neuroNetBufferSize);
		nameTexts[row]->handle_message(WIN_HIDE, 0, 0);
		numberTexts[row]->handle_message(WIN_HIDE, 0, 0);
		nameTexts[row]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(NeuroNet_Text()), 0);

		char number[32];
		sprintf(number, "%d", i + 1);
		static_cast<TextControl*>(numberTexts[row])->set_text_ascii(number);
		if (entry.ammo >= 0)
		{
			ammoTexts[row]->handle_message(WIN_HIDE, 0, 0);
			char ammo[32];
			sprintf(ammo, "%d", entry.ammo);
			static_cast<TextControl*>(ammoTexts[row])->set_text_ascii(ammo);
		}
		else
			ammoTexts[row]->handle_message(WIN_HIDE, 1, 0);
		if (++row >= 10)
			break;
	}
	weaponScroll->handle_message(SCROLL_SET_RANGE, 0, count - 1);
	for (; row < 10; row++)
	{
		numberTexts[row]->handle_message(WIN_HIDE, 1, 0);
		ammoTexts[row]->handle_message(WIN_HIDE, 1, 0);
		nameTexts[row]->handle_message(WIN_HIDE, 1, 0);
	}
}

void HUD_Status::color_weapon_rows()
{
	list_weapons();
	int count = static_cast<int>(weapons.size());
	int last = count > 10 ? count - 10 : 0;
	if (static_cast<int>(firstWeapon) > last)
		firstWeapon = last;

	Vector dir;
	PixelDirection(dir);
	int row = 0;
	for (int i = firstWeapon; i < count; i++)
	{
		RGBA color = weapons[i].active ? colorGreen : colorLightBlue;
		if ((numberTexts[row]->hit_test(dir) || nameTexts[row]->hit_test(dir) || ammoTexts[row]->hit_test(dir)) &&
			!NeuroNet_IsUnavailable())
			color = BlinkColor(color);
		numberTexts[row]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
		nameTexts[row]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
		ammoTexts[row]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
		if (++row >= 10)
			break;
	}
}

void HUD_Status::show_repair_counts()
{
	wchar_t text[32];
	EquipDesc* nanobots = Player_FindCargo(nanobotsID);
	int count = 0;
	if (nanobots != nullptr)
		count = nanobots->count > 999 ? 999 : nanobots->count;
	swprintf(text, std::size(text), L"%d", count);
	repairCount->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 16);

	EquipDesc* batteries = Player_FindCargo(batteriesID);
	count = 0;
	if (batteries != nullptr)
		count = batteries->count > 999 ? 999 : batteries->count;
	swprintf(text, std::size(text), L"%d", count);
	batteryCount->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 16);
}

bool HUD_Status::has_loot_in_range()
{
	GameObject* player = Space_GetPlayer();
	if (player == nullptr || HUD_IsCruiseEngaged())
		return false;
	CShip* ship = CShip::cast(player);
	if (ship == nullptr)
		return false;
	IBehaviorManager* behavior = ship->get_behavior_interface();
	if (behavior == nullptr || !behavior->port.steerable || ship->is_using_tradelane())
		return false;

	for (GameObject* loot = ObjDB_First(OBJDB_LOOT); loot != nullptr; loot = loot->next)
	{
		Vector offset = loot->get_position() - player->get_position();
		if (offset.magnitude_squared() < LOOT_RANGE_SQUARED &&
			ship->get_space_for_cargo_type(CLoot::cast(loot)->contents_arch()) > 0)
			return true;
	}
	return false;
}

void HUD_Status::tractor_loot()
{
	GameObject* player = Space_GetPlayer();
	if (player == nullptr)
		return;

	// (The list goes to Common's tractor_objects.)
	std::vector<IObjRW*> loot;
	for (GameObject* object = ObjDB_First(OBJDB_LOOT); object != nullptr; object = object->next)
	{
		Vector offset = object->get_position() - player->get_position();
		if (offset.magnitude_squared() < LOOT_RANGE_SQUARED)
			loot.push_back(object);
	}

	// The values: loot of no volume first, then nanobots and shield
	// batteries, then by the price of its good.
	int count = static_cast<int>(loot.size());
	std::vector<float> values;
	for (int i = 0; i < count; i++)
	{
		float value = 0.0f;
		CLoot* item = CLoot::cast(const_cast<CObject*>(loot[i]->cobject()));
		if (item != nullptr)
		{
			const Archetype::Equipment* arch = item->contents_arch();
			unsigned int id = arch->archID.get_id();
			if (arch->volume == 0.0f)
				value = 1.0e30f;
			else if (id == nanobotsID || id == batteriesID)
				value = 1.0e20f;
			else
			{
				const GoodInfo* good = GoodList::find_by_id(Arch2Good(id));
				if (good != nullptr)
					value = good->price;
			}
		}
		values.push_back(value);
	}

	// The most valuable first (an exchange sort).
	bool sorted;
	do
	{
		sorted = true;
		for (int i = 0; i < count - 1; i++)
		{
			if (values[i] < values[i + 1])
			{
				std::swap(values[i], values[i + 1]);
				std::swap(loot[i], loot[i + 1]);
				sorted = false;
			}
		}
	}
	while (!sorted);

	Ship* ship = Ship::cast(player);
	if (ship != nullptr)
		ship->tractor_all(loot);
}
