#include <stdio.h>
#include <string.h>

#include <Common/AIOps.h>
#include <Common/BehaviorTypes.h>
#include <Common/CEqObj.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/IBehaviorManager.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <DALib/DALib.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/Timing.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/KeyMap.h"
#include "Interface/StaticControl.h"
#include "Interface/Win3D.h"
#include "network/ServerConnect.h"
#include "nn/NeuroNet.h"
#include "nn/NN_Messaging.h"
#include "nn/Player.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/HUD_Core.h"
#include "space/HUD_Maneuvers.h"
#include "space/HUD_Status.h"
#include "space/NameValue.h"
#include "space/Space.h"

/*
 * space/HUD_Maneuvers.cpp
 *
 * The HUD's maneuvers (HUD.ini's [Maneuvers]): the four buttons of HUD.ini's
 * maneuver lines in a frame along the screen's top, the tab with the cruise
 * button under the running maneuver's button, and the keys of the maneuvers,
 * the throttle, cruise, the engine, the brake, the strafes and the trail
 * distance. A maneuver started becomes the player's ship's directive
 * (start_maneuver) and the server is told; joining a formation asks its
 * leader first and starts when the answer comes (response).
 *
 * Only the list's first four maneuvers have buttons (the shipped file lists
 * four); a button without a maneuver is null.
 */

HUD_Maneuvers* hudManeuvers = nullptr;

namespace
{
	HUDFACTORY<HUD_Maneuvers> factory("Maneuvers");

	// The trail distance's least, most and step (the trail keys), and its
	// value when a trail starts.
	const float TRAIL_DISTANCE_MIN = 20.0f;
	const float TRAIL_DISTANCE_MAX = 2000.0f;
	const float TRAIL_DISTANCE_STEP = 20.0f;
	const float TRAIL_DISTANCE_START = 100.0f;

	// The throttle's step for a turn of the mouse wheel.
	const float THROTTLE_WHEEL_STEP = 0.2f;

	// How far ahead a goto without a target flies, and a face without one
	// looks (along the ship's -z).
	const float GOTO_AHEAD = 100000.0f;
	const float FACE_AHEAD = 10000.0f;

	// What external_player_evaluate answers when the ship's behaviours refuse
	// the maneuver.
	const int MANEUVER_REFUSED = 2;

	// The request_event type of a formation's request.
	const unsigned int REQUEST_FORMATION = 1;

	// The places of the first four maneuvers' buttons.
	const Vector BUTTON_POSITIONS[4] =
	{
		Vector(0.0f, 0.231f, 0.3f),
		Vector(-0.12f, 0.231f, 0.015f),
		Vector(-0.07f, 0.231f, 0.015f),
		Vector(-0.03f, 0.231f, 0.015f)
	};

	const char* const TAB_MODEL = "Interface\\Baseside\\CITY_maneuvertab1.cmp";

	// The maneuvers whose names have key events.
	const NameValue MANEUVER_KEYS[4] =
	{
		{ "Dock", USER_MANEUVER_DOCK },
		{ "Goto", USER_MANEUVER_GOTO },
		{ "Formation", USER_MANEUVER_FORMATION },
		{ "FreeFlight", USER_MANEUVER_FREE_FLIGHT }
	};

	// The frame's models by the number of buttons shown, 1 - 9.
	const char* const FRAME_MODELS[9] =
	{
		"Interface\\HUD\\HUD_maneuverbox2.cmp",
		"Interface\\HUD\\HUD_maneuverbox3.cmp",
		"Interface\\HUD\\HUD_maneuverbox4.cmp",
		"Interface\\HUD\\HUD_maneuverbox5.cmp",
		"Interface\\HUD\\HUD_maneuverbox6.cmp",
		"Interface\\HUD\\HUD_maneuverbox7.cmp",
		"Interface\\HUD\\HUD_maneuverbox8.cmp",
		"Interface\\HUD\\HUD_maneuverbox9.cmp",
		"Interface\\HUD\\HUD_maneuverbox9.cmp"
	};

