#include <math.h>
#include <wchar.h>

#include <algorithm>
#include <iterator>
#include <map>
#include <string>

#include <Common/CAttachedEquip.h>
#include <Common/CArchGroup.h>
#include <Common/CEScanner.h>
#include <Common/CEqObj.h>
#include <Common/CEquipTraverser.h>
#include <Common/CLoot.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/Common.h>
#include <Common/EquipDescList.h>
#include <Common/EquipDescVector.h>
#include <Common/IBehaviorManager.h>
#include <Common/BehaviorTypes.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <Server/IServer.h>

#include "Config.h"
#include "cmn/BeamSegment.h"
#include "cmn/Font.h"
#include "cmn/Letterbox.h"
#include "cmn/OpenGL.h"
#include "cmn/ResourceString.h"
#include "cmn/RGBA.h"
#include "cmn/Timing.h"
#include "cmn/WString.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "network/ServerConnect.h"
#include "nn/NN_Chat.h"
#include "nn/NN_Help.h"
#include "nn/NN_Messaging.h"
#include "nn/NN_Scanner.h"
#include "nn/NN_Trade.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/ToolTip.h"
#include "space/ClientHandlers.h"
#include "space/HUD.h"
#include "space/HUD_Core.h"
#include "space/HUD_Target.h"
#include "space/HUD_Targetable_Objects.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * space/HUD_Target.cpp
 *
 * The HUD's target window: the object the player's ship targets in the view
 * of space/HUD_Target_Base.cpp with a scan line moving over its hardpoints
 * while the scanner window is open, its name and its sub-target's (typed
 * out), its rank, and the buttons of the target. The window switches between
 * the target, the contact list (space/HUD_ContactList.cpp draws into it) and
 * the formation list. Collapsed, the window is its open button and a bar of
 * the action buttons; opening moves them out of the bar and scales the frame
 * up, closing does the reverse.
 */

HUD_Target* hudTarget = nullptr;

bool tradeRequestSent = false;

namespace
{
	HUDFACTORY<HUD_Target> factory("Target");

	// The voice line said when the target's cargo is scanned.
	const unsigned int SCANNING_CARGO = CreateID("scanning_cargo");

	// The refresh of the details (seconds).
	const float REFRESH_TIME = 1.0f;

	// How fast the names are typed out (milliseconds a character).
	const unsigned int TYPE_SPEED = 20;

	// The title's infocard (the trade request's chat line).
	const unsigned int TITLE_INFOCARD = 0x60070;

	// Within this the trade button shows; beyond it a trade is given up.
	const float TRADE_RANGE = 1500.0f;

	// The square of the distance beyond which the target's own target is let
	// go (an object that is not listed).
	const float TARGET_RANGE_SQUARED = 100000000.0f;

	// The scan line's point moves to the next hardpoint in this time.
	const float SCAN_STEP_TIME = 0.3f;

	// A pending trade request or the open trade window given up.
	void StopTrade()
	{
		g_pServer->StopTradeRequest(clientID);
		g_pServer->TerminateTrade(clientID, 0);
		tradeRequestSent = false;
	}

	// A hardpoint's name added to the target window's list
	// (IHardpoint::enumerate_hardpoints).
	void __cdecl AddHardpoint(const char* name, void* misc)
	{
		static_cast<HUD_Target*>(misc)->hardpoints.push_back(std::string(name));
	}
}

HUD_Target::HUD_Target(INI_Reader& ini)
{
	hudTarget = this;
	openPosition = Vector(-0.296f, -0.367f, 0.0f);
	nameText = nullptr;
	subTargetText = nullptr;
	scanButton = nullptr;
	tractorButton = nullptr;
	tradeButton = nullptr;
	previousButton = nullptr;
	nextButton = nullptr;
	commButton = nullptr;
	requestGroupButton = nullptr;
	mode = TARGET_MODE_CONTACT_LIST;
	shownMode = TARGET_MODE_CONTACT_LIST;
	HUDItem::name = "Target";
	setup(nullptr, 0);
	Win3D::name = "HUD_Target";
	viewCenter = Vector(-0.387f, -0.29f, -1.0f);
	type = "HUD_Target";
	viewHalfWidth = 0.11f;
	viewHalfHeight = 0.11f;
	viewObject = nullptr;
	hadObject = false;
	detailsTimer = 0.0f;
	partIndex = 0;
	partCount = 0;
	scannerOpen = false;
	hostile = false;
	rankShown = -1.0f;
	rank = 0.0f;
	formationShown = false;
	smallFont = Font::FindFont("HudSmall");
	playerNameFont = Font::FindFont("PlayerName");

	static const int EVENTS[] =
	{
		USER_TARGET, USER_NEXT_SUBTARGET, USER_PREV_SUBTARGET, USER_TARGET_CHANGED, USER_CONTACT_LIST,
		USER_SWITCH_TO_TARGET, USER_FORMATION_LIST, USER_TRACTOR_BEAM, USER_NEXT_ENEMY, USER_PREV_ENEMY,
		USER_CLOSEST_ENEMY, USER_FIRE_FORWARD, USER_GROUP_INVITE, USER_TRADE_REQUEST, USER_CLEAR_TARGET,
		USER_SCAN_CARGO
	};
	for (int event : EVENTS)
		add(event);

	firstUpdate = true;
}

HUD_Target::~HUD_Target()
{
	hudTarget = nullptr;
}

