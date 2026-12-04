#include <string.h>

#include <Common/Common.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <Server/IServer.h>
#include <x86math/3dMath.h>

#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/StaticControl.h"
#include "Interface/WinFactory.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/Timing.h"
#include "gf/LocationController.h"
#include "gf/NavBar.h"
#include "network/ServerConnect.h"
#include "nn/NN_Buttons.h"
#include "nn/NN_Messaging.h"
#include "nn/NN_NavMap.h"
#include "nn/NN_StoryStar.h"
#include "nn/NN_Trade.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"

/*
 * nn/NN_Buttons.cpp
 *
 * The neural net's main buttons. Each button is a pair: the root, which
 * stays in the box on the HUD, turns under the mouse and sends its key map
 * event, and a hidden twin that is what moves when the window opens. A
 * window opens in steps: the twin moves from the box to the window's place
 * (MoveDone), a background grows from the twin there (ScaleDone), then the
 * window itself (found by name, or made) is put under the twin and shown.
 * Closing plays it back: the background shrinks, the twin moves back to the
 * box and is hidden. Only one window is open at a time.
 *
 * A window is known by the key map event that opens it (USER_NAV_MAP ...
 * USER_HELP); its slot in the tables is ButtonSlot's.
 */

NN_MainButton* openMainButton = nullptr;

namespace
{
	WINFACTORY<NN_MainButton> factory("NN_MainButton");

	// The time of the moves and scales of a window's opening and closing.
	const float BUTTON_TIME = 0.3f;

	// The windows' backgrounds by slot.
	const char* const BACKGROUNDS[7] =
	{
		"Interface\\NeuroNet\\NavMap\\NewNavMap\\navmap_background.cmp",
		"Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp",
		"Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp",
		"Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp",
		"Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp",
		"Interface\\NeuroNet\\Chat\\CHAT_background.cmp",
		"Interface\\intro\\objects\\MULTI_attentionreq'd.cmp"
	};

	// The buttons' tool tips.
	const int IDS_NAV_MAP_TIP = 1020;
	const int IDS_INVENTORY_TIP = 1005;
	const int IDS_MISSION_LOG_TIP = 1057;
	const int IDS_PLAYER_INFO_TIP = 1375;
	const int IDS_HELP_TIP = 1392;
	const int IDS_CHAT_TIP = 1077;
	const int IDS_GROUP_TIP = 1376;

	// The group button's models by its request (0 none, 1 trade, 2 group).
	const char* const GROUP_MODELS[3] =
	{
		"interface\\NeuroNet\\icons\\NN_request.3db",
		"interface\\NeuroNet\\icons\\NN_traderequest.3db",
		"interface\\NeuroNet\\icons\\NN_grouprequest.3db"
	};

	// The slot of a window's event (any other event: the nav map's).
	int ButtonSlot(unsigned int id)
	{
		switch (id)
		{
		case USER_INVENTORY:
			return 1;
		case USER_STORY_STAR:
			return 2;
		case USER_PLAYER_STATS:
			return 3;
		case USER_HELP:
			return 4;
		case USER_CHAT_WINDOW:
			return 5;
		case USER_GROUP_WINDOW:
			return 6;
		}
		return 0;
	}

	// The name (and type) of the window of an event (nullptr: none).
	const char* WindowName(unsigned int id)
	{
		switch (id)
		{
		case USER_NAV_MAP:
			return "NeuroNetNavMap";
		case USER_INVENTORY:
			return "NN_Inventory";
		case USER_STORY_STAR:
			return "NeuroNetStoryStar";
		case USER_PLAYER_STATS:
			return "NN_PlayerInfo";
		case USER_HELP:
			return "NN_Help";
		case USER_CHAT_WINDOW:
			return "ChatControl";
		case USER_GROUP_WINDOW:
			return "NN_GroupControl";
		}
		return nullptr;
	}

	// A control's model swapped for another; its engine instance keeps its
	// place (the transform is the last one read when it had no instance).
	void SwapModel(ButtonControl* control, const char* model, Transform& transform)
	{
		if (control->object.get_instance() != INVALID_INSTANCE_INDEX)
			transform = DALib::Engine->get_transform(control->object.get_instance());
		strcpy(control->modelFile, model);
		control->object.release();
		control->object.load(model, nullptr, false);
		if (control->object.get_instance() != INVALID_INSTANCE_INDEX)
		{
			DALib::Engine->set_transform(control->object.get_instance(), transform);
			DALib::Engine->update_instance(control->object.get_instance(), 0, 0.0f);
		}
	}
}