	// The keys the window handles.
	const int MANEUVER_EVENTS[] =
	{
		USER_MANEUVER_TRAIL, USER_MANEUVER_EVADE, USER_MANEUVER_DOCK, USER_MANEUVER_GOTO, USER_MANEUVER_FACE,
		USER_MANEUVER_ENGINEKILL, USER_MANEUVER_BRAKE_REVERSE, USER_MANEUVER_DRASTIC_EVADE, USER_MANEUVER_FORMATION,
		USER_MANEUVER_STRAFE, USER_MANEUVER_FREE_FLIGHT, USER_CRUISE, USER_MANEUVER_TRAIL_CLOSER,
		USER_MANEUVER_TRAIL_FARTHER, USER_MANEUVER_CORKSCREW_EVADE, USER_MANEUVER_SLIDE_EVADE,
		USER_MANEUVER_SLIDE_EVADE_RIGHT, USER_MANEUVER_SLIDE_EVADE_LEFT, USER_MANEUVER_SLIDE_EVADE_UP,
		USER_MANEUVER_SLIDE_EVADE_DOWN, USER_INC_THROTTLE, USER_DEC_THROTTLE, USER_WHEEL, USER_CANCEL
	};

	// The player's ship's behaviour manager as it is (nullptr: no ship, or
	// none made yet - HUD.cpp's helper makes one).
	IBehaviorManager* ExistingPlayerBehavior()
	{
		CShip* ship = CShip::cast(Space_GetPlayer());
		return ship != nullptr ? ship->get_behavior_interface() : nullptr;
	}

	// Where a window's mouse area is: its model's transform, else its
	// position plus its offset; moved by the area's offset.
	Transform AreaTransform(StaticControl* control)
	{
		Transform t;
		if (control->object.is_valid())
			t = DALib::Engine->get_transform(control->object.instance);
		else
			t.translation = control->get_position();
		t.translation += control->mouseAreaOffset;
		return t;
	}

	// The strafe burst of a slide key (StrafeDir), 0 for another key.
	int StrafeDirection(int event)
	{
		switch (event)
		{
		case USER_MANEUVER_SLIDE_EVADE_LEFT:
			return 1;
		case USER_MANEUVER_SLIDE_EVADE_RIGHT:
			return 2;
		case USER_MANEUVER_SLIDE_EVADE_UP:
			return 3;
		case USER_MANEUVER_SLIDE_EVADE_DOWN:
			return 4;
		default:
			return 0;
		}
	}

	bool IsSlideKey(int event)
	{
		return StrafeDirection(event) != 0;
	}
}

bool NameValue::find(const char* key, unsigned int& result, unsigned int count) const
{
	for (unsigned int i = 0; i < count; i++)
	{
		const NameValue& entry = this[i];
		if (entry.name != nullptr && _stricmp(key, entry.name) == 0)
		{
			result = entry.value;
			return true;
		}
	}
	return false;
}

HUD_Maneuvers::HUD_Maneuvers(INI_Reader& ini)
{
	hudManeuvers = this;
	while (ini.read_value())
	{
		if (!ini.is_value("maneuver"))
			continue;
		Maneuver maneuver;
		maneuver.nickname = ini.get_value_string(0);
		maneuver.toolTip = static_cast<int>(ini.get_value_float(1));
		maneuver.toolTip2 = static_cast<int>(ini.get_value_float(2));
		maneuver.iconName = ini.get_value_string(3);
		unsigned int key;
		maneuver.key = MANEUVER_KEYS->find(maneuver.nickname, key, 4) ? key : 0;
		maneuver.behavior = BehaviorTypes::get_behavior_id(maneuver.nickname);
		maneuver.litIconName = ini.get_value_string(4);
		maneuver.icon = ButtonControl_FindIcon(static_cast<const char*>(maneuver.iconName));
		maneuver.litIcon = ButtonControl_FindIcon(static_cast<const char*>(maneuver.litIconName));
		maneuvers.push_back(maneuver);
	}
	HUDItem::name = "Maneuvers";
	setup(nullptr, 0);
	Win3D::name = "HUD_Maneuvers";
	type = "HUD_Maneuvers";
	requestState = 0;
	formationTarget = nullptr;
	trailDistance = TRAIL_DISTANCE_START;
	unknown3B0 = 0;
	frameCount = 0;
	throttleRate = 0.0f;
	tabModel = 1;
}