bool HUD_Target::setup(Win3D* parent, MsgArg param)
{
	frameWindow = create_static("TargetBackground", "Interface\\hud\\HUD_target.cmp", Vector(-0.3405f, -0.243f, -0.91f),
		nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
		Vector(0.0f, 0.0f, 0.0f));
	minimizedFrame = create_static("TargetMinimizedFrame", "Interface\\hud\\HUD_target_min.cmp",
		Vector(-0.4105f, -0.37f, -1.0f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false,
		true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
	size = WinSize(0.109f, 0.02f, 0.0f);
	mouseAreaOffset = Vector(-0.402f, -0.371f, 0.0f);
	openButton = create_button_control("HudTargetOpen", "interface\\hud\\hud_ShipTarget.3db", nullptr, "ui_window_open",
		nullptr, openPosition, nullptr, Vector(0.02f, 0.02f, 0.0f), false, true, false, false, 0x3FE, 0, 0);
	openButton->handle_message(BUTTON_SET_ROTATE, 1, 0);

	// The names, typed out; the typing starts at their places.
	nameText = create_text("TargetShipName", "HudSmall", Vector(-0.488f, -0.2f, 0.0f), nullptr, 0.205f, 0.03f, 1.0f, 0,
		1, 0, true);
	nameText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
	nameText->homePosition = Vector(-0.488f, -0.2f, 0.0f);
	subTargetText = create_text("SubtargetName", "HudSmall", Vector(-0.488f, -0.218f, 0.0f), nullptr, 0.205f, 0.03f,
		1.0f, 0, 1, 0, true);
	subTargetText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
	subTargetText->homePosition = Vector(-0.488f, -0.218f, 0.0f);

	previousButton = create_button_control("TargetPreviousButton", "interface\\hud\\HUD_previoussub.3db", nullptr,
		"ui_item_select", nullptr, Vector(-0.262f, -0.237f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0x420, 0, 0);
	nextButton = create_button_control("TargetNextButton", "interface\\hud\\HUD_nextsub.3db", nullptr, "ui_item_select",
		nullptr, Vector(-0.262f, -0.268f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true, false, false,
		0x41F, 0, 0);
	scanButton = create_button_control("TargetScanButton", "interface\\hud\\HUD_scanshipinactive.3db", nullptr,
		"ui_item_select", nullptr, Vector(-0.411f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0x440, 0, USER_SCAN_CARGO);
	tractorButton = create_button_control("TargetTractorButton", "interface\\hud\\HUD_tractorbeam2.3db", nullptr,
		"ui_item_select", nullptr, Vector(-0.411f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0xBC2, 0, USER_TRACTOR_BEAM);
	commButton = create_button_control("TargetCommButton", "interface\\hud\\HUD_communication.3db", nullptr,
		"ui_item_select", nullptr, Vector(-0.445f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0x3FD, 0, 0);
	requestGroupButton = create_button_control("TargetRequestGroupButton", "interface\\hud\\HUD_grouprequest.3db",
		nullptr, "ui_item_select", nullptr, Vector(-0.445f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false,
		true, false, false, 0x621, 0, 0);
	tradeButton = create_button_control("TargetTradeButton", "interface\\hud\\HUD_trade.3db", nullptr, "ui_item_select",
		nullptr, Vector(-0.202f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true, false, false, 0xBC3,
		0, 0);
	closeButton = create_button_control("TargetCloseButton", "interface\\NeuroNet\\Inventory\\x.3db", nullptr,
		"ui_select_item", nullptr, Vector(-0.386f, -0.308f, -0.5f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, IDS_CLOSE, 0, 0);
	contactListButton = create_button_control("SwitchToContactList", "interface\\hud\\HUD_contactlist.3db", nullptr,
		"ui_select_item", nullptr, Vector(-0.343f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0x448, 0, USER_CONTACT_LIST);
	targetButton = create_button_control("SwitchToTarget", "interface\\HUD\\HUD_targetedobject.3db", nullptr,
		"ui_select_item", nullptr, Vector(-0.377f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0x5FF, 0, USER_SWITCH_TO_TARGET);
	nextEnemyButton = create_button_control("NextEnemyButton", "interface\\HUD\\HUD_nextenemy.3db", nullptr,
		"ui_select_item", nullptr, Vector(-0.479f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0x3E2, 0, USER_CLOSEST_ENEMY);
	formationList = create_button_control("FormationList", "interface\\HUD\\HUD_formation.3db", nullptr,
		"ui_select_item", nullptr, Vector(-0.278f, -0.37f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true,
		false, false, 0x60C, 0, USER_FORMATION_LIST);
	formationList->handle_message(WIN_HIDE, 1, 0);
	rankText = create_text("TargetRankText", "HudSmall", Vector(-0.49f, -0.361f, 0.0f), nullptr, 0.228f, 0.03f, 0.9f,
		0, 1, 0x574, true);

	set_buttons(true);
	previousButton->handle_message(WIN_HIDE, 1, 0);
	nextButton->handle_message(WIN_HIDE, 1, 0);
	tradeButton->handle_message(WIN_HIDE, 1, 0);
	contactListButton->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_CONTACT_LIST, 0);
	targetButton->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_TARGET, 0);

	title.nodes.push_back(RDLNodePtr(StyleNode(RICHTEXT_NOTICE_STYLE)));
	if (RichText_ReadInfocard(TITLE_INFOCARD, title))
		RichText_RemoveLastParagraph(title);
	set_offset(Vector(0.0f, 0.0f, -1.0f));
	move_to(transform.translation);
	return WinControl::setup(parent, param);
}

void HUD_Target::set_buttons(bool on)
{
	frameWindow->handle_message(WIN_HIDE, on, 0);
	nameText->handle_message(WIN_HIDE, on, 0);
	subTargetText->handle_message(WIN_HIDE, on, 0);
	closeButton->handle_message(WIN_HIDE, on, 0);
	rankText->handle_message(WIN_HIDE, on, 0);
	previousButton->handle_message(WIN_HIDE, on, 0);
	nextButton->handle_message(WIN_HIDE, on, 0);
	tradeButton->handle_message(WIN_HIDE, on, 0);
}

int HUD_Target::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message == WIN_CLICKED)
	{
		if (arg1 == reinterpret_cast<MsgArg>(closeButton))
		{
			toggle();
			return 1;
		}
		if (viewObject.get() != nullptr)
		{
			if (arg1 == reinterpret_cast<MsgArg>(nextButton))
			{
				target_next_part();
				show_names();
				subTargetText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
				return 1;
			}
			if (arg1 == reinterpret_cast<MsgArg>(previousButton))
			{
				target_previous_part();
				show_names();
				subTargetText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
				return 1;
			}
			if (arg1 == reinterpret_cast<MsgArg>(requestGroupButton))
			{
				// A group invitation for another player's ship.
				if (Space_GetPlayer() != nullptr && viewObject.get() != nullptr)
				{
					CShip* ship = CShip::cast(view_object());
					if (ship != nullptr && ship->ownerPlayer)
						return KeyMap_SendEvent(USER_GROUP_INVITE, false);
				}
				return 1;
			}
			if (arg1 == reinterpret_cast<MsgArg>(commButton))
			{
				GameObject* player = Space_GetPlayer();
				if (player != nullptr && viewObject.get() != nullptr)
					g_pServer->Hail(player->get_id(), viewObject.get()->get_id(), Player_GetSystem());
				return 1;
			}
			if (arg1 == reinterpret_cast<MsgArg>(tradeButton))
				return KeyMap_SendEvent(USER_TRADE_REQUEST, false);
		}
	}
	return HUD_Target_Base::handle_message(message, arg1, arg2);
}

void HUD_Target::draw()
{
	if (Space_IsLoading() || Letterbox_IsOn())
		return;

	// While the parts move the trade button is drawn, while the frame scales
	// the frame alone.
	if ((ButtonMover::IsActive() || ButtonScaler::IsActive()) && tradeButton != nullptr && tradeButton->visible)
		tradeButton->draw();
	if (ButtonScaler::IsActive())
		frameWindow->draw();
	else
		HUD_Target_Base::draw();
}

void HUD_Target::update()
{
	// Opened or closed once as the interface state says.
	if (firstUpdate)
	{
		firstUpdate = false;
		if (HUD_HasInterfaceState(INTERFACE_TARGET_OPEN) != shown)
			toggle();
	}

	// The target's own target let go when that object is fully cloaked, or
	// is not listed and beyond 10000.
	IObjRW* targetTarget = verify_target();
	if (targetTarget != nullptr && HUDItem::target.get() != nullptr)
	{
		Simple* object = static_cast<Simple*>(ObjDB_FindByID(targetTarget->get_id(), OBJDB_SHIP));
		if (object != nullptr)
		{
			CShip* other = CShip::cast(object->cobj);
			if (other != nullptr && other->cloakPercentage >= 1.0f)
				HUDItem::target.get()->set_target(nullptr, SUBOBJ_ID_NONE, clientID);
			else if (!object->listed)
			{
				Vector offset = HUDItem::target.get()->get_position() - object->get_position();
				if (offset.magnitude_squared() > TARGET_RANGE_SQUARED)
					HUDItem::target.get()->set_target(nullptr, SUBOBJ_ID_NONE, clientID);
			}
		}
	}

	if (ButtonMover::IsActive() || ButtonScaler::IsActive())
	{
		openButton->handle_message(WIN_HIDE, shown && !ButtonMover::IsActive(), 0);
		ButtonScaler::Update();
		update_trade_button();
		HUD_Target_Base::update();
		return;
	}

	// The formation list's switch while the player's ship is in a formation:
	// its behaviour, followers in single player, two of the group's ships in
	// the database in multiplayer.
	if (shown)
	{
		bool formation = false;
		GameObject* player = Space_GetPlayer();
		CShip* own = CShip::cast(player);
		if (own != nullptr)
		{
			IBehaviorManager* behavior = own->get_behavior_interface();
			if (behavior != nullptr)
				formation = behavior->behaviorID == BEHAVIOR_FORMATION;
			if (SinglePlayer())
			{
				if (!formation && own->formationFollowers.size() != 0)
					formation = true;
			}
			else
			{
				int count = Player_GetFormationCount();
				bool leader = count != 0 && Player_GetFormationShip(0) == own->get_id();
				if (own->formationLeader.get() != nullptr || leader)
				{
					int members = 0;
					bool self = false;
					for (int i = 0; i < count; i++)
					{
						unsigned int id = Player_GetFormationShip(i);
						if (id != 0 && ObjDB_FindByID(id, OBJDB_SHIP) != nullptr)
						{
							if (id == player->get_id())
								self = true;
							members++;
						}
					}
					if (members > 1 && self)
						formation = true;
				}
			}
		}
		formationList->handle_message(WIN_HIDE, !formation, 0);
		if (!formation && mode == TARGET_MODE_FORMATION)
			mode = TARGET_MODE_CONTACT_LIST;
		formationShown = formation;
	}

	// The object shown is the target's own target; when it is gone while the
	// window is open, the contact list.
	CShip* ship = CShip::cast(watched_object());
	if (ship != nullptr)
	{
		IObjRW* ownTarget = verify_target();
		if (ownTarget == nullptr && hadObject && shown)
			mode = TARGET_MODE_CONTACT_LIST;
		set_object(ownTarget);
		hadObject = viewObject.get() != nullptr;
	}

	if (mode != shownMode)
	{
		contactListButton->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_CONTACT_LIST, 0);
		targetButton->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_TARGET, 0);
		formationList->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_FORMATION, 0);
	}

	// A hostile object gone: the closest enemy targeted.
	if (viewObject.get() == nullptr && hostile)
	{
		hostile = false;
		KeyMap_SendEvent(USER_CLOSEST_ENEMY, false);
		if (verify_target() != nullptr)
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_TARGET_CHANGE);
	}

	// The contact list or the formation list: the window's own controls.
	if (shown && mode != TARGET_MODE_TARGET)
	{
		if (shownMode == TARGET_MODE_TARGET)
		{
			WinControl::set_hidden(true);
			WinControl::show();
			frameWindow->show();
			closeButton->show();
			contactListButton->show();
			nextEnemyButton->show();
			targetButton->show();
			formationList->handle_message(WIN_HIDE, !formationShown, 0);
			detailsTimer = REFRESH_TIME;
		}
		shownMode = mode;
		Win3D::update();
		ButtonMover::Update();
		ButtonScaler::Update();
		update_details(false);
		return;
	}

	// The target: its names, rank and part buttons.
	if (shown && shownMode != TARGET_MODE_TARGET)
	{
		shownMode = mode;
		nameText->show();
		subTargetText->show();
		rankText->show();
		previousButton->show();
		nextButton->show();
		tradeButton->show();
		openButton->hide();
	}
	HUD_Target_Base::update();
	if (ship != nullptr && viewObject.get() != nullptr)
	{
		// The sub-target flashes; its name is typed out when it changes.
		unsigned short subTarget = ship->get_sub_target();
		bool changed = subTarget != flash.subObj;
		flash.update(static_cast<float>(Timing_GetDelta()), subTarget);
		if (shown && changed)
		{
			show_names();
			subTargetText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
		}
	}
	else
	{
		nameText->handle_message(WIN_HIDE, 1, 0);
		subTargetText->handle_message(WIN_HIDE, 1, 0);
		rankText->handle_message(WIN_HIDE, 1, 0);
		previousButton->hide();
		nextButton->hide();
		tradeButton->hide();
	}
	update_details(true);
}

void HUD_Target::update_details(bool full)
{
	detailsTimer += static_cast<float>(Timing_GetDelta());
	if (detailsTimer <= REFRESH_TIME)
		return;
	detailsTimer -= REFRESH_TIME;

	// The names coloured by the shown object's standing.
	if (shown && viewObject.get() != nullptr && full)
	{
		if (HUDItem::target.get() != nullptr && viewObject.get() != nullptr && nameText != nullptr &&
			subTargetText != nullptr)
		{
			RGBA color = NeuroNet_GetObjectColor(watched_object(), view_object());
			nameText->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
			subTargetText->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
		}
		show_names();
	}

	// The part buttons while there are parts (of a ship only a capital
	// ship's).
	CShip* ship = CShip::cast(view_object());
	bool parts = viewObject.get() != nullptr && partCount > 0;
	if (ship != nullptr && !(ship->type & OBJ_CAPITAL))
		parts = false;
	if (previousButton != nullptr && full)
		previousButton->handle_message(WIN_HIDE, !(parts && shown), 0);
	if (nextButton != nullptr && full)
		nextButton->handle_message(WIN_HIDE, !(parts && shown), 0);

	// The rank of a ship: its toughness (0 - 10000) when it changes.
	if (full)
	{
		if (ship != nullptr)
		{
			if (shown && !ButtonMover::IsActive())
			{
				rankText->show();
				rank = static_cast<float>(viewObject.get()->get_toughness());
				if (rank < 0.0f || rank > 10000.0f)
					rank = rankShown;
				if (rank != rankShown)
				{
					rankShown = rank;
					LoadResourceString(resourceModule, 0x619, NeuroNet_Text(), neuroNetBufferSize);
					swprintf(NeuroNet_Buffer(), neuroNetBufferSize, L" %d", static_cast<int>(rank));
					wcscat(NeuroNet_Text(), NeuroNet_Buffer());
					rankText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(NeuroNet_Text()), 0);
				}
			}
		}
		else
			rankText->hide();
	}

	// The scan button within the scanner's cargo scan range of a ship (no
	// loot); selected while the scanner window is open, which closes when
	// the button hides.
	CLoot* loot = CLoot::cast(view_object());
	float distance = 999999.0f;
	GameObject* player = Space_GetPlayer();
	if (loot == nullptr && ship != nullptr && player != nullptr)
		distance = (viewObject.get()->get_position() - player->get_position()).magnitude();
	if (scanButton != nullptr)
	{
		bool hide = true;
		if (loot == nullptr && ship != nullptr && player != nullptr)
		{
			CShip* own = CShip::cast(player);
			if (own != nullptr)
			{
				CEScanner* scanner = CEScanner::cast(own->equipManager.FindFirst(CEquip::SCANNER_TYPE));
				if (scanner != nullptr && distance <= scanner->ScannerArch()->cargoScanRange)
					hide = false;
			}
		}
		scanButton->handle_message(WIN_HIDE, hide, 0);
		Win3D* window = Win3D_Find("NN_Scanner");
		scannerOpen = window != nullptr;
		scanButton->handle_message(WIN_SET_SELECTED, scannerOpen, 0);
		if (window != nullptr && hide)
			window->handle_command(WIN_COMMAND_HIDE, 0, 0);
	}

	// The tractor button for loot; the comm button for ships that are no
	// player's, the group button for players'.
	if (tractorButton != nullptr)
		tractorButton->handle_message(WIN_HIDE, loot == nullptr, 0);
	if (commButton != nullptr)
	{
		bool playerShip = ship != nullptr && ship->player;
		commButton->handle_message(WIN_HIDE, ship == nullptr || playerShip, 0);
		requestGroupButton->handle_message(WIN_HIDE, !playerShip, 0);
	}
	update_trade_button();
}

void HUD_Target::update_trade_button()
{
	CShip* ship = CShip::cast(view_object());
	float distance = 999999.0f;
	GameObject* player = Space_GetPlayer();
	if (ship != nullptr && player != nullptr)
		distance = (viewObject.get()->get_position() - player->get_position()).magnitude();
	if (distance > TRADE_RANGE && (tradeRequestSent || tradeWindow != nullptr))
		StopTrade();

	if (tradeButton != nullptr)
	{
		bool show = tradeWindow == nullptr && distance <= TRADE_RANGE && ship != nullptr && ship->ownerPlayer &&
			ship->ownerPlayer != clientID;
		tradeButton->handle_message(WIN_HIDE, !show, 0);
	}
}

bool HUD_Target::handle(int event)
{
	if (NeuroNet_IsUnavailable())
		return false;
	GameObject* player = Space_GetPlayer();
	Ship* playerShip = player != nullptr ? Ship::cast(player) : nullptr;
	if (playerShip == nullptr)
		return false;
	CShip* ship = CShip::cast(player);
	if (ship == nullptr)
		return false;

	switch (event)
	{
	case USER_FIRE_FORWARD:
		player->fire_weapons(nullptr, 0, nullptr, clientID);
		return true;

	case USER_PREV_ENEMY:
	{
		IObjRW* enemy = ship->previous_enemy();
		if (enemy != nullptr)
			playerShip->target_object(enemy, SUBOBJ_ID_NONE);
		return true;
	}
	case USER_NEXT_ENEMY:
	{
		IObjRW* enemy = ship->next_enemy();
		if (enemy != nullptr)
			playerShip->target_object(enemy, SUBOBJ_ID_NONE);
		return true;
	}
	case USER_CLOSEST_ENEMY:
	{
		IObjRW* enemy = playerShip->find_nearest_enemy(clientID);
		if (enemy != nullptr)
			playerShip->target_object(enemy, SUBOBJ_ID_NONE);
		return true;
	}

	case USER_TRACTOR_BEAM:
	{
		CShip* watched = CShip::cast(watched_object());
		if (watched != nullptr)
			playerShip->tractor_object(watched->get_target());
		return true;
	}

	case USER_MINIMIZE_HUD:
	case USER_TARGET:
		toggle();
		return true;

	case USER_SCAN_CARGO:
	{
		detailsTimer = REFRESH_TIME;
		Win3D* scanner = Win3D_Find("NN_Scanner");
		if (scanner == nullptr)
			scan_cargo();
		else
			scanner->handle_command(WIN_COMMAND_HIDE, 0, 0);
		return true;
	}

	case USER_TARGET_CHANGED:
		// The names again (the event is left to the others).
		detailsTimer = REFRESH_TIME;
		if (!shown)
			return false;
		if (mode == TARGET_MODE_TARGET)
			show_names();
		return false;

	case USER_NEXT_SUBTARGET:
		target_next_part();
		show_names();
		subTargetText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
		return true;
	case USER_PREV_SUBTARGET:
		target_previous_part();
		show_names();
		subTargetText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
		return true;

	case USER_CONTACT_LIST:
		mode = TARGET_MODE_CONTACT_LIST;
		if (!shown)
			toggle();
		return true;
	case USER_FORMATION_LIST:
		mode = TARGET_MODE_FORMATION;
		if (!shown)
			toggle();
		return true;
	case USER_SWITCH_TO_TARGET:
		mode = TARGET_MODE_TARGET;
		if (!shown)
			toggle();
		detailsTimer = REFRESH_TIME;
		return true;

	case USER_GROUP_INVITE:
	{
		// A group message about the target's player.
		CShip* watched = CShip::cast(watched_object());
		IObjRW* object = watched != nullptr ? watched->get_target() : nullptr;
		if (object != nullptr)
		{
			CShip* other = CShip::cast(const_cast<CObject*>(object->cobject()));
			if (other != nullptr)
			{
				unsigned int owner = other->ownerPlayer;
				if (owner)
					Chat_SendGroupMessage(0, CHAT_ID(owner));
			}
		}
		return true;
	}

	case USER_TRADE_REQUEST:
		// A trade requested with the shown ship's player; the chat's log
		// gets the title and the player's name.
		if (!tradeRequestSent)
		{
			CSimple* simple = CSimple::cast(view_object());
			if (simple != nullptr && simple->ownerPlayer)
			{
				g_pServer->RequestTrade(clientID, simple->ownerPlayer);
				tradeRequestSent = true;
				RenderDisplayList* name = Chat_GetMemberName(CHAT_ID(simple->GetOwnerPlayer()));
				if (name != nullptr)
				{
					RenderDisplayList* line = Chat_NewLogLine();
					for (const RDLNodePtr& node : title.nodes)
						line->nodes.push_back(node);
					for (const RDLNodePtr& node : name->nodes)
						line->nodes.push_back(node);
					Chat_RebuildLog();
				}
			}
		}
		return true;

	case USER_CLEAR_TARGET:
		// (The event is left to the others.)
		if (HUDItem::target.get() != nullptr)
			HUDItem::target.get()->set_target(nullptr, SUBOBJ_ID_NONE, clientID);
		hostile = false;
		return false;
	}
	return false;
}

void HUD_Target::toggle()
{
	if (ButtonMover::IsActive() || ButtonScaler::IsActive())
		return;
	if (!shown)
	{
		// The open button, the action buttons and the minimised frame moved
		// out of the bar; MoveDone scales the frame up.
		ButtonMover::Begin(HUD_WINDOW_MOVE_TIME);
		ButtonMover::Add(openButton, openPosition, Vector(-0.375f, -0.27f, 0.0f));
		ButtonMover::Add(nextEnemyButton, Vector(-0.479f, -0.37f, 0.0f), Vector(-0.479f, -0.4f, 0.0f));
		ButtonMover::Add(scanButton, Vector(-0.411f, -0.37f, 0.0f), Vector(-0.411f, -0.4f, 0.0f));
		ButtonMover::Add(tractorButton, Vector(-0.411f, -0.37f, 0.0f), Vector(-0.411f, -0.4f, 0.0f));
		ButtonMover::Add(commButton, Vector(-0.445f, -0.37f, 0.0f), Vector(-0.445f, -0.4f, 0.0f));
		ButtonMover::Add(requestGroupButton, Vector(-0.445f, -0.37f, 0.0f), Vector(-0.445f, -0.4f, 0.0f));
		ButtonMover::Add(contactListButton, Vector(-0.343f, -0.37f, 0.0f), Vector(-0.343f, -0.4f, 0.0f));
		ButtonMover::Add(targetButton, Vector(-0.377f, -0.37f, 0.0f), Vector(-0.377f, -0.4f, 0.0f));
		ButtonMover::Add(minimizedFrame, Vector(-0.4105f, -0.37f, -1.0f), Vector(-0.4105f, -0.4f, -1.0f));
		detailsTimer = REFRESH_TIME;
		nameText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
		subTargetText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
	}
	else
	{
		// The frame scaled down; ScaleDone moves the controls back.
		set_buttons(true);
		ButtonScaler::Begin(HUD_WINDOW_MOVE_TIME);
		ButtonScaler::Add(frameWindow, 1.0f, 0.1f);
		formationList->hide();
	}
}

void HUD_Target::MoveDone()
{
	if (!shown)
	{
		set_buttons(false);
		openButton->hide();
		minimizedFrame->hide();
		ButtonScaler::Begin(HUD_WINDOW_MOVE_TIME);
		ButtonScaler::Add(frameWindow, 0.1f, 1.0f);
		ButtonScaler::Update();
	}
	else
	{
		shown = false;
		HUD_SetInterfaceStateBits(INTERFACE_TARGET_OPEN, false);
		contactListButton->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_CONTACT_LIST, 0);
		targetButton->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_TARGET, 0);
		formationList->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_FORMATION, 0);
		size = Vector(0.109f, 0.02f, 0.0f);
		mouseAreaOffset = Vector(-0.402f, -0.371f, 0.0f);
		detailsTimer = REFRESH_TIME;
	}
}

void HUD_Target::ScaleDone()
{
	if (!shown)
	{
		shown = true;
		HUD_SetInterfaceStateBits(INTERFACE_TARGET_OPEN, true);

		// The action buttons placed in the window.
		set_control_offset(nextEnemyButton, Vector(-0.465f, -0.171f, 0.0f));
		set_control_offset(scanButton, Vector(-0.397f, -0.171f, 0.0f));
		set_control_offset(tractorButton, Vector(-0.397f, -0.171f, 0.0f));
		set_control_offset(commButton, Vector(-0.431f, -0.171f, 0.0f));
		set_control_offset(requestGroupButton, Vector(-0.431f, -0.171f, 0.0f));
		set_control_offset(contactListButton, Vector(-0.295f, -0.171f, 0.0f));
		set_control_offset(targetButton, Vector(-0.329f, -0.171f, 0.0f));
		set_control_offset(formationList, Vector(-0.363f, -0.171f, 0.0f));
		if (mode != TARGET_MODE_TARGET)
		{
			WinControl::set_hidden(true);
			WinControl::show();
			frameWindow->show();
			closeButton->show();
			nameText->hide();
			subTargetText->hide();
			rankText->hide();
			previousButton->hide();
			nextButton->hide();
			tradeButton->hide();
		}
		else
		{
			openButton->hide();
			minimizedFrame->hide();
			show_names();
			rankText->show();
			previousButton->show();
			nextButton->show();
			tradeButton->show();
		}
		detailsTimer = REFRESH_TIME;
		contactListButton->show();
		targetButton->show();
		nextEnemyButton->show();
		formationList->handle_message(WIN_HIDE, !formationShown, 0);
		contactListButton->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_CONTACT_LIST, 0);
		targetButton->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_TARGET, 0);
		formationList->handle_message(WIN_SET_SELECTED, mode == TARGET_MODE_FORMATION, 0);
		size = Vector(0.131f, 0.117f, 0.0f);
		mouseAreaOffset = Vector(-0.379f, -0.266f, 0.0f);
	}
	else
	{
		ButtonMover::Begin(HUD_WINDOW_MOVE_TIME);
		ButtonMover::Add(openButton, Vector(-0.375f, -0.27f, 0.0f), openPosition);
		set_control_offset(nextEnemyButton, Vector(-0.479f, -0.4f, 0.0f));
		set_control_offset(scanButton, Vector(-0.411f, -0.4f, 0.0f));
		set_control_offset(tractorButton, Vector(-0.411f, -0.4f, 0.0f));
		set_control_offset(commButton, Vector(-0.445f, -0.4f, 0.0f));
		set_control_offset(requestGroupButton, Vector(-0.445f, -0.4f, 0.0f));
		set_control_offset(contactListButton, Vector(-0.343f, -0.4f, 0.0f));
		set_control_offset(targetButton, Vector(-0.377f, -0.4f, 0.0f));
		minimizedFrame->handle_message(WIN_HIDE, 0, 0);
		set_control_offset(minimizedFrame, Vector(-0.4105f, -0.4f, -1.0f));
		ButtonMover::Add(nextEnemyButton, Vector(-0.479f, -0.4f, 0.0f), Vector(-0.479f, -0.37f, 0.0f));
		ButtonMover::Add(scanButton, Vector(-0.411f, -0.4f, 0.0f), Vector(-0.411f, -0.37f, 0.0f));
		ButtonMover::Add(tractorButton, Vector(-0.411f, -0.4f, 0.0f), Vector(-0.411f, -0.37f, 0.0f));
		ButtonMover::Add(requestGroupButton, Vector(-0.445f, -0.4f, 0.0f), Vector(-0.445f, -0.37f, 0.0f));
		ButtonMover::Add(commButton, Vector(-0.445f, -0.4f, 0.0f), Vector(-0.445f, -0.37f, 0.0f));
		ButtonMover::Add(contactListButton, Vector(-0.343f, -0.4f, 0.0f), Vector(-0.343f, -0.37f, 0.0f));
		ButtonMover::Add(targetButton, Vector(-0.377f, -0.4f, 0.0f), Vector(-0.377f, -0.37f, 0.0f));
		ButtonMover::Add(minimizedFrame, Vector(-0.4105f, -0.4f, -1.0f), Vector(-0.4105f, -0.37f, -1.0f));
	}
}

