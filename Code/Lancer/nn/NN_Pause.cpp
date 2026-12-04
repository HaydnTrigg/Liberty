#include <stdio.h>

#include <Common/Common.h>
#include <x86math/3dMath.h>

#include "Interface/KeyMap.h"
#include "Interface/Intro.h"
#include "Interface/TextControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "cmn/Mouse.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "gf/LocationController.h"
#include "gf/NavBar.h"
#include "gf/ScriptSequence.h"
#include "nn/NN_LoadSave.h"
#include "nn/NN_Pause.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/Rollover.h"
#include "space/Space.h"

/*
 * nn/NN_Pause.cpp
 *
 * The pause window (the escape key in the game: Pause_Open): a black plane
 * over the screen, a frame, a title and up to five buttons - resume, save
 * (single player, in a base, when the story allows it), load, options and
 * quit to the menu (multiplayer: resume, back to the character select,
 * back to the server list, options, quit). The game is paused (Pause_Suspend) while it
 * is open; the other neural net dialogs pause it through Pause_Suspend /
 * Pause_Resume too.
 */

namespace
{
	WINFACTORY<NN_Pause> factory("NN_Pause");

	// The leave-the-server question.
	const unsigned int IDS_CONFIRM_LEAVE_SERVER = 0x76B;
}

NN_Pause::NN_Pause()
{
	closing = false;
}

NN_Pause::~NN_Pause()
{
	KeyMap_RemoveHandler(this);
}

bool NN_Pause::setup(Win3D* parent, MsgArg param)
{
	NeuroNet_CloseWindow();
	NavBar_ResumePendingEntry(true);
	Rollover_Hide();
	Mouse_SetCursor("arrow", false);

	const Vector zero(0.0f, 0.0f, 0.0f);
	create_static("Pause_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", Vector(0.0f, 0.0f, -1.0f), nullptr,
		zero, false, false, false, true, true, false, true, 0, 0, false, zero);
	create_static("PauseFrame", "Interface\\NeuroNet\\Options\\escapewindow2.cmp", Vector(0.0f, 0.009000003f, -1.0f),
		nullptr, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
	title = create_text("PauseTitle", "PageHeader", Vector(-1.4901161e-8f, 0.22000001f, -1.0f), nullptr, 0.35f, 0.03f,
		2.7f, 0, 1, 0, false);

	int count;
	if (SinglePlayer())
	{
		if (scriptSequences.all_skippable() && locationController.base != 0)
		{
			actions[1] = PAUSE_SAVE;
			actions[2] = PAUSE_LOAD;
			actions[3] = PAUSE_OPTIONS;
			actions[4] = PAUSE_QUIT;
			count = 5;
		}
		else
		{
			actions[1] = PAUSE_LOAD;
			actions[2] = PAUSE_OPTIONS;
			actions[3] = PAUSE_QUIT;
			count = 4;
		}
	}
	else
	{
		actions[1] = PAUSE_MP6;
		actions[2] = PAUSE_MP7;
		actions[3] = PAUSE_OPTIONS;
		actions[4] = PAUSE_QUIT;
		count = 5;
	}
	actions[0] = PAUSE_RESUME;

	// The rows from the column's top down, four rows spread wider.
	Vector start(0.0f, 0.149f, 0.0f);
	float spacing = 0.0825f;
	if (count == 4)
	{
		start.y = 0.12837501f;
		spacing = 0.096250005f;
	}

	char name[256];
	for (int i = 0; i < count; i++)
	{
		Vector position = start - Vector(0.0f, i * spacing, 0.0f);
		sprintf(name, "PauseButtonBox%d", i);
		buttons[i] = create_button(name, nullptr, Vector(0.0f, position.y, -1.0f), Vector(0.175f, 0.028f, 0.0f), false,
			false, 0, 0, 0);
		if (i == count - 1)
			buttons[i]->flush = true;
		sprintf(name, "PauseButtonText%d", i);
		buttonTexts[i] = create_text(name, "ButtonText", Vector(1.0244548e-8f, position.y + 0.005f, -1.0f), nullptr,
			0.27f, 0.03f, 1.5f, 0, 1, 0, false);
	}
	for (int i = count; i < 5; i++)
	{
		buttons[i] = nullptr;
		buttonTexts[i] = nullptr;
		actions[i] = PAUSE_CLOSE;
	}

	title->set_text_resource(SinglePlayer() ? 0x71C : 0x724);

	// Each button's text and tool tip.
	for (int i = 0; i < count; i++)
	{
		unsigned int text;
		unsigned int toolTip;
		switch (actions[i])
		{
		case PAUSE_RESUME:
			text = 0x71D;
			toolTip = 0x33A;
			break;
		case PAUSE_SAVE:
			text = 0x71E;
			toolTip = 0x33B;
			break;
		case PAUSE_LOAD:
			text = 0x71F;
			toolTip = 0x33C;
			break;
		case PAUSE_OPTIONS:
			text = 0x720;
			toolTip = 0x33D;
			break;
		case PAUSE_QUIT:
			text = 0x721;
			toolTip = 0x33E;
			break;
		case PAUSE_MP6:
			text = 0x752;
			toolTip = 0x33F;
			break;
		case PAUSE_MP7:
			text = 0x725;
			toolTip = 0x340;
			break;
		default:
			continue;
		}
		buttonTexts[i]->handle_message(TEXT_SET_IDS, text, 0);
		buttons[i]->handle_message(WIN_SET_TOOLTIP, toolTip, 0);
	}

	zOrder = 100;
	layer = 6;
	mouseShown = Pause_Suspend();
	KeyMap_PushHandler(this);
	add(USER_ENTER);
	add(USER_CANCEL);
	add(USER_PAUSE);
	return WinControl::setup(parent, param);
}

bool NN_Pause::handle(int event)
{
	switch (event)
	{
	case USER_CANCEL:
	case USER_ENTER:
	case USER_PAUSE:
		action(PAUSE_RESUME);
		return true;
	}
	return false;
}

// The confirmation dialog's answer is handled as a message.
bool NN_Pause::handle_command(int message, MsgArg arg1, MsgArg arg2)
{
	if (message == CONFIRM_ANSWERED)
		handle_message(CONFIRM_ANSWERED, arg1, arg2);
	return false;
}

void NN_Pause::update()
{
	WinControl::update();
	if (!Mouse_IsEnabled())
		Mouse_SetEnabled(true);
	if (closing)
		Win3D_Destroy(this);
}

void NN_Pause::draw()
{
	NeuroNet_FlushControls();
	WinControl::draw();
}

int NN_Pause::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case CONFIRM_ANSWERED:
		// Quit (or leave the server) confirmed: the game resumed, the window
		// destroyed in the next frame.
		if (arg1 == 1)
		{
			KeyMap_SendEvent(USER_EXIT_GAME, false);
			Pause_Resume(mouseShown);
			release_mouse();
			closing = true;
		}
		break;
	case WIN_VENDOR_SHOW_AT:
		set_offset(*reinterpret_cast<const Vector*>(arg1));
		move_to(transform.translation);
		return 0;
	case WIN_CLICKED:
	{
		int button = find_button(arg1);
		if (button != -1)
			action(actions[button]);
		break;
	}
	}
	return 0;
}