HUD_Maneuvers::~HUD_Maneuvers()
{
	hudManeuvers = nullptr;
}

bool HUD_Maneuvers::setup(Win3D* parent, MsgArg param)
{
	frame = create_static("ManeuverFrame", "Interface\\HUD\\HUD_maneuverbox9.cmp", Vector(0.0f, 0.176f, -0.5f), nullptr,
		Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
	frameCount = 9;
	frameSize.set(&frame->object);

	for (int i = 0; i < 4; i++)
	{
		buttons[i] = nullptr;
		if (i >= static_cast<int>(maneuvers.size()))
			continue;
		char name[256];
		sprintf(name, "ManeuverButton%d", i);
		const Maneuver& maneuver = maneuvers[i];
		ButtonControl* button = create_button_control(name, maneuver.iconName, nullptr, "ui_select_item", nullptr,
			BUTTON_POSITIONS[i], nullptr, Vector(0.014f, 0.014f, 0.0f), false, true, false, false, maneuver.toolTip, 0,
			maneuver.key);
		buttons[i] = button;
		button->homePosition = BUTTON_POSITIONS[i];
		button->handle_message(WIN_HIDE, 1, 0);
	}

	tab = create_static("ManeuverTab", TAB_MODEL, Vector(0.0f, 0.292f, -1.0f), nullptr, Vector(0.0f, 0.0f, 0.0f), false,
		false, false, true, false, false, true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
	tab->handle_message(WIN_HIDE, 1, 0);
	tabSize.set(&tab->object);

	cruiseButton = create_button_control("ManeuverCruiseButton", "interface\\HUD\\hud_mnvrwarp.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.0f, 0.297f, 0.0f), nullptr, Vector(0.014f, 0.014f, 0.0f), false, true, false,
		false, 3065, 0, USER_CRUISE);
	cruiseButton->handle_message(WIN_HIDE, 1, 0);

	for (int event : MANEUVER_EVENTS)
		add(event);

	set_offset(Vector(0.0f, 0.0f, -1.0f));
	move_to(transform.translation);
	return WinControl::setup(parent, param);
}

bool HUD_Maneuvers::handle(int event)
{
	if (event == USER_MANEUVER_BRAKE_REVERSE && !KeyMap_GetState()->down)
	{
		HUD_SetBrakeReverse(false);
		return true;
	}

	// While the neural net holds the input or in the letterbox only a slide
	// key let go of is taken: the strafe stops.
	if (NeuroNet_IsUnavailable() || Letterbox_IsOn())
	{
		if (IsSlideKey(event) && !KeyMap_GetState()->down)
		{
			HUD_StrafeBurst(0);
			return true;
		}
		return false;
	}

	IBehaviorManager* behavior = ExistingPlayerBehavior();
	if (behavior == nullptr)
		return false;
	int current = behavior->behaviorID;

	switch (event)
	{
	case USER_MANEUVER_TRAIL_CLOSER:
		if (current == BEHAVIOR_TRAIL)
		{
			trailDistance -= TRAIL_DISTANCE_STEP;
			if (trailDistance < TRAIL_DISTANCE_MIN)
				trailDistance = TRAIL_DISTANCE_MIN;
			HUD_SetDirection(0.0f, 0.0f, trailDistance);
		}
		return true;

	case USER_MANEUVER_TRAIL_FARTHER:
		if (current == BEHAVIOR_TRAIL)
		{
			trailDistance += TRAIL_DISTANCE_STEP;
			if (trailDistance > TRAIL_DISTANCE_MAX)
				trailDistance = TRAIL_DISTANCE_MAX;
			HUD_SetDirection(0.0f, 0.0f, trailDistance);
		}
		return true;

	case USER_MANEUVER_CORKSCREW_EVADE:
		start_maneuver(BEHAVIOR_EVADE, false);
		return true;

	case USER_MANEUVER_SLIDE_EVADE_LEFT:
	case USER_MANEUVER_SLIDE_EVADE_RIGHT:
	case USER_MANEUVER_SLIDE_EVADE_UP:
	case USER_MANEUVER_SLIDE_EVADE_DOWN:
		// Pressed: its burst; let go of: the burst of another slide key still
		// held, or none.
		if (KeyMap_GetState()->down)
			HUD_StrafeBurst(StrafeDirection(event));
		else if (KeyMap_IsCmdKeyDown(USER_MANEUVER_SLIDE_EVADE_LEFT))
			HUD_StrafeBurst(StrafeDirection(USER_MANEUVER_SLIDE_EVADE_LEFT));
		else if (KeyMap_IsCmdKeyDown(USER_MANEUVER_SLIDE_EVADE_RIGHT))
			HUD_StrafeBurst(StrafeDirection(USER_MANEUVER_SLIDE_EVADE_RIGHT));
		else if (KeyMap_IsCmdKeyDown(USER_MANEUVER_SLIDE_EVADE_UP))
			HUD_StrafeBurst(StrafeDirection(USER_MANEUVER_SLIDE_EVADE_UP));
		else if (KeyMap_IsCmdKeyDown(USER_MANEUVER_SLIDE_EVADE_DOWN))
			HUD_StrafeBurst(StrafeDirection(USER_MANEUVER_SLIDE_EVADE_DOWN));
		else
			HUD_StrafeBurst(0);
		return true;

	case USER_CRUISE:
		HUD_SetCruise(!HUD_IsCruiseEngaged());
		return true;

	case USER_CANCEL:
	{
		if (NeuroNet_IsWindowOpen())
			return false;

		// In the turret's view the cancel key leaves it.
		if (!hudStatus->rearView && hudStatus->turretView)
		{
			KeyMap_SendEvent(USER_AUTO_TURRET, false);
			return true;
		}

		CShip* ship = CShip::cast(Space_GetPlayer());
		if (ship != nullptr && !ship->is_launching())
		{
			int running = ship->get_behavior_interface()->behaviorID;
			bool cancelled = false;
			if (running != BEHAVIOR_NONE && running != BEHAVIOR_FREE_FLIGHT)
			{
				if (!start_maneuver(BEHAVIOR_FREE_FLIGHT, false))
					return false;
				cancelled = true;
			}
			if (HUD_IsCruiseEngaged())
			{
				HUD_SetCruise(false);
				cancelled = true;
			}
			if (cancelled)
				Messaging_Say(CreateID("cancelled"), false);
		}
		return true;
	}

	case USER_MANEUVER_ENGINEKILL:
		HUD_SetEngineEngaged(!HUD_IsEngineActive());
		return true;

	case USER_MANEUVER_BRAKE_REVERSE:
		HUD_SetBrakeReverse(KeyMap_GetState()->down);
		return true;

	case USER_INC_THROTTLE:
		throttleRate = KeyMap_GetState()->down ? 1.0f : 0.0f;
		return true;

	case USER_DEC_THROTTLE:
		if (HUD_IsCruiseEngaged())
			HUD_SetCruise(false);
		throttleRate = KeyMap_GetState()->down ? -1.0f : 0.0f;
		return true;

	case USER_WHEEL:
		if (mouseWheel < 0)
		{
			float throttle = HUD_GetThrottle() - THROTTLE_WHEEL_STEP;
			if (throttle < 0.0f)
				throttle = 0.0f;
			HUD_SetThrottle(throttle);
		}
		else if (mouseWheel > 0)
		{
			float throttle = HUD_GetThrottle() + THROTTLE_WHEEL_STEP;
			if (throttle > 1.0f)
				throttle = 1.0f;
			HUD_SetThrottle(throttle);
		}
		return true;

	case USER_MANEUVER_TRAIL:
	case USER_MANEUVER_EVADE:
	case USER_MANEUVER_DOCK:
	case USER_MANEUVER_GOTO:
	case USER_MANEUVER_FACE:
	case USER_MANEUVER_DRASTIC_EVADE:
	case USER_MANEUVER_FORMATION:
	case USER_MANEUVER_STRAFE:
	case USER_MANEUVER_FREE_FLIGHT:
		// The maneuver of the list's first four whose key it is.
		for (int i = 0; i < 4; i++)
		{
			if (buttons[i] != nullptr && maneuvers[i].key == event)
			{
				choose_maneuver(maneuvers[i]);
				break;
			}
		}
		return true;

	default:
		return false;
	}
}

void HUD_Maneuvers::update_disabled()
{
	if (Mouse_IsEnabled() && Space_GetPlayer() != nullptr && !Letterbox_IsOn())
		set_hidden(false);
	Win3D::update_disabled();
}

void HUD_Maneuvers::update()
{
	if (throttleRate != 0.0f)
	{
		float throttle = HUD_GetThrottle() + static_cast<float>(Timing_GetDelta() * throttleRate);
		if (throttle > 1.0f)
			throttle = 1.0f;
		if (throttle < 0.0f)
			throttle = 0.0f;
		HUD_SetThrottle(throttle);
	}
	if (Mouse_IsEnabled() && GetConfigOption(CONFIG_INTERFACE) && GetConfigOption(CONFIG_HUD) &&
		Space_GetPlayer() != nullptr && !Letterbox_IsOn())
		update_buttons();
	else
		set_hidden(true);
	Win3D::update();
}

void HUD_Maneuvers::draw()
{
	if (Space_IsLoading())
		return;

	// With the option autohide_maneuver_bar only while the mouse is on the
	// frame or on the tab.
	if (PerfOptions::FindCallback("autohide_maneuver_bar")->applied > 0.999)
	{
		if (!frameSize.hit(AreaTransform(frame), Win3D_GetMousePosition()) &&
			!tabSize.hit(AreaTransform(tab), Win3D_GetMousePosition()))
			return;
	}
	WinControl::draw();
}

void HUD_Maneuvers::update_buttons()
{
	GameObject* player = Space_GetPlayer();
	if (player == nullptr)
		return;
	IBehaviorManager* behavior = CShip::cast(player)->get_behavior_interface();
	int current = behavior->behaviorID;

	// The buttons in the order 0, 2, 1, 3: each shown - its own model, the lit
	// one while its behaviour runs or the mouse is on it -, or, when the
	// ship's behaviours refuse it, grey with the lit model. The cancel button
	// and the drastic evade's only while they run; the trade lane's dock is
	// never grey while the lane is disrupted. The last one shown that way is
	// marked running.
	const int order[4] = { 0, 2, 1, 3 };
	int shown = 0;
	Maneuver* running = nullptr;
	for (int i : order)
	{
		ButtonControl* button = buttons[i];
		if (button == nullptr)
			continue;
		Maneuver& maneuver = maneuvers[i];
		maneuver.running = false;
		bool offered = (maneuver.behavior != BEHAVIOR_NONE && maneuver.behavior != BEHAVIOR_DRASTIC_EVADE) ||
			current == maneuver.behavior;
		bool allowed = behavior->external_player_evaluate(maneuver.behavior) != MANEUVER_REFUSED ||
			(maneuver.behavior == BEHAVIOR_DOCK && is_lane_disrupted()) || current == maneuver.behavior;
		shown++;
		button->handle_message(WIN_HIDE, 0, 0);
		if (offered && allowed)
		{
			running = &maneuver;
			button->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&colorGrey), 0);
			bool lit = maneuver.behavior == current;
			button->handle_message(WIN_SET_SELECTED, lit, 0);
			if ((lit || (!NeuroNet_IsUnavailable() && button->hit_test(Win3D_GetMousePosition()))) &&
				maneuver.litIconName.len != 0)
			{
				button->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(
					static_cast<const char*>(maneuver.litIconName)), 0);
				button->icon = maneuver.litIcon;
			}
			else
			{
				button->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(
					static_cast<const char*>(maneuver.iconName)), 0);
				button->icon = maneuver.icon;
			}
		}
		else
		{
			button->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(
				static_cast<const char*>(maneuver.litIconName)), 0);
			button->icon = maneuver.litIcon;
			button->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&colorGrey), 1);
		}
	}
	if (running != nullptr)
		running->running = true;

	// The frame fitted, the visible buttons side by side 0.04 apart about the
	// middle.
	set_frame_model(shown);
	float x = (shown & 1) ? 0.0f : 0.02f;
	x -= shown / 2 * 0.04f;
	for (ButtonControl* button : buttons)
	{
		if (button != nullptr && button->visible)
		{
			Vector offset(x, 0.1777f, 0.5f);
			button->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
			x += 0.04f;
		}
	}
	show_tab(current);
}

