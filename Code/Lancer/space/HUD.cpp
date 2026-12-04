#include <Common/BehaviorTypes.h>
#include <Common/CEEngine.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/IBehaviorManager.h>
#include <Common/INI_Reader.h>
#include <DALib/DALib.h>
#include <RendComp/View2D.h>
#include <Server/IServer.h>
#include <Shading/IMaterialBatcher.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/ShapeDB.h"
#include "cmn/Timing.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/Object3D.h"
#include "Interface/Win3D.h"
#include "Interface/WinObject.h"
#include "network/ServerConnect.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/ToolTip.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/HUDItem.h"
#include "space/HUD_Comm.h"
#include "space/HUD_Maneuvers.h"
#include "space/HUD_Status.h"
#include "space/HUD_Waypoint.h"
#include "space/ShipKeyCommand.h"
#include "space/Space.h"
#include "space/SpaceMath.h"

/*
 * space/HUD.cpp
 *
 * The HUD: the factories of its items (space/HUDItem.h), the items made from
 * HUD.ini and what is passed on to them; whether it is shown; the mouse
 * steering; the interface state the server keeps; and the controls of the
 * player's ship's behaviour that the HUD's windows and cameras use. Two
 * items are this unit's own: the HUD's buttons ([Button]) and the steering
 * arrow ([Steer]).
 */

namespace
{
	// The factories the items' units register, and the items made from
	// HUD.ini, in order. Plain pointers: the factories add themselves while
	// the static objects are made, in any order of the units.
	HUDItem_Factory* firstFactory = nullptr;
	HUDItem_Factory* lastFactory = nullptr;
	HUDItem* firstItem = nullptr;
	HUDItem* lastItem = nullptr;

	// The file the items are read from (HUD_SetFile); HUD.ini's shapes.
	TString<260> file;
	ShapeMap shapes;

	// How long the left button has to be held before the mouse steers.
	const float STEER_DELAY = 0.25f;

	// How far the mouse has to move from where the button went down (in
	// pixels of an 800 wide screen) for the mouse to steer at once.
	const float STEER_DISTANCE = 50.0f;

	int interfaceState = INTERFACE_TARGET_OPEN | INTERFACE_STATUS_OPEN;
	bool hidden = false;				// the HUD switched off (HUD_ToggleHidden)
	float steerTime = 0.0f;				// how long the left button has been held (STEER_DELAY once it steers)
	bool steering = false;				// the mouse steers the ship
	bool clicked = false;				// a left button press seen (HUD_WindowMessage)
	float steerStartX = 0.0f;			// where the mouse was when the button went down
	float steerStartY = 0.0f;
	bool buttonsShown = false;			// the HUD's buttons shown (HUD_SetButtonsShown)
	float throttle = 0.0f;				// the player's throttle (-1 .. 1)
	unsigned int targetWindowSetting = 0;
	unsigned int statusWindowSetting = 0;

	// The player's ship's turn sensitivity (the option TurnSensitivity).
	void SetTurnSensitivity(float value)
	{
		CShip* ship = CShip::cast(Space_GetPlayer());
		if (ship)
		{
			IBehaviorManager* behavior = ship->get_behavior_interface();
			if (behavior)
				behavior->set_turn_sensitivity(value);
		}
	}

	PerfOptions::Registrar turnSensitivityOption(new PerfOptions::CallbackClass("TurnSensitivity", SetTurnSensitivity), 1556);

	// The player's ship's behaviour manager, made if it has none yet
	// (GetBehaviorManager; nullptr: no ship).
	IBehaviorManager* PlayerBehaviorManager()
	{
		return GetBehaviorManager(Space_GetPlayer());
	}

	// The mouse's height on the screen: upside down with the option
	// inverse_mouse, unless the HUD is shown and the mouse does not steer.
	float MouseY()
	{
		if ((!HUD_IsShown() || steerTime >= STEER_DELAY) && GetConfigOption(CONFIG_INVERSE_MOUSE))
			return static_cast<float>(screenHeight - MousePosition.y);
		return static_cast<float>(MousePosition.y);
	}

	// The player's engine (nullptr: none, or no ship).
	CEEngine* PlayerEngine()
	{
		CShip* ship = CShip::cast(Space_GetPlayer());
		if (ship)
			return CEEngine::cast(ship->equipManager.FindFirst(CEquip::ENGINE_TYPE));
		return nullptr;
	}
}