IObjRW* HUD_Target::verify_target()
{
	CShip* ship = CShip::cast(watched_object());
	if (ship == nullptr)
		return nullptr;
	ship->VerifyTarget();
	if (viewObject.get() != nullptr)
	{
		GameObject* object = ObjDB_FindByID(viewObject.get()->get_id(), OBJDB_ANY);
		if (object == nullptr || object->is_vanished())
			HUDItem::target.get()->set_target(nullptr, SUBOBJ_ID_NONE, clientID);
	}
	return ship->get_target();
}

void HUD_Target::draw_sphere(CSimple* simple)
{
	RGBA color = ScaleColor(colorLightBlueAlpha, 0.8f);
	glColor4ubv(&color.r);
	Vector center;
	float radius = simple->get_physical_radius_r(center);
	DrawWireSphere(&camera, viewObject.get()->get_transform(), radius, 16, 16);
}

void HUD_Target::draw_flash(CSimple* simple)
{
	if (flash.subObj == SUBOBJ_ID_NONE)
		return;
	CEqObj* object = CEqObj::cast(simple);
	if (object == nullptr)
		return;
	Vector position;
	if (!object->get_sub_obj_center_of_mass(flash.subObj, position))
		position = viewObject.get()->get_position();
	Vector screen;
	if (camera.vector_to_screen(screen, position))
		flash.draw(&interfaceCamera, screen);
}