void HUD_Maneuvers::show_tab(int current)
{
	if (current != BEHAVIOR_FREE_FLIGHT && current != BEHAVIOR_GOTO && current != BEHAVIOR_TRAIL &&
		current != BEHAVIOR_EVADE && current != BEHAVIOR_DOCK)
	{
		tab->handle_message(WIN_HIDE, 1, 0);
		cruiseButton->handle_message(WIN_HIDE, 1, 0);
		return;
	}

	// Under the button of the behaviour: goto's the second, dock's the third,
	// the others' the first.
	tab->handle_message(WIN_HIDE, 0, 0);
	int index = 0;
	if (current == BEHAVIOR_GOTO)
		index = 1;
	else if (current == BEHAVIOR_DOCK)
		index = 2;
	Vector offset(0.0f, 0.0f, 0.0f);
	if (buttons[index] != nullptr)
		buttons[index]->handle_message(WIN_GET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
	if (tabModel != 1)
	{
		tabModel = 1;
		tab->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(TAB_MODEL), 0);
		tabSize.set(&tab->object);
	}
	offset.x *= 2.0f;
	offset.y = 0.2938f;
	offset.z = -1.0f;
	tab->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);

	// The cruise button above the tab, 0.032 to the left but for goto, free
	// flight and dock; lit while cruise is on.
	cruiseButton->handle_message(WIN_HIDE, 0, 0);
	if (current != BEHAVIOR_GOTO && current != BEHAVIOR_FREE_FLIGHT && current != BEHAVIOR_DOCK)
		offset.x -= 0.032f;
	offset.y = 0.297f;
	offset.z = 0.0f;
	cruiseButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
	cruiseButton->handle_message(WIN_SET_SELECTED, HUD_IsCruiseEngaged(), 0);
}