// ---- The HUD's buttons --------------------------------------------------------

// A button of the HUD (HUD.ini's [Button]: action, object, object_pos,
// tool_tip_id): a model that sends the key event of its action as a command
// to the player's ship when it is clicked. Shown with the HUD's buttons and
// the options interface and hud; its tool tip while the mouse is over it.
struct HUD_Button : public WinButton, public HUDItem
{
	HUD_Button(INI_Reader& ini) : event(0)
	{
		HUDItem::name = "Button";
		transform.translation = Vector(0.0f, 0.0f, -5.0f);
		while (ini.read_value())
		{
			if (ini.is_value("action"))
				set_action(ini.get_value_string());
			else if (ini.is_value("object"))
				create(nullptr, ini.get_value_string(), nullptr);
			else if (ini.is_value("object_pos"))
			{
				Vector position = ini.get_vector();
				transform.translation = position;
				base.translation = position;
				set_transform(base);
			}
			else if (ini.is_value("tool_tip_id"))
				toolTipIds = static_cast<int>(ini.get_value_float(0));
		}
	}

	~HUD_Button() override
	{
		WinButton::on_close();
	}

	// The action and its key event (0, with a message: an unknown action).
	void set_action(const char* value)
	{
		action = value;
		event = 0;
		if (action == "radio")
			event = USER_RADIO;
		else if (action == "status")
			event = USER_STATUS;
		else if (action == "zoom")
			event = USER_RADAR_ZOOM;
		else if (action == "navmap")
			event = USER_NAV_MAP;
		else if (action == "toggle_manuevers")
			event = USER_MANEUVER_WINDOW;
		else
			DebugPrint("Warning: unknown HUD_Button action %s\n", value);
	}

	// Drawn without the depth test.
	void draw() override
	{
		glDisable(GL_DEPTH_TEST);
		WinButton::draw();
	}

	void update() override
	{
		visible = buttonsShown && GetConfigOption(CONFIG_INTERFACE) && GetConfigOption(CONFIG_HUD);
		if (mouseOver)
			request_tool_tip();
		WinButton::update();
	}

	// A press of the left button sends the event.
	bool on_mouse_button(const WinEvent* e) override
	{
		if (e->key == KEY_BUTTON0 && e->type == WINEVENT_PRESSED)
		{
			ShipKeyCommand command;
			command.event = event;
			if (command.event)
				return Space_KeyCommand(&command);
		}
		return false;
	}

	TString<32> action;
	int event;					// the action's key event (0: none)
};

// ---- The steering arrow -------------------------------------------------------

// The arrow from the screen's centre towards the mouse while the mouse
// steers (HUD.ini's [Steer]: radius, range): arrows of
// interface\hud\HUD_steeringarrow.3db every 0.15 of its length, each larger
// than the last, in light blue. Its length is the mouse's distance from the
// centre over the range (in pixels of an 800 wide screen; at most 1, none
// within the radius).
struct HUD_Steer : public HUDItem
{
	HUD_Steer(INI_Reader& ini) : radius(40.0f), range(200.0f)
	{
		HUDItem::name = "Steer";
		arrow.load("interface\\hud\\HUD_steeringarrow.3db", nullptr, true);
		while (ini.read_value())
		{
			if (ini.is_value("radius"))
				radius = ini.get_value_float(0);
			else if (ini.is_value("range"))
				range = ini.get_value_float(0);
		}
	}

	float get_length()
	{
		float y = MouseY();
		int x = MousePosition.x;
		Vector center(static_cast<float>(screenWidth / 2), static_cast<float>(screenHeight / 2), 0.0f);
		float size = range * screenWidth / 800.0f;
		Vector direction = (Vector(static_cast<float>(x), static_cast<float>(static_cast<int>(y)), 0.0f) - center) / -size;
		float inner = radius / range;
		float length = direction.magnitude();
		if (length > 1.0f)
			length = 1.0f;
		if (length <= inner)
			length = 0.0f;
		return length;
	}