void HUD_Target::draw_view()
{
	if (viewObject.get() == nullptr || HUDItem::target.get() == nullptr || !GetConfigOption(CONFIG_SHIP_WIRES) ||
		mode != TARGET_MODE_TARGET)
		return;

	int viewport[4];
	glGetIntegerv(GL_VIEWPORT, viewport);
	set_view(GetConfigOption(CONFIG_TARGET_WINDOW_LOCK) != 0, -0.0125f);
	CSimple* simple = CSimple::cast(view_object());
	if (simple != nullptr)
	{
		if (simple->type & (OBJ_MOON | OBJ_PLANET | OBJ_SUN))
		{
			glDisable(GL_DEPTH_TEST);
			camera.set_fovy(45.0f);
			glPerspectiveCamera(&camera);
			draw_sphere(simple);
		}
		else
		{
			show_wire_parts();
			wire.Draw(&camera, viewObject.get()->get_transform());
		}
		draw_scan_line();
	}
	glCamera(&interfaceCamera);
	glViewport(viewport[0], viewport[1], viewport[2], viewport[3], __FILE__, __LINE__);
	draw_flash(simple);
}

void HUD_Target::show_names()
{
	if (nameText == nullptr || subTargetText == nullptr)
		return;
	nameText->handle_message(WIN_HIDE, 1, 0);
	subTargetText->handle_message(WIN_HIDE, 1, 0);
	nameText->handle_message(TEXT_SET_IDS, 1, 0);
	subTargetText->handle_message(TEXT_SET_IDS, 1, 0);
	if (viewObject.get() == nullptr)
		return;
	CSimple* simple = CSimple::cast(view_object());
	if (simple == nullptr)
		return;
	bool visible = shown && !ButtonMover::IsActive() && !ButtonScaler::IsActive();

	// An unvisited solar: its type's name alone.
	wchar_t type[128];
	if (HUD_IsUnvisitedSolar(simple))
	{
		if (!LoadResourceString(resourceModule, HUD_GetTypeName(simple), type, static_cast<int>(std::size(type))))
			type[0] = 0;
		nameText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(type), 0);
		nameText->handle_message(WIN_HIDE, !visible, 0);
		subTargetText->handle_message(WIN_HIDE, 1, 0);
		return;
	}

	// A player's ship in the player's names' font, a little lower.
	bool playerShip = false;
	CShip* ship = CShip::cast(simple);
	if (ship != nullptr && ship->player)
		playerShip = true;
	for (TextControl* text : { nameText, subTargetText })
	{
		text->set_font(playerShip ? playerNameFont : smallFont);
		text->offset = text->homePosition;
		if (playerShip)
			text->offset.y -= 0.004f;
		set_control_offset(text, text->offset);
	}

	wchar_t picked[256];
	WString label;
	if (HUD_Targetable_Objects_GetText(simple, label, 0, true))
	{
		// The HUD's name, and the picked sub-object's or the second name
		// under it.
		nameText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(label.str), 0);
		nameText->handle_message(WIN_HIDE, !visible, 0);
		if (flash.subObj != SUBOBJ_ID_NONE)
		{
			get_picked_name(picked);
			if (picked[0])
			{
				subTargetText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(picked), 0);
				subTargetText->handle_message(WIN_HIDE, !visible, 0);
				return;
			}
		}
		if (HUD_Targetable_Objects_GetText(simple, label, 1, true))
			subTargetText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(label.str), 0);
		subTargetText->handle_message(WIN_HIDE, !visible, 0);
		return;
	}

	// Else the pilot's name (or the object's) with the picked sub-object or
	// the ship's group under it.
	wchar_t name[256];
	wchar_t group[256];
	name[0] = 0;
	group[0] = 0;
	if (HUD_IsUnvisitedSolar(simple))
	{
		if (!LoadResourceString(resourceModule, HUD_GetTypeName(simple), type, static_cast<int>(std::size(type))))
			type[0] = 0;
		wcscpy(name, type);
	}
	else
	{
		bool named = false;
		WString pilot;
		Ship_GetPilotName(simple, pilot);
		if (pilot.str != nullptr && pilot.str[0])
		{
			wcscpy(name, pilot.str);
			named = true;
		}
		if (flash.subObj != SUBOBJ_ID_NONE)
		{
			get_picked_name(picked);
			if (picked[0])
				wcscpy(group, picked);
		}
		else if (ship != nullptr)
		{
			unsigned int ids = ship->get_group_name();
			if (ids)
			{
				if (!LoadResourceString(resourceModule, ids, type, static_cast<int>(std::size(type))))
					type[0] = 0;
				wcscpy(group, type);
			}
		}
		if (!named)
		{
			wchar_t objectName[128];
			if (!LoadResourceString(resourceModule, Ship_GetObjectName(simple), objectName,
					static_cast<int>(std::size(objectName))))
				objectName[0] = 0;
			wcscpy(name, objectName);
		}
	}
	nameText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(name), 0);
	nameText->handle_message(WIN_HIDE, !visible, 0);
	subTargetText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(group), 0);
	subTargetText->handle_message(WIN_HIDE, !visible, 0);
}