void NN_Pause::action(int action)
{
	wchar_t text[1024];

	switch (action)
	{
	case PAUSE_CLOSE:
	case PAUSE_RESUME:
		close();
		break;
	case PAUSE_SAVE:
		Timing_Suspend(true);
		close();
		LoadSave_Open(LOADSAVE_SAVE);
		Timing_Suspend(false);
		break;
	case PAUSE_LOAD:
		Timing_Suspend(true);
		close();
		LoadSave_Open(LOADSAVE_LOAD);
		Timing_Suspend(false);
		break;
	case PAUSE_OPTIONS:
	{
		Timing_Suspend(true);
		close();
		Win3D* window = Win3D_CreateWindow("NN_Preferences", "NN_Preferences", nullptr, 0);
		if (window != nullptr)
			static_cast<WinControl*>(window)->capture_mouse();
		Timing_Suspend(false);
		break;
	}
	case PAUSE_QUIT:
		LoadResourceString(resourceModule, IDS_QUIT_TO_MAIN_MENU, text, 1024);
		LoadSave_Confirm(this, reinterpret_cast<const unsigned short*>(text), nullptr);
		break;
	case PAUSE_MP6:
		Intro_SetReturnMode(INTRO_RETURN_CHARACTERS);
		KeyMap_SendEvent(USER_EXIT_GAME, false);
		close();
		break;
	case PAUSE_MP7:
		Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
		LoadResourceString(resourceModule, IDS_CONFIRM_LEAVE_SERVER, text, 1024);
		LoadSave_Confirm(this, reinterpret_cast<const unsigned short*>(text), nullptr);
		break;
	}
}

void NN_Pause::close()
{
	Pause_Resume(mouseShown);
	release_mouse();
	Win3D_Destroy(this);
}

void Pause_Open()
{
	if (neuroNetDialogOpen || Timing_IsSuspended() || locationController.changing_location)
		return;
	if (Mouse_IsEnabled() && !Player_InBase() && Space_GetPlayer() == nullptr)
		return;
	if (Win3D_FindByType("NN_Pause") != nullptr)
		return;

	NN_Pause* window = static_cast<NN_Pause*>(Win3D_CreateWindow("NN_Pause", "NN_Pause", nullptr, 0));
	if (window != nullptr)
	{
		Vector position(0.0f, 0.0f, 0.0f);
		window->handle_message(WIN_VENDOR_SHOW_AT, reinterpret_cast<MsgArg>(&position), 0);
		window->capture_mouse();
	}
}

bool Pause_Suspend()
{
	Timing_Suspend(true);
	bool mouse = Mouse_IsEnabled();
	Mouse_SetEnabled(true);
	return mouse;
}

void Pause_Resume(bool mouse)
{
	Timing_Suspend(false);
	Mouse_SetEnabled(mouse);
}