	// Not while the HUD is shown and the mouse does not steer, the turret's
	// or the rear view is on, the game is suspended, or the ship is held (its
	// behaviour's docking port, a trade lane, the letterbox).
	void render(ICamera* camera, float dt) override
	{
		bool show = true;
		CShip* ship = CShip::cast(Space_GetPlayer());
		if (ship)
		{
			IBehaviorManager* behavior = ship->get_behavior_interface();
			if (behavior)
				show = behavior->port.steerable;
			if (ship->is_using_tradelane() || Letterbox_IsOn())
				show = false;
		}
		if (!HUD_IsMouseSteering() && HUD_IsShown())
			return;
		if (hudStatus && (hudStatus->turretView || hudStatus->rearView))
			return;
		if (Timing_IsGameSuspended())
			return;
		if (!show)
			return;

		float length = get_length();
		int x = MousePosition.x;
		float angle = -HeadingAngle(static_cast<float>(x - screenWidth / 2),
			static_cast<float>(screenHeight / 2 - static_cast<int>(MouseY())));

		Win3D_BeginDraw();
		arrow.set_color(colorLightBlueAlpha);
		Matrix rotation;
		rotation.set_orientation(0.0f, -angle * (180.0f / PI), 0.0f);
		for (float t = 0.15f; t < length; t += 0.15f)
		{
			Vector position = rotation * Vector(0.0f, t * 0.265f, 0.0f);
			position.z = -1.0f;
			Transform transform(rotation, position);
			transform.scale(t * 0.5f + 0.1f);
			arrow.set_transform(transform);
			arrow.update();
			arrow.ObjectHandle::draw(&interfaceCamera, 0);
		}
		Win3D_EndDraw();
	}

	float radius;
	float range;
	Object3D arrow;
};

namespace
{
	HUDFACTORY<HUD_Steer> steerFactory("Steer");
	HUDFACTORY<HUD_Button> buttonFactory("Button");
}

// ---- HUDItem's and the factories' defaults ------------------------------------

bool HUDItem::unknown04()
{
	return false;
}

void HUDItem::set_pane(const ViewRect* pane)
{
}

bool HUDItem::keep()
{
	return true;
}

void HUDItem::unload()
{
}

void HUDItem::set_target(IObjRW* object)
{
	target = object;
}

void HUDItem::render(ICamera* camera, float dt)
{
}

bool HUDItem::key_command(ShipKeyCommand* command)
{
	return false;
}

bool HUDItem::key_event(const int* event)
{
	return false;
}

bool HUDItem::unknown24(unsigned int unknown)
{
	return false;
}

void HUDItem::unknown28()
{
}

// The tip's id is the item's address plus the string's (32-bit, as
// shipped).
void HUDItem::request_tool_tip()
{
	if (toolTipIds)
	{
		ToolTipInfo tip;
		tip.ids = toolTipIds;
		tip.id = static_cast<int>(reinterpret_cast<intptr_t>(this)) + toolTipIds;
		ToolTip_Request(tip);
	}
}

HUDItem* HUDItem_Factory::create(INI_Reader& ini)
{
	return nullptr;
}

int HUDItem_Factory::unknown04(unsigned int unknown)
{
	return 0;
}

void HUD_AddFactory(HUDItem_Factory* factory)
{
	if (lastFactory)
		lastFactory->next = factory;
	else
		firstFactory = factory;
	lastFactory = factory;
}

void HUD_RemoveFactory(HUDItem_Factory* factory)
{
	HUDItem_Factory* previous = nullptr;
	for (HUDItem_Factory* f = firstFactory; f; f = f->next)
	{
		if (f == factory)
		{
			if (previous)
				previous->next = f->next;
			else
				firstFactory = f->next;
			if (f == lastFactory)
				lastFactory = previous;
			factory->next = nullptr;
			return;
		}
		previous = f;
	}
}

// ---- The items ----------------------------------------------------------------

void HUD_SetFile(const char* name)
{
	file = name;
}

void HUD_Load()
{
	INI_Reader ini;
	if (ini.open(file, false))
	{
		while (ini.read_header())
		{
			if (ini.is_header("HUD"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("shapes"))
						shapes.load(ini.get_value_string(), DALib::Data);
					else if (ini.is_value("static_txm"))
						staticTexture.load(ini.get_value_string());
					else if (ini.is_value("static_blend"))
						staticBlend = static_cast<int>(ini.get_value_float(0));
				}
				continue;
			}

			HUDItem* item = nullptr;
			for (HUDItem_Factory* factory = firstFactory; factory; factory = factory->next)
			{
				if (ini.is_header(factory->name))
				{
					item = factory->create(ini);
					if (item)
						break;
				}
			}

			if (item == nullptr)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: HUD - unknown INI entry '%s'\n",
					__FILE__, __LINE__, ini.get_header_ptr());
			}
			else if (item->keep())
			{
				if (lastItem)
					lastItem->next = item;
				else
					firstItem = item;
				lastItem = item;
			}
			else
				delete item;
		}
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: hud file not found '%s'\n", __FILE__,
			__LINE__, file.data);
	}

	hidden = false;
	steerTime = 0.0f;
	steering = false;
	clicked = false;
	steerStartX = 0.0f;
	steerStartY = 0.0f;
}