void HUD_Target::object_changed()
{
	flash.subObj = SUBOBJ_ID_NONE;
	Win3D* scanner = Win3D_Find("NN_Scanner");
	if (scanner != nullptr)
		scanner->handle_command(WIN_COMMAND_HIDE, 0, 0);

	if (viewObject.get() != nullptr)
	{
		NN_Help* help = static_cast<NN_Help*>(Win3D_Find("NN_Help"));
		if (help != nullptr)
			help->show_object(view_object());

		// The names coloured by its standing and typed out.
		if (HUDItem::target.get() != nullptr && viewObject.get() != nullptr && nameText != nullptr &&
			subTargetText != nullptr)
		{
			RGBA color = NeuroNet_GetObjectColor(watched_object(), view_object());
			nameText->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
			subTargetText->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
		}
		nameText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
		subTargetText->handle_message(TEXT_TYPE, 1, TYPE_SPEED);
		partCount = list_parts(parts);

		// The hardpoints of its model and of each child part, for the scan
		// line.
		hardpoints.clear();
		INSTANCE_INDEX instance = viewObject.get()->get_index();
		ARCHETYPE_INDEX arch = DALib::Engine->get_instance_archetype(instance);
		DALib::Engine->release_archetype(arch);
		DALib::Hardpoint->enumerate_hardpoints(AddHardpoint, arch, this);
		INSTANCE_INDEX child = INVALID_INSTANCE_INDEX;
		while ((child = DALib::Engine->get_instance_child_next(viewObject.get()->get_index(), 0, child)) !=
			INVALID_INSTANCE_INDEX)
		{
			arch = DALib::Engine->get_instance_archetype(child);
			DALib::Engine->release_archetype(arch);
			DALib::Hardpoint->enumerate_hardpoints(AddHardpoint, arch, this);
		}
		scanPoints = static_cast<int>(hardpoints.size());
		scanNext = 0;

		hostile = false;
		GameObject* player = Space_GetPlayer();
		if (viewObject.get() != nullptr && player != nullptr && NeuroNet_GetAttitude(player, view_object()) == -1)
			hostile = true;

		// The scanner window that was open shows the new object's cargo.
		if (scanner != nullptr)
			scan_cargo();
	}
	if (tradeRequestSent || tradeWindow != nullptr)
		StopTrade();
}

