#include <Core/Immortal.h>
#include <string.h>
#include <wchar.h>

#include <Common/AnimDB.h>
#include <Common/Archetype.h>
#include <Common/BaseWatcher.h>
#include <Common/CEqObj.h>
#include <Common/CObject.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/EquipDescVector.h>
#include <Common/IBehaviorManager.h>
#include <Common/INI_Reader.h>
#include <Common/IObjDB.h>
#include <Common/ISpatialPartition.h>
#include <Common/ObjectType.h>
#include <Common/PhySys.h>
#include <Common/Reputation.h>
#include <Common/TString.h>
#include <RendComp/View2D.h>
#include <Server/IServer.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "LoginMgr.h"
#include "Main.h"
#include "Interface/ButtonControl.h"
#include "Interface/KeyMap.h"
#include "Interface/LoadingScreen.h"
#include "Interface/Win3D.h"
#include "Interface/WireControls.h"
#include "cmn/ArchetypeCache.h"
#include "cmn/CliArch.h"
#include "cmn/EngineCamera.h"
#include "cmn/FadeToBlack.h"
#include "cmn/Font.h"
#include "cmn/Letterbox.h"
#include "cmn/MaterialLib.h"
#include "cmn/Mouse.h"
#include "cmn/RenderMgr.h"
#include "cmn/ShapeDB.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Timing.h"
#include "gf/CharacterInfo.h"
#include "gf/Environment.h"
#include "network/ServerConnect.h"
#include "nn/NN_ArrivalText.h"
#include "nn/NN_Chat.h"
#include "nn/NN_Exit.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/CliFuse.h"
#include "space/Cockpit.h"
#include "space/Collide.h"
#include "space/Effect.h"
#include "space/GameCamera.h"
#include "space/GameLit.h"
#include "space/GameObject.h"
#include "space/GateTunnel.h"
#include "space/HUD.h"
#include "space/HUDCamera.h"
#include "space/HUD_Status.h"
#include "space/HUD_Targetable_Objects.h"
#include "space/JumpEffect.h"
#include "space/ObjDB.h"
#include "space/ShipKeyCommand.h"
#include "space/SpaceMath.h"
#include "space/Space.h"
#include "space/StarEffects.h"
#include "space/StarSys.h"
#include "space/StaticCamera.h"
#include "space/StaticDockingCamera.h"
#include "space/TradeLane.h"
#include "space/ZItem.h"
#include "space/scriptcam.h"

/*
 * space/space.cpp
 *
 * The game in space: the game flow's environment the player flies in
 * (SpaceApp). Entering it loads the system and makes the player's ship from
 * the player's data (the server is asked for the ship first and told of the
 * launch), sets up the cockpit, the HUD and the cameras of cameras.ini;
 * leaving it unloads everything again. Each frame it runs the objects, their
 * physics and collisions, the trade lanes, the lights and the current view,
 * draws the frame and carries out a system switch or a docking the server
 * asked for.
 *
 * The views are cameras by name: the inside views (the cockpit's, the third
 * person's - "player" is the one chosen last -, the turret's and the rear
 * view), the death view, the script's, the static and the docking camera. The
 * window's keys and mouse go to the view first as ShipKeyCommands, then to
 * the ship it looks at.
 */

namespace
{
	// The inside view chosen last ("player").
	enum InsideView
	{
		INSIDE_FIRST_PERSON = 0,
		INSIDE_THIRD_PERSON = 1,
	};

	// The controls of the player's ship the death view takes.
	const unsigned int EXCLUDE_DEATH = CEqObj::EXCLUDE_BEHAVIOR | CEqObj::EXCLUDE_UNKNOWN2;

	// The HUD's interface state bit of the cockpit view.
	const int HUD_STATE_COCKPIT = 8;

	// A new view whose direction is further from the last one's than this
	// (the cosine of the angle) is a cut.
	const float CUT_COSINE = 0.95f;

	// The death view drifts slower when an object is this near.
	const float DEATH_NEAR_RANGE = 50.0f;

	// How long the death view shakes.
	const float DEATH_SHAKE_TIME = 2.0f;

	// A flag set while the scope runs.
	struct ScopedFlag
	{
		ScopedFlag(bool& value) : flag(value)
		{
			flag = true;
		}

		~ScopedFlag()
		{
			flag = false;
		}

		bool& flag;
	};

	// The view of the player's ship when it is destroyed: it drifts away from
	// the ship along the ship's velocity, slower and slower, shaking less and
	// less for the first two seconds.
	class DeathCam : public GameCamera
	{
	public:
		DeathCam() : speed(1.0f), time(0.0f), duration(1.5f), slowdown(0.85f), maxSpeed(100.0f)
		{
		}