NN_MainButton::NN_MainButton()
{
	openWindow = nullptr;
	closingWindow = nullptr;
	openId = 0;
	closingId = 0;
	closingPosition = Vector(0.0f, 0.0f, 0.0f);
	windowBackground = nullptr;
	waitingWindow = nullptr;
	infoCard = false;
	dealerOpen = false;
	moving = false;
	openMainButton = this;
	storyPending = false;
}

NN_MainButton::~NN_MainButton()
{
	if (openMainButton == this)
		openMainButton = nullptr;
}

bool NN_MainButton::setup(Win3D* parent, MsgArg param)
{
	const Vector zero(0.0f, 0.0f, 0.0f);
	if (SinglePlayer())
		background = create_static("NNBackground", "Interface\\HUD\\HUD_nnbox5.cmp", Vector(0.403f, 0.366f, -1.0f),
			nullptr, zero, false, false, false, true, false, false, true, 0, 0, false, zero);
	else
		background = create_static("NNBackground", "Interface\\HUD\\HUD_nnbox7.cmp", Vector(0.362f, 0.366f, -1.0f),
			nullptr, zero, false, false, false, true, false, false, true, 0, 0, false, zero);

	// A button's twin (hidden) and its root at the position.
	const Vector size(0.018f, 0.018f, 0.0f);
	auto createPair = [&](const char* name, const char* rootName, const char* model, const Vector& position,
		int toolTip, int event, ButtonControl*& button, ButtonControl*& root)
	{
		button = create_button_control(name, model, nullptr, "ui_select_item", nullptr, position, nullptr, size, false,
			false, false, false, 0, 0, 0);
		button->homePosition = position;
		button->hide();
		root = create_button_control(rootName, model, nullptr, "ui_select_item", nullptr, position, nullptr, size,
			false, false, false, false, toolTip, 0, event);
		root->handle_message(BUTTON_SET_ROTATE, 1, 0);
	};

	createPair("NNNavmapButton", "NNNavmapButtonRoot", "interface\\NeuroNet\\icons\\NN_Map.3db",
		Vector(0.45600003f, 0.459f, -1.25f), IDS_NAV_MAP_TIP, USER_NAV_MAP, navMapButton, navMapRoot);
	createPair("NNInventoryButton", "NNInventoryButtonRoot", "interface\\NeuroNet\\icons\\NN_Inventory.3db",
		Vector(0.504f, 0.459f, -1.25f), IDS_INVENTORY_TIP, USER_INVENTORY, inventoryButton, inventoryRoot);
	createPair("NNMissionLogButton", "NNMissionLogButtonRoot", "interface\\NeuroNet\\icons\\NN_storystar.3db",
		Vector(0.40800002f, 0.459f, -1.25f), IDS_MISSION_LOG_TIP, USER_STORY_STAR, missionLogButton, missionLogRoot);
	createPair("NNPlayerInfoButton", "NNPlayerInfoButtonRoot", "interface\\NeuroNet\\icons\\NN_PlayerStatus.3db",
		Vector(0.55200005f, 0.459f, -1.25f), IDS_PLAYER_INFO_TIP, USER_PLAYER_STATS, playerInfoButton,
		playerInfoRoot);
	createPair("NNHelpButton", "NNHelpButtonRoot", "interface\\NeuroNet\\icons\\NN_info.3db",
		Vector(0.6f, 0.459f, -1.25f), IDS_HELP_TIP, USER_HELP, helpButton, helpRoot);
	if (!SinglePlayer())
	{
		createPair("NNChatButton", "NNChatButtonRoot", "interface\\NeuroNet\\icons\\NN_Chat.3db",
			Vector(0.36f, 0.459f, -1.25f), IDS_CHAT_TIP, USER_CHAT_WINDOW, chatButton, chatRoot);
		createPair("NNGroupButton", "NNGroupButtonRoot", GROUP_MODELS[0], Vector(0.31200004f, 0.459f, -1.25f),
			IDS_GROUP_TIP, USER_GROUP_WINDOW, groupButton, groupRoot);
	}
	else
	{
		chatButton = nullptr;
		groupButton = nullptr;
		chatRoot = nullptr;
		groupRoot = nullptr;
	}

	for (int event : { USER_NAV_MAP, USER_INVENTORY, USER_STORY_STAR, USER_PLAYER_STATS, USER_HELP, USER_CHAT_WINDOW,
		USER_GROUP_WINDOW, USER_DISPLAY_LAST_OBJECTIVE, USER_INVENTORY_CLOSE })
		add(event);

	buttons[0] = navMapButton;
	buttons[1] = inventoryButton;
	buttons[2] = missionLogButton;
	buttons[3] = playerInfoButton;
	buttons[4] = helpButton;
	buttons[5] = chatButton;
	buttons[6] = groupButton;
	roots[0] = navMapRoot;
	roots[1] = inventoryRoot;
	roots[2] = missionLogRoot;
	roots[3] = playerInfoRoot;
	roots[4] = helpRoot;
	roots[5] = chatRoot;
	roots[6] = groupRoot;

	buttonPositions[0] = Vector(0.0f, 0.06f, -1.25f);
	buttonPositions[1] = Vector(0.0f, 0.07f, -1.25f);
	buttonPositions[2] = Vector(0.0f, 0.07f, -1.25f);
	buttonPositions[3] = Vector(0.0f, 0.08f, -1.25f);
	buttonPositions[4] = Vector(0.0f, 0.08f, -1.25f);
	buttonPositions[5] = Vector(0.0f, 0.055f, -1.0f);
	buttonPositions[6] = Vector(0.0f, 0.05f, -1.0f);

	windowPositions[0] = Vector(-0.62f, 0.3f, -1.25f);
	windowPositions[1] = Vector(0.0f, 0.076f, -1.288f);
	windowPositions[2] = Vector(0.0f, 0.076f, -1.288f);
	windowPositions[3] = Vector(0.0f, 0.076f, -1.288f);
	windowPositions[4] = Vector(0.0f, 0.076f, -1.288f);
	windowPositions[5] = Vector(0.0f, 0.0f, -1.0f);
	windowPositions[6] = Vector(0.0f, 0.0f, -1.0f);

	backgroundPositions[0] = Vector(0.0f, 0.07f, -1.47f);
	backgroundPositions[1] = Vector(0.0f, 0.076f, -1.288f);
	backgroundPositions[2] = Vector(0.0f, 0.076f, -1.288f);
	backgroundPositions[3] = Vector(0.0f, 0.076f, -1.288f);
	backgroundPositions[4] = Vector(0.0f, 0.076f, -1.288f);
	backgroundPositions[5] = Vector(0.0f, 0.055f, -1.0f);
	backgroundPositions[6] = Vector(0.0f, 0.05f, -1.0f);

	closeScales[0] = 0.08f;
	closeScales[1] = 0.05f;
	closeScales[2] = 0.05f;
	closeScales[3] = 0.05f;
	closeScales[4] = 0.05f;
	closeScales[5] = 0.08f;
	closeScales[6] = 0.08f;

	return WinControl::setup(parent, param);
}