void HUD_Target::get_picked_name(wchar_t* name)
{
	*name = 0;
	if (flash.subObj == SUBOBJ_ID_NONE)
		return;
	CEqObj* object = CEqObj::cast(view_object());
	if (object == nullptr)
		return;

	// A collision group's type's name, else a connected attached
	// equipment's.
	unsigned int ids;
	CArchGroup* group = object->archGroupManager.FindByID(flash.subObj);
	if (group != nullptr)
		ids = NeuroNet_GetTypeName(group->GetCollisionGroupType());
	else
	{
		CAttachedEquip* equip = CAttachedEquip::cast(object->equipManager.FindByID(flash.subObj));
		if (equip == nullptr || !equip->IsConnected())
			return;
		ids = equip->EquipArch()->idsName;
	}
	wchar_t buffer[128];
	if (!LoadResourceString(resourceModule, ids, buffer, static_cast<int>(std::size(buffer))))
		buffer[0] = 0;
	wcscpy(name, buffer);
}

bool HUD_Target::on_mouse_button(const WinEvent* event)
{
	if (event->key == KEY_BUTTON0)
	{
		ToolTip_Hide();

		// A click on a part of the object shown targets it.
		if (pickedSubObj != SUBOBJ_ID_NONE && event->type == WINEVENT_PRESSED && viewObject.get() != nullptr)
		{
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SUBTARGET);
			HUD_TargetObject(view_object()->get_id(), pickedSubObj);
		}
	}
	return true;
}