		// The object's place and velocity (no faster than maxSpeed; a ship
		// in an atmosphere: 50); without one the origin, going along -x.
		void set_target(IObjRW* object) override
		{
			target = object;
			if (target.get() != nullptr)
			{
				CShip* ship = CShip::cast(static_cast<GameObject*>(target.get()));
				if (ship != nullptr && ship->atmosphereSolar != nullptr)
				{
					maxSpeed = 50.0f;
					slowdown = 0.85f;
				}
				position = target.get()->get_position();
				velocity = target.get()->get_velocity();
				float magnitude = velocity.magnitude();
				if (magnitude > maxSpeed)
				{
					velocity = velocity * (1.0f / magnitude) * maxSpeed;
				}
			}
			else
			{
				position.set(0.0f, 0.0f, 0.0f);
				velocity.set(-1.0f, 0.0f, 0.0f);
			}
		}

		bool is_finished() override
		{
			return time == 0.0f;
		}

		void update(float dt) override
		{
			if (is_finished())
			{
				return;
			}
			if (time > 0.0f)
			{
				time -= dt;
				if (time < 0.0f)
				{
					time = 0.0f;
				}
			}

			// The shake: a random yaw and roll within (2 - t)^2 / 4 * 0.03.
			float elapsed = duration - time;
			if (elapsed < DEATH_SHAKE_TIME)
			{
				float fade = (DEATH_SHAKE_TIME - elapsed) * 0.5f;
				float angle = fade * fade * 0.03f;
				rotation.y_rotate_left(RandRange(-angle, angle));
				rotation.z_rotate_left(RandRange(-angle, angle));
			}
			dirty = true;
			transform.set_orientation(rotation);

			speed -= dt * slowdown;
			if (speed < 0.0f)
			{
				speed = 0.0f;
			}
			place += velocity * (dt * speed);
			dirty = true;
			transform.set_position(place);
		}

		Vector position;				// the object's place (set_target)
		Vector velocity;				// its velocity, at most maxSpeed
		Matrix rotation;				// the view's orientation, shaken
		Vector place;					// the view's place, drifting with the velocity
		float speed;					// the drift's share of the velocity, slowing
		float time;						// the time left (0: done)
		float duration;
		float slowdown;					// how fast the drift slows, a second
		float maxSpeed;					// the velocity's most
	};

	// Space's game flow state: its cameras and the player's input.
	class SpaceApp : public IEnvironment, private Event::Handler
	{
	public:
		SpaceApp();

		// IInputEvent
		bool key_message(U32 window, U32 message, U32 wParam, U32 lParam) override;
		bool unknown04(U32 window, U32 message, U32 wParam) override
		{
			return false;
		}
		bool mouse_move(U32 window, U32 wParam, U32 lParam) override;
		bool mouse_button(U32 window, U32 message, U32 wParam, U32 lParam) override;
		bool mouse_wheel(U32 window, U32 wParam, U32 lParam) override;
		void mouse_leave() override
		{
		}
		void unknown18(U32 unknown) override
		{
		}
		int get_type() override
		{
			return 0;
		}

		// IEnvironment
		void init() override
		{
		}
		void shutdown() override;
		void unknown28() override
		{
		}
		void refresh_view(U32 width, U32 height) override;
		bool enter(bool skip_arrival) override;
		void leave() override;
		int update(float dt) override;

		// Event::Handler
		bool handle(int event) override;

		// The view by its camera's name, given the object to look at (null:
		// no camera of that name).
		GameCamera* set_camera(const char* name, IObjRW* object);

		// cameras.ini: each camera's section's values to the camera.
		void load_cameras();

		// The view switched to the camera (unless it is already, and not
		// forced).
		void switch_camera(GameCamera* next, bool force);

		// (update) a system switch or a base waiting.
		void carry_out_pending();

		// (update) the hold after the launch, the docking.
		void update_docking();

		// The player's ship made from the player's data.
		Ship* create_player_ship();

		// A command of the keys: the view's first, then - from USER_CANCEL on
		// - the ship it looks at carries it out (true: taken).
		bool key_command(ShipKeyCommand* command);

		bool active;					// space is up (entered, not left)
		bool exitShown;					// (no ship) the message that it is lost was shown
		bool loading;					// enter runs
		FirstPersonCamera firstPerson;
		ThirdPersonCamera thirdPerson;
		TurretCamera turret;
		RearViewCamera rearView;
		DeathCam death;
		ScriptCamera script;
		StaticCamera staticCamera;
		StaticDockingCamera docking;
		GameCamera* camera;				// the view
		int insideView;					// InsideView
		bool scriptCameraSet;			// a script camera was set (Space_SetScriptCamera)
		bool launchHold;				// waiting for the launched ship's controls to be free
		bool shipDocking;				// the player's ship is docking (its behaviour has a docking port)
		bool shipDockingStarted;		// its jump state went up while docking

		Watcher<IObjRW> player;			// the player's ship
		unsigned int playerShipID;		// its id, as it was made
		int state;						// update's (GameState)
		unsigned int pendingSystem;		// the system to switch to at the next frame (0: none)
		unsigned int pendingBase;		// the base docked with (0: none)
	};

	// Made on first use: its cameras are other units' classes.
	SpaceApp& App()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<SpaceApp> appStorage;
		static SpaceApp& app = appStorage;
		return app;
	}
}

bool createShipResponse;
bool createShipAnswered;
bool shipLaunched;