int HUD_Maneuvers::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message == WIN_CLICKED && Space_GetPlayer() != nullptr)
	{
		for (int i = 0; i < 4; i++)
		{
			if (reinterpret_cast<MsgArg>(buttons[i]) == arg1)
			{
				choose_maneuver(maneuvers[i]);
				break;
			}
		}
	}
	return 0;
}

bool HUD_Maneuvers::start_maneuver(int maneuver, bool answered)
{
	CShip* ship = CShip::cast(Space_GetPlayer());
	if (ship == nullptr)
		return false;
	IBehaviorManager* behavior = ship->get_behavior_interface();
	bool result = false;
	IDirectiveInfo info;
	info.behavior = maneuver;
	info.fireWeapons = 0;
	info.kind = 1;

	switch (maneuver)
	{
	case BEHAVIOR_NONE:
	case BEHAVIOR_FREE_FLIGHT:
	{
		IDirectiveInfo cancel;
		cancel.fireWeapons = 0;
		cancel.kind = 1;
		cancel.behavior = BEHAVIOR_FREE_FLIGHT;
		result = behavior->set_current_directive(cancel, nullptr);
		HUD_ResetDirection();
		break;
	}

	case BEHAVIOR_TRAIL:
	{
		IObjRW* target = ship->get_target();
		if (target == nullptr)
			return false;
		pub::AI::DirectiveTrailOp op;
		op.target = target->get_id();
		op.distance = trailDistance;
		op.unknown14 = unknown3B0;
		result = behavior->set_current_directive(info, &op);
		break;
	}

	case BEHAVIOR_STRAFE:
	{
		IObjRW* target = ship->get_target();
		if (target == nullptr)
			return false;
		pub::AI::DirectiveStrafeOp op;
		op.target = target->get_id();
		result = behavior->set_current_directive(info, &op);
		break;
	}

	case BEHAVIOR_FACE:
	{
		// The target, else a point far ahead.
		pub::AI::DirectiveFaceOp op;
		IObjRW* target = ship->get_target();
		if (target != nullptr)
		{
			op.target = target->get_id();
			op.faceType = 1;
		}
		else
		{
			op.faceType = 2;
			op.position = ship->get_orientation().get_k() * -FACE_AHEAD + ship->get_position();
			op.target = 0;
		}
		op.engineKill = true;
		result = behavior->set_current_directive(info, &op);
		break;
	}

	case BEHAVIOR_GOTO:
	{
		// The target, to a range by its type and size (at least 100), else a
		// point far ahead (the direction reset).
		pub::AI::DirectiveGotoOp op;
		op.keepMoving = false;
		IObjRW* target = ship->get_target();
		if (target != nullptr)
		{
			op.gotoType = 0;
			op.target = target->get_id();
			float radius = 0.0f;
			Vector center;
			target->get_physical_radius(radius, center);
			unsigned int type;
			float factor = 1.0f;
			target->get_type(type);
			if (type & (OBJ_FIGHTER | OBJ_FREIGHTER))
				factor = 5.0f;
			else if (type & (OBJ_GUNBOAT | OBJ_TRANSPORT))
				factor = 2.0f;
			else if (type & (OBJ_CRUISER | OBJ_CAPITAL | OBJ_MINING))
				factor = 1.0f;
			else if (type & (OBJ_MOON | OBJ_PLANET | OBJ_SUN | OBJ_BLACKHOLE))
				factor = 0.5f;
			else if (type & OBJ_SOLARS)
				factor = 1.0f;
			op.range = factor * radius;
			if (op.range < 100.0f)
				op.range = 100.0f;
			if (type == OBJ_WAYPOINT)
				op.range = 100.0f;
			else if (type == OBJ_TRADELANE_RING)
				op.range = 750.0f;
		}
		else
		{
			op.gotoType = 1;
			op.position = ship->get_orientation().get_k() * -GOTO_AHEAD + ship->get_position();
			op.range = 500.0f;
		}
		result = behavior->set_current_directive(info, &op);
		if (target == nullptr)
			HUD_ResetDirection();
		break;
	}

	case BEHAVIOR_FORMATION:
	{
		// Answered: the formation joined (the result not kept). Else the
		// target's formation - its leader - asked to be joined (a dock stopped
		// meanwhile); the answer comes to response().
		if (answered)
		{
			pub::AI::DirectiveFormationOp op;
			behavior->set_current_directive(info, &op);
			break;
		}
		if (requestState == 1)
			break;
		formationTarget = ship->get_target();
		if (formationTarget.get() != nullptr)
		{
			IObjRW* leader = nullptr;
			formationTarget.get()->get_formation_leader(leader);
			if (leader != nullptr)
				formationTarget = leader;
			requestState = 1;
			if (behavior->behaviorID == BEHAVIOR_DOCK)
			{
				info.kind = 0;
				behavior->set_current_directive(info, nullptr);
			}
			const unsigned int leaderID = formationTarget.get()->get_id();
			const unsigned int param = 0;
			target.get()->request_event(REQUEST_FORMATION, leaderID, param, 0, this);
		}
		return true;
	}

	case BEHAVIOR_DOCK:
	{
		IObjRW* target = ship->get_target();
		if (target == nullptr)
			return false;
		pub::AI::DirectiveDockOp op;
		op.target = target->get_id();
		result = behavior->set_current_directive(info, &op);
		break;
	}

	case BEHAVIOR_CRUISE:
	case BEHAVIOR_LOOT:
		result = behavior->set_current_directive(info, nullptr);
		break;
	}

	// The server told: the ship, its target, the maneuver.
	IObjRW* shipTarget = ship->get_target();
	if (shipTarget != nullptr)
	{
		XSetManeuver set;
		set.unknown00 = target.get()->get_id();
		set.unknown04 = shipTarget->get_id();
		set.unknown08 = maneuver;
		g_pServer->SetManeuver(clientID, set);
	}
	return result;
}