void HUD_Target::target_next_part()
{
	if (partCount != list_parts(parts))
	{
		partCount = list_parts(parts);
		partIndex = 0;
	}
	if (partCount <= 0 || viewObject.get() == nullptr)
		return;
	if (++partIndex >= partCount)
		partIndex = 0;
	unsigned short id = part_id(parts, partIndex);
	if (id != SUBOBJ_ID_NONE)
	{
		HUD_TargetObject(viewObject.get()->get_id(), id);
	}
}

void HUD_Target::target_previous_part()
{
	if (partCount != list_parts(parts))
	{
		partCount = list_parts(parts);
		partIndex = 0;
	}
	if (partCount <= 0 || viewObject.get() == nullptr)
		return;
	if (--partIndex < 0)
		partIndex = partCount - 1;
	unsigned short id = part_id(parts, partIndex);
	if (id != SUBOBJ_ID_NONE)
	{
		HUD_TargetObject(viewObject.get()->get_id(), id);
	}
}

int HUD_Target::list_parts(std::map<unsigned short, INSTANCE_INDEX>& parts)
{
	parts.clear();
	CEqObj* object = CEqObj::cast(view_object());
	if (object != nullptr)
	{
		CArchGrpTraverser groups;
		for (CArchGroup* group = object->archGroupManager.Traverse(groups); group != nullptr;
			 group = object->archGroupManager.Traverse(groups))
			parts[group->GetID()] = group->GetRootIndex();

		CEquipTraverser equips(CEquip::ATTACHED_TYPES & ~CEquip::SHIELD_TYPE);
		for (CEquip* equip = object->equipManager.Traverse(equips); equip != nullptr;
			 equip = object->equipManager.Traverse(equips))
		{
			CAttachedEquip* attached = static_cast<CAttachedEquip*>(equip);
			if (attached->IsConnected() && attached->EquipArch()->idsName)
				parts[attached->GetID()] = attached->GetRootIndex();
		}
	}
	return static_cast<int>(parts.size());
}