SpaceApp::SpaceApp() : active(false), exitShown(false), loading(false), camera(nullptr),
	insideView(INSIDE_THIRD_PERSON), scriptCameraSet(false), launchHold(false), shipDocking(false),
	shipDockingStarted(false), playerShipID(0), state(STATE_NONE), pendingSystem(0), pendingBase(0)
{
}

void SpaceApp::load_cameras()
{
	const char* file = GetFullFilename("cameras.ini");
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return;
	}

	while (ini.read_header())
	{
		EngineCamera* view;
		if (ini.is_header("WinCamera"))
		{
			view = &interfaceCamera;
		}
		else if (ini.is_header("CockpitCamera"))
		{
			view = &firstPerson;
		}
		else if (ini.is_header("ThirdPersonCamera"))
		{
			view = &thirdPerson;
		}
		else if (ini.is_header("TurretCamera"))
		{
			view = &turret;
		}
		else if (ini.is_header("RearViewCamera"))
		{
			view = &rearView;
		}
		else if (ini.is_header("DeathCamera"))
		{
			view = &death;
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Unknown camera type? (%s)", __FILE__,
				__LINE__, ini.get_header_ptr());
			continue;
		}

		while (ini.read_value())
		{
			const char* name = ini.get_name_ptr();
			const char* value = ini.get_value_string();
			if (!view->set_parameter(name, value))
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: [%s] unknown property '%s = %s'",
					__FILE__, __LINE__, ini.get_header_ptr(), name, value);
			}
		}
	}
}

void SpaceApp::switch_camera(GameCamera* next, bool force)
{
	if (camera == next && !force)
	{
		return;
	}

	// The last view's direction (the identity's without one).
	Vector last = camera != nullptr ? camera->get_orientation().get_k() : Transform().get_k();
	const bool none = camera == nullptr;
	if (camera != nullptr)
	{
		camera->deactivate();
		camera = nullptr;
		SetCurrentCamera(nullptr);
	}

	if (next != nullptr)
	{
		// The window's pane (the screen's when the window has none).
		RECT client;
		GetClientRect(mainWindow, &client);
		ViewRect pane;
		pane.x0 = 0;
		pane.y0 = 0;
		pane.x1 = client.right - 1;
		pane.y1 = client.bottom - 1;
		next->set_target(player.get());
		if (pane.x1 <= 0 || pane.y1 <= 0)
		{
			pane.x1 = screenWidth - 1;
			pane.y1 = screenHeight - 1;
		}
		next->activate(&pane);

		unsigned char color[3];
		StarSys_GetClearColor(next->get_position(), color);
		next->set_clear_color(color[0], color[1], color[2]);
		next->clearDepth = true;
		next->clear();
	}
	camera = next;
	SetCurrentCamera(next);

	// A view that looks away from the last one (or the first) is a cut.
	Vector current = next != nullptr ? next->get_orientation().get_k() : Transform().get_k();
	if ((dot_product(last, current) < CUT_COSINE || none) && camera != nullptr)
	{
		camera->cut = true;
	}
}

GameCamera* SpaceApp::set_camera(const char* name, IObjRW* object)
{
	bool scripted = false;
	TString<32> view(name);
	GameCamera* next = nullptr;
	if (strcmp(view, "player") == 0)
	{
		Space_ReleaseStatusKeys();
		switch (insideView)
		{
		case INSIDE_THIRD_PERSON:
			next = &thirdPerson;
			break;
		case INSIDE_FIRST_PERSON:
			next = &firstPerson;
			break;
		}
		Mouse_SetCursor("Cross", true);
		Mouse_SetEnabled(true);
	}
	else if (strcmp(view, "first_person") == 0)
	{
		Space_ReleaseStatusKeys();
		next = &firstPerson;
		insideView = INSIDE_FIRST_PERSON;
		Mouse_SetCursor("Cross", true);
		Mouse_SetEnabled(true);
	}
	else if (strcmp(view, "third_person") == 0)
	{
		Space_ReleaseStatusKeys();
		next = &thirdPerson;
		insideView = INSIDE_THIRD_PERSON;
		Mouse_SetCursor("Cross", true);
		Mouse_SetEnabled(true);
	}
	else if (strcmp(view, "turret") == 0)
	{
		next = &turret;
		Mouse_SetCursor("Cross", true);
		Mouse_SetEnabled(true);
	}
	else if (strcmp(view, "rearview") == 0)
	{
		next = &rearView;
		Mouse_SetCursor("Cross", true);
		Mouse_SetEnabled(true);
	}
	else if (strcmp(view, "death") == 0)
	{
		next = &death;
		Mouse_SetEnabled(false);
	}
	else if (strcmp(view, "script") == 0)
	{
		scripted = true;
		next = &script;
		Mouse_SetEnabled(false);
	}
	else if (strcmp(view, "static") == 0)
	{
		next = &staticCamera;
		Mouse_SetEnabled(false);
	}
	else if (strcmp(view, "docking") == 0)
	{
		next = &docking;
		Mouse_SetEnabled(false);
	}

	if (next != nullptr)
	{
		switch_camera(next, scripted);
		if (object != nullptr)
		{
			next->set_target(object);
		}
	}
	return next;
}