void NN_MainButton::set_window_position(unsigned int id, const Vector& position)
{
	windowPositions[ButtonSlot(id)] = position;
}

Win3D* NN_MainButton::get_button(unsigned int id)
{
	return buttons[ButtonSlot(id)];
}

void NN_MainButton::update()
{
	// The story's neural net opened in multiplayer as if no dialog were open.
	if (!SinglePlayer() && storyPending && openWindow == nullptr && !Timing_IsSuspended())
	{
		Letterbox_Set(0.0f, 3.0f);
		Mouse_SetEnabled(true);
		Mouse_SetCursor("Arrow", false);
		neuroNetDialogOpen = false;
		handle(USER_STORY_STAR);
		neuroNetDialogOpen = true;
	}

	WinControl::update();
	ButtonMover::Update();
	ButtonScaler::Update();
	StoryStar_ShowNextObjective();
	Messaging_Update(static_cast<float>(Timing_GetDelta()));

	// The inventory's event once the dealer closed (or once the buttons
	// stopped while it opened).
	if (dealerOpen && !NeuroNet_IsUnavailable() && Win3D_Find("NN_Dealer") == nullptr && !ButtonMover::IsActive() &&
		!ButtonScaler::IsActive())
	{
		dealerOpen = false;
		KeyMap_SendEvent(USER_INVENTORY, false);
	}
	if (moving && !NeuroNet_IsUnavailable() && Win3D_Find("NN_Dealer") != nullptr && !ButtonMover::IsActive() &&
		!ButtonScaler::IsActive())
	{
		moving = false;
		KeyMap_SendEvent(USER_INVENTORY, false);
	}
}

