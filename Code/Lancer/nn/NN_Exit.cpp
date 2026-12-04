#include <stdio.h>

#include <Common/FmtStr.h>
#include <x86math/3dMath.h>

#include "cmn/ResourceString.h"
#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "Interface/TextControl.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "cmn/Mouse.h"
#include "gf/NavBar.h"
#include "Main.h"
#include "nn/NN_Exit.h"
#include "nn/NN_Pause.h"
#include "nn/NN_StoryStar.h"
#include "nn/NeuroNet.h"

/*
 * nn/NN_Exit.cpp
 *
 * The exit dialog (Alt-F4): a frame, a question and two buttons. Yes (or
 * the enter / yes keys) quits the game by destroying the main window, no
 * (or the cancel / no keys) closes the dialog. The game is paused while it
 * is open. Also the mission message space shows when the player's ship is
 * lost.
 */

namespace
{
	// The question and the buttons' texts.
	const unsigned int IDS_EXIT_QUESTION = 0x726;
	const unsigned int IDS_EXIT_YES = 0x727;
	const unsigned int IDS_EXIT_NO = 0x728;

	// The message of a lost ship (StoryStar_SetMissionMessage's kind 5).
	const unsigned int MISSION_MESSAGE_SHIP_LOST = 5;
}

class NN_Exit : public WinControl, private Event::Handler
{
public:
	NN_Exit() : quitAtOnce(false), mouseShown(false), text(nullptr), buttons(), buttonTexts()
	{
	}

	~NN_Exit() override
	{
		KeyMap_RemoveHandler(this);
	}

	bool setup(Win3D* parent, MsgArg param) override;
	// Quits at once when NN_Exit_Open asked for it.
	void update() override
	{
		if (quitAtOnce)
			quit();
	}

	void draw() override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	bool quitAtOnce;				// NN_Exit_Open's: quit in the first update

private:
	bool handle(int event) override;

	// The index of a button (-1: none of the dialog's).
	int find_button(MsgArg button) const
	{
		for (int i = 0; i < 2; i++)
		{
			if (button == reinterpret_cast<MsgArg>(buttons[i]))
				return i;
		}
		return -1;
	}

	// The dialog closed: the game resumed, the window destroyed.
	void close()
	{
		Pause_Resume(mouseShown);
		release_mouse();
		Win3D_Destroy(this);
	}

	// The game quit: the dialog closed, the main window destroyed.
	void quit()
	{
		close();
		DestroyWindow(mainWindow);
	}

	bool mouseShown;				// Pause_Suspend's answer, given back to Pause_Resume
	TextControl* text;
	WireButtonControl* buttons[2];	// yes, no
	TextControl* buttonTexts[2];
};

namespace
{
	WINFACTORY<NN_Exit> factory("NN_Exit");
}

// The open main button window and the pause window closed, the frame, the
// question and the buttons made, the game paused, the keys taken.
bool NN_Exit::setup(Win3D* parent, MsgArg param)
{
	if (!interfaceMoving)
		NeuroNet_CloseWindow();
	NavBar_ResumePendingEntry(true);
	NN_Pause* pause = static_cast<NN_Pause*>(Win3D_Find("NN_Pause"));
	if (pause != nullptr)
		pause->close();
	Mouse_SetCursor("arrow", false);

	// The dialog's layout, lowered by 0.23 to the screen's middle.
	const Vector lowered(0.0f, 0.23f, 0.0f);
	const Vector zero(0.0f, 0.0f, 0.0f);
	create_static("ExitFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp", Vector(0.0f, 0.23f, -1.0f) - lowered,
		nullptr, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
	create_static("ExitTextFrame", "Interface\\NeuroNet\\Options\\alt-f4textplain.3db",
		Vector(0.0f, 0.26f, -1.0f) - lowered, nullptr, zero, false, false, true, false, true, false, true, 0, 0, false,
		zero);
	text = create_text("ExitText", "PageHeader", Vector(0.0f, 0.264f, -1.0f) - lowered, nullptr, 0.36f, 0.03f, 1.5f,
		0, 1, 0, false);

	char name[256];
	for (int i = 0; i < 2; i++)
	{
		float x = i * 0.2f - 0.22999999f;
		sprintf(name, "ExitButtonBox%d", i);
		buttons[i] = create_button(name, "ui_select_item", Vector(x + 0.13f, -0.075f, -1.0f),
			Vector(0.089f, 0.021f, 0.0f), false, false, 0, 0, 0);
		sprintf(name, "ExitButtonText%d", i);
		buttonTexts[i] = create_text(name, "ButtonText", Vector(x + 0.13000001f, -0.071f, -1.0f), nullptr, 0.27f, 0.03f,
			1.5f, 0, 1, 0, false);
	}

	text->set_text_ids(IDS_EXIT_QUESTION);
	buttonTexts[0]->set_text_ids(IDS_EXIT_YES);
	buttonTexts[1]->set_text_ids(IDS_EXIT_NO);

	zOrder = 110;
	layer = 6;
	mouseShown = Pause_Suspend();
	KeyMap_PushHandler(this);
	add(USER_YES);
	add(USER_NO);
	add(USER_CANCEL);
	add(USER_ENTER);
	return WinControl::setup(parent, param);
}

void NN_Exit::draw()
{
	if (!Mouse_IsEnabled())
		Mouse_SetEnabled(true);
	NeuroNet_FlushControls();
	WinControl::draw();
}

bool NN_Exit::handle(int event)
{
	switch (event)
	{
	case USER_ENTER:
	case USER_YES:
		quit();
		return true;
	case USER_CANCEL:
	case USER_NO:
		close();
		return true;
	}
	return false;
}

int NN_Exit::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_VENDOR_SHOW_AT:
		set_offset(*reinterpret_cast<const Vector*>(arg1));
		move_to(transform.translation);
		return 0;
	case WIN_CLICKED:
		switch (find_button(arg1))
		{
		case 0:
			quit();
			return 0;
		case 1:
			close();
			break;
		}
		break;
	}
	return 0;
}

void NN_Exit_ShowShipLostMessage()
{
	FmtStr text;
	text.begin_mad_lib(IDS_YOU_ARE_DEAD);
	text.end_mad_lib();
	StoryStar_SetMissionMessage(text, MISSION_MESSAGE_SHIP_LOST);
}

void NN_Exit_Open(bool quitAtOnce)
{
	if (Win3D_FindByType("NN_Exit") != nullptr)
		return;

	NN_Exit* window = static_cast<NN_Exit*>(Win3D_CreateWindow("NN_Exit", "NN_Exit", nullptr, 0));
	if (window != nullptr)
	{
		Vector position(0.0f, 0.0f, 0.0f);
		window->handle_message(WIN_VENDOR_SHOW_AT, reinterpret_cast<MsgArg>(&position), 0);
		window->quitAtOnce = quitAtOnce;
		window->capture_mouse();
	}
}