void HUD_Unload()
{
	staticTexture.release();
	for (HUDItem* item = firstItem; item; item = item->next)
		item->unload();

	HUDItem* item = firstItem;
	while (item)
	{
		HUDItem* next = item->next;
		delete item;
		item = next;
	}
	firstItem = nullptr;
	lastItem = nullptr;
	shapes.unload();
}

void HUD_SetTarget(IObjRW* object)
{
	for (HUDItem* item = firstItem; item; item = item->next)
		item->set_target(object);
}

void HUD_SetPane(const ViewRect* pane)
{
	for (HUDItem* item = firstItem; item; item = item->next)
		item->set_pane(pane);
}

void HUD_Render(ICamera* camera, float dt)
{
	DALib::MaterialBatcher->set_bin_priority(1, -1);
	for (HUDItem* item = firstItem; item; item = item->next)
		item->render(camera, dt);
	DALib::MaterialBatcher->set_bin_priority(1, 1);
}

bool HUD_KeyCommand(ShipKeyCommand* command)
{
	for (HUDItem* item = firstItem; item; item = item->next)
	{
		if (item->key_command(command))
			return true;
	}
	return false;
}

void HUD_TargetObject(unsigned int id, unsigned short subObj)
{
	ShipKeyCommand command;
	command.event = USER_SET_TARGET;
	command.target = id;
	command.subTarget = subObj;
	Space_KeyCommand(&command);
}

bool HUD_KeyEvent(const int* event)
{
	for (HUDItem* item = firstItem; item; item = item->next)
	{
		if (item->key_event(event))
			return true;
	}
	return false;
}

int HUD_GetObjectCount()
{
	return hudWaypoint && hudWaypoint->get_object() != nullptr;
}

GameObject* HUD_GetObject(int index)
{
	if (index == 0 && hudWaypoint)
		return hudWaypoint->get_object();
	return nullptr;
}

ViewRect HUD_GetScreenRect(const Vector& from, const Vector& to)
{
	// A corner whose point does not project is left at 0.
	ViewRect rect = {};
	Vector screen;
	if (interfaceCamera.point_to_screen(screen.x, screen.y, screen.z, from))
	{
		rect.x0 = static_cast<int>(screen.x);
		rect.y0 = static_cast<int>(screen.y);
	}
	if (interfaceCamera.point_to_screen(screen.x, screen.y, screen.z, to))
	{
		rect.x1 = static_cast<int>(screen.x);
		rect.y1 = static_cast<int>(screen.y);
	}
	return rect;
}

// ---- Shown / hidden -----------------------------------------------------------

bool HUD_IsShown()
{
	if (NeuroNet_IsWindowOpen())
		return true;
	return !hidden;
}

bool HUD_IsHidden()
{
	return !HUD_IsShown();
}

void HUD_ToggleHidden()
{
	hidden = !hidden;
	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_TOGGLE_MOUSE_FLIGHT);
}

void HUD_SetButtonsShown(bool shown)
{
	buttonsShown = shown;
}

// ---- The mouse steering -------------------------------------------------------

bool HUD_IsMouseSteering()
{
	return steerTime >= STEER_DELAY;
}