bool SpaceApp::key_command(ShipKeyCommand* command)
{
	if (camera != nullptr)
	{
		camera->filter_key_command(command);
		if (command->event == USER_NONE)
		{
			return true;
		}
		if (camera->handle_key_event(&command->event))
		{
			return true;
		}
	}
	if (command->event < USER_CANCEL)
	{
		return false;
	}

	if (camera != nullptr)
	{
		GameObject* object = static_cast<GameObject*>(camera->target.get());
		if (object != nullptr && object->kind == OBJDB_SHIP)
		{
			static_cast<EquippedObj*>(object)->key_command(*command);
		}
	}
	return true;
}

// The modifier bits of a command (shift 1, control 2).
static unsigned char Modifiers(bool shift, bool control)
{
	return static_cast<unsigned char>((shift ? 1 : 0) | (control ? 2 : 0));
}

bool SpaceApp::key_message(U32 window, U32 message, U32 wParam, U32 lParam)
{
	ShipKeyCommand command;
	command.event = USER_KEY;
	command.message = message;
	command.wParam = wParam;
	command.lParam = lParam;
	command.modifiers = Modifiers((GetKeyState(VK_SHIFT) & 0x8000) != 0, (GetKeyState(VK_CONTROL) & 0x8000) != 0);

	// The key going up 0x100 / down 0x200. As shipped: the command keeps a
	// byte of it, which is always 0.
	int keyState = 0;
	switch (message)
	{
	case WM_KEYUP:
	case WM_SYSKEYUP:
		keyState = 0x100;
		break;
	case WM_KEYDOWN:
	case WM_SYSKEYDOWN:
		keyState = 0x200;
		break;
	}
	command.inputState = static_cast<unsigned char>(keyState);

	if (!Chat_IsInputOpen())
	{
		key_command(&command);
	}
	return true;
}

bool SpaceApp::mouse_move(U32 window, U32 wParam, U32 lParam)
{
	ShipKeyCommand command;
	command.event = USER_MOVE;
	command.message = WM_MOUSEMOVE;
	command.wParam = wParam;
	command.lParam = lParam;
	command.position.x = static_cast<short>(LOWORD(lParam));
	command.position.y = static_cast<short>(HIWORD(lParam));
	key_command(&command);
	return true;
}

bool SpaceApp::mouse_button(U32 window, U32 message, U32 wParam, U32 lParam)
{
	ShipKeyCommand command;
	command.position.x = static_cast<short>(LOWORD(lParam));
	command.position.y = static_cast<short>(HIWORD(lParam));
	command.event = USER_BUTTON;
	command.message = message;
	command.wParam = wParam;
	command.lParam = lParam;
	command.modifiers = Modifiers((wParam & MK_SHIFT) != 0, (wParam & MK_CONTROL) != 0);

	// The button (left 1, right 2, middle 4) going down 0x200 / up 0x100 /
	// double clicked 0x400. As shipped: the command keeps a byte of it (the
	// button only).
	int buttonState = 0;
	switch (message)
	{
	case WM_LBUTTONDOWN:
		buttonState = 0x201;
		break;
	case WM_LBUTTONUP:
		buttonState = 0x101;
		break;
	case WM_RBUTTONDOWN:
		buttonState = 0x202;
		break;
	case WM_RBUTTONUP:
		buttonState = 0x102;
		break;
	case WM_MBUTTONDOWN:
		buttonState = 0x204;
		break;
	case WM_MBUTTONUP:
		buttonState = 0x104;
		break;
	case WM_LBUTTONDBLCLK:
		buttonState = 0x401;
		break;
	case WM_RBUTTONDBLCLK:
		buttonState = 0x402;
		break;
	}
	command.inputState = static_cast<unsigned char>(buttonState);
	return key_command(&command);
}

bool SpaceApp::mouse_wheel(U32 window, U32 wParam, U32 lParam)
{
	ShipKeyCommand command;
	command.event = USER_WHEEL;
	command.message = 0;
	command.wParam = wParam;
	command.lParam = lParam;
	command.position.x = static_cast<short>(LOWORD(lParam));
	command.position.y = static_cast<short>(HIWORD(lParam));
	command.modifiers = Modifiers((wParam & MK_SHIFT) != 0, (wParam & MK_CONTROL) != 0);
	command.inputState = 0;
	key_command(&command);
	return true;
}

void SpaceApp::refresh_view(U32 width, U32 height)
{
	if (camera != nullptr)
	{
		ViewRect pane;
		pane.x0 = 0;
		pane.y0 = 0;
		pane.x1 = width - 1;
		pane.y1 = height - 1;
		camera->set_view_pane(&pane);
	}
}