// While the neural net cannot be used the open window is closed (once the
// buttons stopped, unless the room's camera moves). Nothing is drawn under
// a letterbox (but for the story's neural net) or a dialog (but for an open
// window); the window closing is not drawn while its background shrinks,
// the open window not while its twin moves.
void NN_MainButton::draw()
{
	if (NeuroNet_IsUnavailable() && !neuroNetDialogOpen)
	{
		if (openWindow != nullptr && !ButtonMover::IsActive() && !interfaceMoving)
			close_window();
		return;
	}
	if (Letterbox_IsOn() && !storyPending)
		return;
	if (neuroNetDialogOpen && openWindow == nullptr)
		return;

	for (Win3D* window = child; window != nullptr; window = window->next)
	{
		if (window == closingWindow && ButtonScaler::IsActive())
			continue;
		if (window == openWindow && !ButtonMover::IsActive())
			Win3D_DrawChildren(window);
		else if (window->visible)
			window->draw();
	}
	NavMap_OpenPending();
}

// The story star's event needs only the first of NeuroNet_IsUnavailable's
// conditions (it also opens without a ship).
bool NN_MainButton::handle(int event)
{
	if (event == USER_STORY_STAR)
	{
		if (neuroNetDialogOpen || !Mouse_IsEnabled() || Timing_IsSuspended() || locationController.changing_location)
			return false;
	}
	else if (NeuroNet_IsUnavailable())
		return false;

	switch (event)
	{
	case USER_DISPLAY_LAST_OBJECTIVE:
		StoryStar_RequeueLastObjective();
		return true;

	case USER_STACKABLE_CANCEL:
		close_window();
		return true;

	case USER_INVENTORY_CLOSE:
		if (openWindow == buttons[1])
			close_window();
		else
		{
			dealerOpen = false;
			open_window(buttons[1], USER_INVENTORY);
		}
		return true;

	case USER_NAV_MAP:
	case USER_PLAYER_STATS:
	case USER_INVENTORY:
	case USER_STORY_STAR:
	case USER_CHAT_WINDOW:
	case USER_GROUP_WINDOW:
	case USER_HELP:
	{
		WinControl* window = buttons[ButtonSlot(event)];
		if (openWindow == window)
		{
			// Closed: the inventory's event goes again once the dealer closes.
			if (Win3D_Find("NN_Dealer") != nullptr)
				dealerOpen = true;
			close_window();
			return true;
		}

		dealerOpen = false;
		moving = false;
		if (Win3D_Find("NN_Dealer") != nullptr && (ButtonMover::IsActive() || ButtonScaler::IsActive()))
		{
			moving = true;
			return false;
		}
		open_window(window, event);
		return true;
	}
	}
	return false;
}

void NN_MainButton::open_window(WinControl* window, unsigned int id)
{
	if (waitingWindow == nullptr && neuroNetDialogOpen)
		return;
	if (ButtonMover::IsActive() || ButtonScaler::IsActive())
		return;
	if (tradeWindow != nullptr)
	{
		g_pServer->TerminateTrade(clientID, 0);
		tradeWindow->handle_message(WIN_COMMAND_HIDE, 0, 0);
	}
	if (window == openWindow)
		return;
	NavBar_ResumePendingEntry(true);

	if (openWindow != nullptr)
	{
		waitingId = id;
		waitingWindow = window;
		close_window();
		return;
	}

	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_MOTION_SWISH);
	window->show();
	ButtonMover::Begin(BUTTON_TIME);
	ButtonMover::Add(window, window->homePosition, open_position(ButtonSlot(id)));
	openWindow = window;
	openId = id;
	add_cancel(0);
	select_roots();
}

void NN_MainButton::close()
{
	if (openWindow != nullptr)
		openWindow->hide();
	openWindow = nullptr;
	destroy_background();
	ButtonMover::Finish();
}

void NN_MainButton::close_window()
{
	if (ButtonMover::IsActive() || ButtonScaler::IsActive() || openWindow == nullptr)
		return;
	const char* name = WindowName(openId);
	if (name == nullptr)
		return;

	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_MOTION_SWISH);
	closingWindow = openWindow;
	closingId = openId;
	closingToolTip = openToolTip;
	int slot = ButtonSlot(closingId);
	closingPosition = open_position(slot);
	Win3D* window = Win3D_Find(name);
	if (window != nullptr)
		window->handle_command(WIN_COMMAND_HIDE, 0, 0);
	make_background(1.0f);
	ButtonScaler::Begin(BUTTON_TIME);
	ButtonScaler::Add(windowBackground, 1.0f, open_scale(slot));
	openWindow = nullptr;
	select_roots();
}