bool HUD_Maneuvers::response(unsigned int type, unsigned int response, unsigned int param)
{
	if (type == REQUEST_FORMATION)
	{
		if (response == 0)
		{
			requestState = 2;
			start_maneuver(BEHAVIOR_FORMATION, true);
		}
		else if (response == static_cast<unsigned int>(-1))
			requestState = 2;
		else
		{
			requestState = 3;
			start_maneuver(BEHAVIOR_NONE, false);
		}
	}
	return false;
}

void HUD_Maneuvers::choose_maneuver(const Maneuver& maneuver)
{
	GameObject* player = Space_GetPlayer();
	if (player == nullptr || NeuroNet_IsUnavailable())
		return;

	// The cancel button.
	if (maneuver.behavior == BEHAVIOR_NONE)
	{
		start_maneuver(BEHAVIOR_NONE, false);
		Messaging_Say(CreateID("cancelled"), false);
		return;
	}

	// The behaviour running already: started again (but free flight).
	IBehaviorManager* behavior = CShip::cast(player)->get_behavior_interface();
	int current = behavior->behaviorID;
	if (current == maneuver.behavior)
	{
		if (current != BEHAVIOR_NONE && current != BEHAVIOR_FREE_FLIGHT)
			start_maneuver(maneuver.behavior, false);
		return;
	}

	if (behavior->external_player_evaluate(maneuver.behavior) != MANEUVER_REFUSED)
	{
		Messaging_SayByName(maneuver.nickname);
		start_maneuver(maneuver.behavior, false);
		if (maneuver.behavior == BEHAVIOR_TRAIL)
		{
			trailDistance = TRAIL_DISTANCE_START;
			unknown3B0 = 0;
		}
	}
	else if (maneuver.behavior == BEHAVIOR_DOCK && is_lane_disrupted())
		Messaging_Say(CreateID("nnvoice_trade_lane_disrupted"), false);
}