void HUD_Target::next_scan_point(Vector& point)
{
	if (scanNext >= scanPoints)
		scanNext = 0;
	int index = scanNext++;
	if (scanNext >= scanPoints)
		scanNext = 0;

	INSTANCE_INDEX instance;
	HardpointInfo info;
	if (!FindHardpoint_OS(viewObject.get()->get_index(), hardpoints[index].c_str(), instance, info) || instance == -1)
		return;

	// In pixels from the pane's corner; the pane's centre when the point
	// does not project.
	Vector world = DALib::Engine->get_transform(instance).rotate_translate(info.point);
	if (!camera.vector_to_screen(point, world))
	{
		point.x = camera.center_x;
		point.y = camera.center_y;
	}
	else
	{
		const ViewRect* pane = camera.get_pane();
		point.x -= pane->x0;
		point.y -= pane->y0;
	}
}

void HUD_Target::draw_scan_line()
{
	if (!scannerOpen || scanPoints == 0)
	{
		scanRestart = true;
		return;
	}
	if (scanRestart)
	{
		scanRestart = false;
		next_scan_point(scanFrom);
		next_scan_point(scanTo);
		scanTime = 0.0f;
		scanCount = 0;
	}

	// The point moves to the next hardpoint every 0.3 seconds.
	scanTime += static_cast<float>(Timing_GetDelta());
	while (scanTime >= SCAN_STEP_TIME)
	{
		scanTime -= SCAN_STEP_TIME;
		scanFrom = scanTo;
		next_scan_point(scanTo);
	}
	float t = scanTime / SCAN_STEP_TIME;
	Vector delta = scanTo - scanFrom;
	Vector point;
	point.x = static_cast<float>(floor(delta.x * t + scanFrom.x + 0.49999f));
	point.y = static_cast<float>(floor(delta.y * t + scanFrom.y + 0.49999f));
	point.z = 0.0f;

	// A vertical and a horizontal line across the view in translucent red,
	// the last ten places fading behind.
	glDisable(GL_TEXTURE_2D);
	glDisable(GL_DEPTH_TEST);
	glOrthoCamera(&camera);
	glEnable(GL_BLEND);
	glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	RGBA red(255, 0, 0, 128);
	glColor4ubv(&red.r);
	glBegin(GL_LINES);
	float height = static_cast<float>(camera.pane.y1 - camera.pane.y0 + 1);
	float width = static_cast<float>(camera.pane.x1 - camera.pane.x0 + 1);
	glVertex3f(point.x, 0.0f, 0.0f);
	glVertex3f(point.x, height, 0.0f);
	glVertex3f(0.0f, point.y, 0.0f);
	glVertex3f(width, point.y, 0.0f);
	float alpha = 128.0f;
	float step = static_cast<float>(128 / (scanCount + 1));		// (an integer division)
	for (int i = scanCount - 1; i >= 0; i--)
	{
		alpha -= step;
		RGBA fade(255, 0, 0, static_cast<BYTE>(alpha));
		glColor4ubv(&fade.r);
		glVertex3f(scanTrail[i].x, 0.0f, 0.0f);
		glVertex3f(scanTrail[i].x, height, 0.0f);
		glVertex3f(0.0f, scanTrail[i].y, 0.0f);
		glVertex3f(width, scanTrail[i].y, 0.0f);
	}
	glEnd();

	if (scanCount < 10)
		scanTrail[scanCount++] = point;
	else
	{
		std::copy(scanTrail + 1, scanTrail + 10, scanTrail);
		scanTrail[9] = point;
	}
}

void HUD_Target::set_mode(int value)
{
	mode = value;
}

int HUD_Target::get_mode(bool now)
{
	if (now)
		return mode;
	if (shown && !ButtonMover::IsActive() && !ButtonScaler::IsActive())
		return mode;
	return TARGET_MODE_BUSY;
}

void HUD_Target::scan_cargo()
{
	GameObject* player = Space_GetPlayer();
	if (player == nullptr)
		return;
	IObjRW* object = nullptr;
	player->get_target(object);
	if (object == nullptr)
		return;
	unsigned int type;
	if (object->get_type(type) != 0 || !(type & OBJ_SHIPS))
		return;

	// The cargo asked for; the scanner opened with it and the target's
	// archetype.
	Messaging_Say(SCANNING_CARGO, false);
	EquipDescVector cargo;
	if (player->scan_cargo(object, cargo) == 0)
	{
		unsigned int archID = 0;
		const CObject* cobj = object->cobject();
		if (cobj != nullptr)
			archID = cobj->get_archetype()->archID.id;
		EquipDescList list(cargo);
		NN_Scanner_Open(list, archID);
	}
}