// The ship is held while its behaviour has no docking port free (docking),
// it is in a trade lane or the letterbox is on. The steering starts with a
// left button press (HUD_WindowMessage) that is not over a window, or at once
// while the HUD is switched off; the direction is the mouse's from the
// screen's centre, -1 .. 1.
void HUD_UpdateMouseSteering()
{
	CShip* ship = CShip::cast(Space_GetPlayer());
	IBehaviorManager* behavior = ship ? ship->get_behavior_interface() : nullptr;
	bool held = false;
	if (behavior)
		held = !behavior->port.steerable;
	if (Letterbox_IsOn() || (ship && ship->is_using_tradelane()))
		held = true;

	if (((mouseButtons & 1) == 1 || hidden) && !held)
	{
		if (!clicked && !hidden)
			return;
		if (!steering && Win3D_GetMouseOver())
		{
			steerTime = 0.0f;
			return;
		}
		if (steerTime == 0.0f)
		{
			steerStartX = static_cast<float>(MousePosition.x);
			steerStartY = MouseY();
		}
		steerTime += static_cast<float>(Timing_GetDelta());
		if (steerTime >= STEER_DELAY)
		{
			float halfWidth = screenWidth * 0.5f;
			float x = (MousePosition.x - halfWidth) / halfWidth;
			float halfHeight = screenHeight * 0.5f;
			float y = (MouseY() - halfHeight) / halfHeight;
			HUD_SetDirection(x, y, 0.0f);
			steering = true;
		}
		else
		{
			float dx = MousePosition.x - steerStartX;
			float dy = MouseY() - steerStartY;
			float distance = 800.0f / screenWidth * STEER_DISTANCE;
			if (dx * dx + dy * dy > distance * distance)
				steerTime = STEER_DELAY;
		}
		return;
	}

	steerTime = 0.0f;
	if (steering)
	{
		steering = false;
		clicked = false;
		HUD_SetDirection(0.0f, 0.0f, 0.0f);
		CShip* player = CShip::cast(Space_GetPlayer());
		if (player)
		{
			IBehaviorManager* manager = player->get_behavior_interface();
			if (manager && manager->behaviorID == BEHAVIOR_DRASTIC_EVADE && hudManeuvers)
				hudManeuvers->end_mouse_steering(0);
		}
	}
}

void HUD_WindowMessage(unsigned int message, unsigned int wParam, unsigned int lParam)
{
	if (message == WM_LBUTTONDOWN)
		clicked = true;
}

// ---- The interface state ------------------------------------------------------

void HUD_SetInterfaceState(int state)
{
	interfaceState = state;
}

bool HUD_HasInterfaceState(int bits)
{
	return (interfaceState & bits) != 0;
}

void HUD_SetInterfaceStateBits(int bits, bool on)
{
	if (on)
		interfaceState |= bits;
	else
		interfaceState &= ~bits;
	if (g_pServer)
		g_pServer->SetInterfaceState(clientID, interfaceState);
}

void HUD_SetTargetWindowSetting(unsigned int value)
{
	targetWindowSetting = value;
}

void HUD_SetStatusWindowSetting(unsigned int value)
{
	statusWindowSetting = value;
}

// ---- The player's ship's behaviour --------------------------------------------

void HUD_SetDirection(float x, float y, float z)
{
	if ((x != 0.0f || y != 0.0f) && hudStatus && (hudStatus->turretView || hudStatus->rearView))
		return;
	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->update_current_behavior_direction(Vector(x, y, z));
}

void HUD_ResetDirection()
{
	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->reset_current_behavior_direction();
}

void HUD_SetAfterburner(bool on)
{
	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->update_current_behavior_afterburner(on);
}

void HUD_SetAutoLevel(bool on)
{
	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->update_current_behavior_auto_level(on);
}

void HUD_SetAutoAvoidance(bool on)
{
	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->update_current_behavior_auto_avoidance(on);
}

void HUD_SetBrakeReverse(bool on)
{
	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->update_current_behavior_brake_reverse(on);
}

void HUD_SetCruise(bool on)
{
	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->update_current_behavior_cruise(on);
}

void HUD_SetEngineEngaged(bool on)
{
	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->update_current_behavior_engage_engine(on);
}

void HUD_StrafeBurst(int direction)
{
	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->update_current_behavior_slide_strafe_burst(static_cast<StrafeDir>(direction));
}

float HUD_GetThrottle()
{
	if (!Space_GetPlayer())
		return 0.0f;
	Space_GetPlayer()->get_throttle(throttle);
	return throttle;
}

void HUD_SetThrottle(float value)
{
	throttle = value;
	if (value < -1.0f)
		throttle = -1.0f;
	else if (value > 1.0f)
		throttle = 1.0f;

	IBehaviorManager* manager = PlayerBehaviorManager();
	if (manager)
		manager->update_current_behavior_throttle(throttle);
	if (throttle == 0.0f)
		HUD_SetCruise(false);
}

bool HUD_IsCruiseEngaged()
{
	CEEngine* engine = PlayerEngine();
	return engine ? engine->IsCruiseEngaged() : false;
}

bool HUD_IsEngineActive()
{
	CEEngine* engine = PlayerEngine();
	return engine ? engine->IsActive() : false;
}