void HUD_Maneuvers::set_frame_model(int count)
{
	if (count == -1)
	{
		count = 0;
		IBehaviorManager* behavior = ExistingPlayerBehavior();
		if (behavior == nullptr)
			return;
		for (const Maneuver& maneuver : maneuvers)
		{
			if (maneuver.behavior != BEHAVIOR_NONE &&
				behavior->external_player_evaluate(maneuver.behavior) != MANEUVER_REFUSED)
				count++;
		}
	}
	if (frameCount == count)
		return;
	frameCount = count;
	if (count > 9)
		frameCount = 9;

	// (As shipped: a count of 0 reads the model before the table.)
	frame->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(FRAME_MODELS[frameCount - 1]), 0);
	frameSize.set(&frame->object);
	frameSize.y *= 2.5f;
	size = WinSize(0.174f, 0.036f, 0.0f);
	frameSize.x *= 1.1f;
	mouseAreaOffset = Vector(0.002f, 0.351f, 0.0f);
}

bool HUD_Maneuvers::is_lane_disrupted()
{
	CShip* ship = CShip::cast(Space_GetPlayer());
	if (ship == nullptr)
		return false;
	IObjRW* target = ship->get_target();
	if (target == nullptr)
		return false;
	unsigned int type;
	if (target->get_type(type) != 0 || !(type & OBJ_TRADELANE_RING))
		return false;
	CEqObj* object = CEqObj::cast(const_cast<CObject*>(target->cobject()));
	if (object == nullptr)
		return false;
	float capacity;
	float strength;
	HUD_GetShieldPoints(object, &capacity, &strength, nullptr);
	return !(strength > 0.0f);
}

bool HUD_Maneuvers::hit_test(const Vector& mouse)
{
	if (WinControl::hit_test(mouse))
		return true;
	return tabSize.hit(AreaTransform(tab), mouse);
}

void HUD_Maneuvers::end_mouse_steering(unsigned int unknown)
{
}