bool SpaceApp::handle(int event)
{
	HUD_Status* status = hudStatus;
	switch (event)
	{
	case USER_COCKPIT_CAMERA_MODE:
		// The inside view switched between the cockpit's and the third
		// person's.
		if (NeuroNet_IsUnavailable())
		{
			break;
		}
		if (insideView == INSIDE_FIRST_PERSON)
		{
			insideView = INSIDE_THIRD_PERSON;
			Space_SetCamera("third_person");
			HUD_SetInterfaceStateBits(HUD_STATE_COCKPIT, false);
		}
		else if (insideView == INSIDE_THIRD_PERSON)
		{
			insideView = INSIDE_FIRST_PERSON;
			Space_SetCamera("first_person");
			HUD_SetInterfaceStateBits(HUD_STATE_COCKPIT, true);
		}
		return true;

	case USER_AUTO_TURRET:
		// The turret's view on (the ship's behaviour direction reset) / off.
		if (NeuroNet_IsUnavailable())
		{
			break;
		}
		status->turretView = !status->turretView;
		if (status->turretView)
		{
			IBehaviorManager* behavior = GetBehaviorManager(player.get());
			if (behavior != nullptr)
			{
				behavior->reset_current_behavior_direction();
			}
			Space_SetCamera("turret");
		}
		else
		{
			KeyMap_SendEvent(USER_LOOK_ROTATE_CAMERA_RESET, false);
			Space_SetCamera("player");
		}
		status->show_mode_texts();
		return true;

	case USER_REARVIEW_CAMERA_MODE:
		// The rear view while its key is down (also while the neural net
		// takes the keys, once it is on).
		if (NeuroNet_IsUnavailable() && !status->rearView)
		{
			break;
		}
		status->rearView = KeyMap_GetState()->down;
		if (status->rearView)
		{
			Space_SetCamera("rearview");
		}
		else if (camera == &rearView)
		{
			Space_SetCamera(status->turretView ? "turret" : "player");
		}
		status->show_mode_texts();
		return true;

	case USER_REARVIEW_CAMERA_MODE_OFF:
		status->rearView = false;
		if (camera == &rearView)
		{
			Space_SetCamera(status->turretView ? "turret" : "player");
		}
		status->show_mode_texts();
		return true;

	case USER_CANCEL:
		// (Single player, docking) docked at once: the dock target of the
		// ship's behaviour's docking port.
		if (SinglePlayer() && shipDocking)
		{
			CShip* ship = CShip::cast(static_cast<GameObject*>(player.get()));
			if (ship == nullptr)
			{
				break;
			}
			IBehaviorManager* behavior = ship->get_behavior_interface();
			if (behavior == nullptr)
			{
				break;
			}
			const IObjRW* port = nullptr;
			int index = -1;
			behavior->get_docking_port(port, index);
			if (port != nullptr)
			{
				unsigned int target = 0;
				port->get_dock_target(target);
				if (target)
				{
					g_pServer->Dock(target, clientID);
					return true;
				}
			}
		}
		break;
	}

	return false;
}

void SpaceApp::carry_out_pending()
{
	if (pendingSystem)
	{
		// The player's ship taken out of the old system and made physical in
		// the new one with the physical properties it had.
		CObject* ship = CObject::cast(static_cast<GameObject*>(player.get()));
		RefreshLoadingProgress();
		PhySys::CreateParms parms;
		parms.mass = ship->get_mass();
		parms.hasInertia = true;
		parms.momentOfInertia = ship->get_moment_of_inertia();
		parms.collisionState = PhySys::GetCollisionState(ship);
		PhySys::GetDamping(ship, parms.linearDamping, parms.angularDamping);
		strcpy(parms.collisionGroup, PhySys::GetCollisionGroup(ship));
		ship->unmake_physical();
		StarSys_Unload(static_cast<GameObject*>(player.get()));
		Player_SetSystem(pendingSystem);
		StarSys_Load(pendingSystem);
		parms.system = pendingSystem;
		ship->remake_physical(parms, 0.0f);
		g_pServer->SystemSwitchOutComplete(playerShipID, clientID);
		pendingSystem = 0;
	}
	else if (pendingBase)
	{
		Player_SetBase(pendingBase);
		Player_SetLocation(0);
		state = STATE_BASE;
		pendingBase = 0;
	}
}

void SpaceApp::shutdown()
{
	StarSys_Shutdown();
	leave();
	CObject::ReleaseAll();
	ZItem::Shutdown();
}