// A background done scaling. Shrunk (a window closing): destroyed, and the
// twin moves back to the box. Grown (a window opening): destroyed (the
// inventory's stays unless it was the dealer's card), and the window put
// under the twin, placed and shown - unless a dialog opened meanwhile.
void NN_MainButton::ScaleDone()
{
	if (closingWindow != nullptr)
	{
		destroy_background();
		if (!ButtonMover::IsActive())
			ButtonMover::Begin(BUTTON_TIME);
		closingWindow->move_to(Vector(0.0f, 0.0f, 0.0f));
		ButtonMover::Add(closingWindow, closingPosition, closingWindow->homePosition);
		closingWindow->toolTip = closingToolTip;
		remove_cancel(0);
		return;
	}
	if (openWindow == nullptr)
		return;

	if (openId != USER_INVENTORY || infoCard)
		destroy_background();
	infoCard = false;
	const char* name = WindowName(openId);
	if (name == nullptr)
		return;

	if (!storyPending && neuroNetDialogOpen)
	{
		openWindow->hide();
		openWindow = nullptr;
		select_roots();
		return;
	}

	Win3D* window = Win3D_Find(name);
	if (window == nullptr)
		window = Win3D_CreateWindow(name, name, openWindow, 0);
	else
		Win3D_SetParent(window, openWindow);
	openToolTip = openWindow->toolTip;
	openWindow->toolTip = 0;
	if (window == nullptr)
		return;

	openWindow->move_to(windowPositions[ButtonSlot(openId)]);
	window->handle_command(WIN_COMMAND_SHOW, 0, 0);
	window->show();
	InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WINDOW_OPEN);
	add_cancel(0);
	select_roots();
}

int NN_MainButton::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	// The buttons show no tool tips while they move or scale.
	if (message == WIN_HANDLES_TOOLTIP && (ButtonScaler::IsActive() || ButtonMover::IsActive()))
		return 1;
	return WinControl::handle_message(message, arg1, arg2);
}

// A twin done moving: a window that closed hidden; a window opening gets
// its background, grown from its small scale; else the window waiting is
// opened.
void NN_MainButton::MoveDone()
{
	if (ButtonScaler::IsActive())
		ScaleDone();
	if (closingWindow != nullptr)
	{
		closingWindow->hide();
		closingWindow = nullptr;
		select_roots();
	}
	if (openWindow != nullptr)
	{
		int slot = ButtonSlot(openId);
		make_background(open_scale(slot));
		ButtonScaler::Begin(BUTTON_TIME);
		ButtonScaler::Add(windowBackground, open_scale(slot), 1.0f);
		return;
	}

	destroy_background();
	if (waitingWindow != nullptr)
	{
		open_window(waitingWindow, waitingId);
		waitingWindow = nullptr;
	}
}

// The background is the window's own (the dealer's big information card for
// the inventory opened from it), at its place.
void NN_MainButton::make_background(float scale)
{
	destroy_background();
	const Vector zero(0.0f, 0.0f, 0.0f);
	int slot = ButtonSlot(openId);
	if (infoCard)
		windowBackground = create_static("ScaledBackground",
			"Interface\\NeuroNet\\Inventory\\INV_biginforcard_center.cmp", Vector(0.0f, -0.086f, -1.288f), nullptr,
			zero, false, false, false, true, false, false, true, 0, 0, false, zero);
	else
		windowBackground = create_static("ScaledBackground", BACKGROUNDS[slot], backgroundPositions[slot], nullptr,
			zero, false, false, false, true, false, false, true, 0, 0, false, zero);

	INSTANCE_INDEX instance = windowBackground->object.get_instance();
	Transform transform;
	transform.translation = DALib::Engine->get_transform(instance).translation;
	transform.scale(scale);
	DALib::Engine->set_transform(instance, transform);
	DALib::Engine->update_instance(instance, 0, 0.0f);
}

void NN_MainButton::destroy_background()
{
	if (windowBackground != nullptr)
	{
		Win3D_Destroy(windowBackground);
		windowBackground = nullptr;
	}
}

bool NN_MainButton::is_window_open()
{
	return openWindow != nullptr;
}

void NN_MainButton::set_group_red(bool red)
{
	groupButton->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&colorRed), red);
	groupRoot->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&colorRed), red);
}

void NN_MainButton::set_group_request(int request)
{
	if (request < 0 || request > 2)
		return;
	Transform transform;
	SwapModel(groupButton, GROUP_MODELS[request], transform);
	SwapModel(groupRoot, GROUP_MODELS[request], transform);
}

void NN_MainButton::use_info_card()
{
	infoCard = true;
}

void NN_MainButton::set_story_pending(bool pending)
{
	storyPending = pending;
}

bool NN_MainButton::is_story_pending()
{
	return storyPending;
}