bool SpaceApp::enter(bool skip_arrival)
{
	ScopedFlag flag(loading);
	LoadingScreen_Show();
	NeuroNet_Create(true);
	RefreshLoadingProgress();
	active = true;
	KeyMap_ActivateMap("IDR_SPACE");

	// The ship asked of the server; no answer ends the session.
	g_pServer->RequestCreateShip(clientID);
	createShipAnswered = false;
	createShipResponse = false;
	WaitForAnswer(&createShipAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
	if (!createShipAnswered)
	{
		if (SinglePlayer())
		{
			returnToIntro = true;
		}
		else
		{
			serverConnectionLost = true;
		}
		state = STATE_NONE;
		return true;
	}

	RefreshLoadingProgress();
	JumpEffect_Load();
	StarEffects_LoadShapes();
	RefreshLoadingProgress();

	char path[MAX_PATH];
	GetFileSysPath(path, "fx\\lightanim.ini", nullptr);
	Light::LoadAnimations(path);
	ClientFuseDB::Load();
	GetFileSysPath(path, clientConfig.gate_tunnels, nullptr);
	GateTunnel_Load(path);
	SoundArch_LoadClasses(1);
	RefreshLoadingProgress();

	StarSys_Load(Player_GetSystem());
	RefreshLoadingProgress();
	create_player_ship();
	RefreshLoadingProgress();
	g_pServer->Update();
	RefreshLoadingProgress();

	// The ship's cockpit (cockpits\cockpit.ini without one) for the inside
	// views.
	char file[MAX_PATH];
	const Archetype::CliShip* cli = static_cast<const Archetype::CliShip*>(
		static_cast<Ship*>(static_cast<GameObject*>(player.get()))->get_shiparch()->cliObj);
	if (!*cli->cockpit.value)
	{
		GENERAL_WARNING("ship has no cockpit definition");
		GetFileSysPath(file, "cockpits\\cockpit.ini", nullptr);
	}
	else
	{
		GetFileSysPath(file, cli->cockpit.value, nullptr);
	}
	firstPerson.load(file);
	thirdPerson.load(file);
	turret.load(file);
	rearView.load(file);

	HUD_Load();
	shipDocking = false;
	RefreshLoadingProgress();
	switch_camera(nullptr, false);
	cameraShake = 0.0f;
	RefreshLoadingProgress();
	load_cameras();
	RefreshLoadingProgress();
	FadeToBlack_FadeIn(true);
	exitShown = false;

	const int events[] = { USER_NEXT_OBJECT, USER_PREV_OBJECT, USER_CANCEL, USER_COCKPIT_CAMERA_MODE,
		USER_REARVIEW_CAMERA_MODE_OFF, USER_REARVIEW_CAMERA_MODE, USER_AUTO_TURRET };
	for (int event : events)
	{
		add(event);
	}
	RefreshLoadingProgress();
	ArrivalText_ShowSystemDelayed();

	// The ship is held until its controls are free (update_docking).
	launchHold = true;
	if (HUD_HasInterfaceState(HUD_STATE_COCKPIT))
	{
		insideView = INSIDE_FIRST_PERSON;
	}
	if (camera == nullptr)
	{
		set_camera("player", nullptr);
	}

	WaitForAnswer(&shipLaunched, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
	if (!shipLaunched)
	{
		if (SinglePlayer())
		{
			returnToIntro = true;
		}
		else
		{
			serverConnectionLost = true;
		}
	}
	state = STATE_NONE;
	if (!SinglePlayer())
	{
		Chat_ShowMessageWindow(true);
	}
	RefreshLoadingProgress();
	return true;
}

void SpaceApp::leave()
{
	KeyMap_DeactivateMap("IDR_SPACE");
	remove_all();
	archetypeCache.release();
	CharacterInfo_ResetScripts();
	switch_camera(nullptr, false);
	firstPerson.release_cockpit();
	thirdPerson.release_cockpit();
	turret.release_cockpit();
	rearView.release_cockpit();
	HUD_Unload();
	launchHold = false;
	scriptCameraSet = false;
	shipDocking = false;
	neuroNetDialogOpen = false;
	shipDockingStarted = false;

	// A ship still held by its controls let go.
	CShip* ship = CShip::cast(static_cast<GameObject*>(player.get()));
	if (ship != nullptr && ship->is_control_excluded(CEqObj::EXCLUDE_ALL))
	{
		ship->set_control_exclusion(0);
	}
	active = false;

	StarSys_Unload(nullptr);
	Mouse_SetCursor("Arrow", true);
	CObject::ReleaseAll();
	ZItem::Shutdown();
	ClientFuseDB::Shutdown();
	JumpEffect_Unload();
	StarEffects_UnloadShapes();
	GateTunnel_Unload();
	Effect_RemoveAll();
	GameLight_ClearTree();
	GameLight_ReleaseAll();
	GameLight_ShrinkHeap();
	Light::FreeAnimations();
	Sound_Shutdown();
	SoundArch_ReleaseClasses(1);
	AnimDB::Shutdown();
	NeuroNet_Destroy();
}

int SpaceApp::update(float dt)
{
	if (camera == nullptr)
	{
		return STATE_INTRO;
	}

	if (!Timing_IsGameSuspended())
	{
		state = STATE_NONE;
		ObjDB_Update(dt);
		AnimDB::Update(dt);
		PhySys::Update(StarSys_GetSystem(), dt);
		ObjDB_MoveBeams(dt);
		Collide_Update();
		Tradelane_Update(dt, camera);
		if (GetConfigOption(CONFIG_LIGHTING))
		{
			GameLight_UpdateAll(dt);
			GameLight_BuildTree();
		}
		update_docking();
		if (camera != nullptr)
		{
			camera->update(dt);
		}
		StarSys_Update(dt);
		MaterialLib_Update(dt);
	}

	Sound_SetViewMode(camera->get_view_mode());
	Sound_Update(camera, dt);

	const bool drawn = RenderMgr_BeginScene();
	if (drawn)
	{
		WireControls_Begin();
		ButtonControl_Load();
		HUD_UpdateMouseSteering();
		HUD_Targetable_Objects_HideIndicators();
		if (camera != nullptr)
		{
			camera->setup();
			camera->render(0xFFFF, 0);
		}
		WireControls_Flush();
		ButtonControl_Flush();
		Font_Flush();
		Win3D_Draw();
		if (dt > 0.0f && !Timing_IsSuspended())
		{
			FadeToBlack_Update(dt);
			FadeToBlack_Draw(camera);
		}
		RenderMgr_EndScene();
	}

	ObjDB_RemoveGone();
	if (!Timing_IsGameSuspended())
	{
		ObjDB_UpdateRemote(dt);
	}
	carry_out_pending();

	if (player.get() != nullptr)
	{
		Player_SetPosition(player.get()->get_position());
		Player_SetOrientation(player.get()->get_orientation());
	}

	// The view is done: the player's view back - or, without a ship, the
	// message that it is lost, once.
	if (camera != nullptr && camera->is_finished())
	{
		if (player.get() == nullptr)
		{
			if (!exitShown)
			{
				NN_Exit_ShowShipLostMessage();
				exitShown = true;
			}
		}
		else
		{
			set_camera("player", player.get());
			scriptCameraSet = false;
		}
	}

	if (drawn)
	{
		RenderMgr_SwapBuffers();
	}
	LoadingScreen_Start();
	return state;
}

void SpaceApp::update_docking()
{
	if (launchHold)
	{
		// Once the launched ship's controls are free, the player's view back
		// (unless a script camera was set).
		CShip* ship = CShip::cast(static_cast<GameObject*>(player.get()));
		if (ship != nullptr && !ship->is_control_excluded(CEqObj::EXCLUDE_PLAYER))
		{
			launchHold = false;
			if (!scriptCameraSet)
			{
				set_camera("player", nullptr);
			}
		}
	}
	else if (!shipDocking)
	{
		// The view looking at the player's ship and its behaviour having a
		// docking port: the ship invincible while it docks, the dock's camera
		// the view at a station or a docking ring, the letterbox in, the
		// player's controls taken.
		IObjRW* watched = camera->target.get();
		CShip* ship = CShip::cast(static_cast<GameObject*>(player.get()));
		if (ship != nullptr && watched == player.get())
		{
			const IObjRW* port = nullptr;
			int index = -1;
			IBehaviorManager* behavior = ship->get_behavior_interface();
			shipDocking = behavior != nullptr && behavior->get_docking_port(port, index);
			if (shipDocking)
			{
				g_pServer->SPRequestInvincibility(ship->id, true, INVINCIBILITY_DOCKING, clientID);
				unsigned int type = 0;
				if (port != nullptr)
				{
					port->get_type(type);
				}
				if (type & (OBJ_DOCKING_RING | OBJ_STATION))
				{
					Transform view;
					if (Ship_GetDockCamera(static_cast<GameObject*>(const_cast<IObjRW*>(port)), index, view))
					{
						Space_SetDockingCamera(view);
					}
				}
				Space_ReleaseStatusKeys();
				if (!Letterbox_IsOn())
				{
					Letterbox_Set(1.0f, 3.0f);
					Mouse_SetEnabled(false);
				}
				ship->set_control_exclusion(CEqObj::EXCLUDE_PLAYER);
			}
		}
	}

	// Docking: started once the ship's jump state is up, both cleared when it
	// is down again.
	if (shipDocking)
	{
		Ship* ship = static_cast<Ship*>(static_cast<GameObject*>(player.get()));
		if (ship != nullptr)
		{
			if (shipDockingStarted)
			{
				if (!ship->jumpState)
				{
					shipDockingStarted = false;
					shipDocking = false;
				}
			}
			else if (ship->jumpState)
			{
				shipDockingStarted = true;
			}
		}
	}
}

Ship* SpaceApp::create_player_ship()
{
	Ship* ship = new Ship;
	Archetype::Ship* arch = Archetype::GetShip(Player_GetShipArch());
	arch->load();
	ship->make_cobject(arch);
	arch->Release();
	CShip* cship = CShip::cast(ship);

	CShip::CreateParms parms;
	parms.id = playerShip;
	parms.objectDB = clientObjDB;
	parms.ownerPlayer = clientID;
	parms.vibe = Player_GetReputation();
	parms.costume = *Player_GetCommCostume();
	parms.voiceID = Player_GetVoice();
	parms.hitPts = Player_GetHullStatus() * arch->hitPoints;
	parms.equipment = EquipDescVector(*Player_GetEquipment());
	parms.collisionGroups = *Player_GetCollisionGroups();
	unsigned int rank;
	Reputation::Vibe::GetRank(Player_GetReputation(), rank);
	parms.rank = rank;
	wcscpy(reinterpret_cast<wchar_t*>(parms.name), reinterpret_cast<const wchar_t*>(playerName));
	cship->init(parms);

	cship->get_archetype()->cliObj->load(true);
	ShapeDB_LoadEquipment(parms.equipment, true);
	ShapeDB_HookUpInstanceMaterials(ship->get_index());
	ship->on_created();

	// With the server's synchronisation of its physics (ObjDB_UpdateRemote).
	ObjDB_Add(ship, true);
	if (!SinglePlayer())
	{
		cship->enable_collisions_r(true);
	}

	playerShipID = playerShip;
	player = ship;
	shipLaunched = false;
	g_pServer->PlayerLaunch(playerShip, clientID);
	return ship;
}

// ---- The player's ship -----------------------------------------------------

GameObject* Space_GetPlayer()
{
	return static_cast<GameObject*>(App().player.get());
}

unsigned int Space_GetClientID()
{
	return clientID;
}

bool Space_IsPlayerShip(unsigned int id)
{
	return !IsNullID(id) && App().playerShipID == id;
}

void Space_Landed(const unsigned int& base)
{
	Player_SetBase(base);
	Player_SetLocation(0);
	App().state = STATE_REFRESH_BASE;
}

void Space_StartDeathView()
{
	SpaceApp& app = App();

	// Slower to drift when an object is near the view (the status window's
	// keys let go), faster in the open (the rear view's key let go).
	ISpatialPartition* spatial = clientObjDB->get_spatial(OBJ_SOLARS);
	if (spatial != nullptr)
	{
		ISpatialPartition::Result<0x800> found;
		if (spatial->query(ISpatialPartition::Sphere(app.camera->get_position(), DEATH_NEAR_RANGE), found) > 0)
		{
			Space_ReleaseStatusKeys();
			app.death.maxSpeed = 100.0f;
		}
		else
		{
			if (hudStatus->rearView)
			{
				KeyMap_SendEvent(USER_REARVIEW_CAMERA_MODE_OFF, false);
			}
			app.death.maxSpeed = 200.0f;
		}
	}
	else
	{
		app.death.maxSpeed = 200.0f;
	}
	app.death.slowdown = 0.5f;

	// From the cockpit, the third person's view first; the death view starts
	// where the view is.
	if (app.camera == &app.firstPerson)
	{
		app.set_camera("third_person", app.player.get());
	}

	const Transform& view = static_cast<const Transform&>(GetCurrentCamera()->get_orientation());
	app.death.set_transform(view);
	app.death.rotation = view;
	app.death.place = view.translation;
	app.death.time = app.death.duration;
	app.death.speed = 1.0f;

	CEqObj* ship = CEqObj::cast(static_cast<GameObject*>(app.player.get()));
	if (ship != nullptr && !ship->is_control_excluded(EXCLUDE_DEATH))
	{
		ship->set_control_exclusion(EXCLUDE_DEATH);
	}
	app.set_camera("death", app.player.get());
}

void Space_SetPendingSystem(const unsigned int& system, bool unused)
{
	App().pendingSystem = system;
}

void Space_SetPendingBase(const unsigned int& base)
{
	App().pendingBase = base;
}

bool Space_IsLoading()
{
	return App().loading;
}

// ---- The views -------------------------------------------------------------

IEnvironment* Space_Get()
{
	return &App();
}

ICamera* Space_GetFirstPersonCamera()
{
	return &App().firstPerson;
}

ICamera* Space_GetThirdPersonCamera()
{
	return &App().thirdPerson;
}

ICamera* Space_GetTurretCamera()
{
	return &App().turret;
}

bool Space_IsInside()
{
	return GetCurrentCamera() == &App().firstPerson;
}

bool Space_IsDockingView()
{
	return GetCurrentCamera() == &App().docking;
}

void Space_SetCamera(const char* name)
{
	SpaceApp& app = App();
	if (app.active)
	{
		app.set_camera(name, nullptr);
	}
}

void Space_SetScriptCamera(IObjRW* object, const Transform* transform, const char* script)
{
	SpaceApp& app = App();
	app.script.set_script(script, object, transform);
	if (app.active)
	{
		app.set_camera("script", nullptr);
	}
	app.scriptCameraSet = true;
}

bool Space_IsScriptCameraSet()
{
	return App().scriptCameraSet;
}

void Space_SetStaticCamera(const Transform& transform)
{
	SpaceApp& app = App();
	app.staticCamera.set_transform(transform);
	if (app.active)
	{
		app.set_camera("static", nullptr);
	}
}

void Space_SetDockingCamera(const Transform& transform)
{
	SpaceApp& app = App();
	app.docking.set_transform(transform);
	if (app.active)
	{
		app.set_camera("docking", nullptr);
	}
}

void Space_FadeOutDockingCamera(float time)
{
	SpaceApp& app = App();
	if (app.camera != &app.docking)
	{
		GENERAL_ERROR("static docking camera must be the active camera before setting the fade out timer");
	}
	app.docking.fade_out(time);
}

void Space_SetCameraCut()
{
	SpaceApp& app = App();
	if (app.camera != nullptr)
	{
		app.camera->cut = true;
	}
}

// ---- The keys --------------------------------------------------------------

void Space_ReleaseStatusKeys()
{
	HUD_Status* status = hudStatus;
	if (status->rearView)
	{
		KeyMap_SendEvent(USER_REARVIEW_CAMERA_MODE_OFF, false);
	}
	if (status->turretView)
	{
		KeyMap_SendEvent(USER_AUTO_TURRET, false);
	}
}

bool Space_KeyCommand(ShipKeyCommand* command)
{
	SpaceApp& app = App();
	if (app.active)
	{
		return app.key_command(command);
	}
	return false;
}
