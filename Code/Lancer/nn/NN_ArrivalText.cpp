#include <wchar.h>
#include <windows.h>

#include <Common/Universe.h>
#include <x86math/3dMath.h>

#include "Interface/Colors.h"
#include "Interface/TextControl.h"
#include "Interface/WinFactory.h"
#include "cmn/Letterbox.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "gf/LocationController.h"
#include "nn/NN_ArrivalText.h"
#include "nn/NN_StoryStar.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/HUD_Comm.h"

/*
 * nn/NN_ArrivalText.cpp
 *
 * The arrival text: one line in capitals at the top of the screen naming
 * where the player arrived (the base and its system, the system and its
 * region, a location and its system, or any string resource). It waits for
 * its delay - not while a mission objective or a comm is up - then types
 * itself out, stays for its time and closes.
 */

namespace
{
	WINFACTORY<NN_ArrivalText> factory("NN_ArrivalText");

	// The texts' formats: "<place>, <system>", "<system>", "<system>, <region>".
	const unsigned int IDS_ARRIVAL_PLACE = 1372;
	const unsigned int IDS_ARRIVAL_SYSTEM = 1373;
	const unsigned int IDS_ARRIVAL_SYSTEM_REGION = 1374;

	// The time a character takes to type out, in milliseconds.
	const int TYPE_INTERVAL = 60;

	// The region of a system, by the system's name (a string resource): the
	// four regions of the game's systems, 0 for any other.
	unsigned int GetRegion(unsigned int system)
	{
		if (system >= 0x30001 && system <= 0x30005)
			return 1249;
		if (system >= 0x30006 && system <= 0x3000B)
			return 1250;
		if (system >= 0x3000C && system <= 0x30011)
			return 1252;
		if (system >= 0x30012 && system <= 0x30018)
			return 1251;
		return 0;
	}

	// The name of the player's system (0: none).
	unsigned int GetSystemName()
	{
		const Universe::ISystem* info = Universe::get_system(Player_GetSystem());
		return info != nullptr ? info->get_name() : 0;
	}
}

NN_ArrivalText* arrivalTextWindow = nullptr;

NN_ArrivalText::NN_ArrivalText()
{
	arrivalTextWindow = this;
	named = false;
}

NN_ArrivalText::~NN_ArrivalText()
{
	arrivalTextWindow = nullptr;
}

bool NN_ArrivalText::setup(Win3D* parent, MsgArg param)
{
	text = create_text("ArrivalText", "PageHeader", Vector(-0.45f, 0.24f, 0.0f), nullptr, 0.95f, 0.06f, 1.4f, 0, 0, 0,
		true);
	text->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&colorLightGreen), 1);
	text->hide();
	set_offset(Vector(0.0f, 0.0f, -1.0f));
	move_to(transform.translation);
	showTime = 2.0f;
	delay = 4.0f;
	return WinControl::setup(parent, param);
}

void NN_ArrivalText::update()
{
	if (NeuroNet_IsWindowOpen())
	{
		Win3D_Destroy(this);
		return;
	}

	if (named)
	{
		if (Letterbox_IsOn())
		{
			text->hide();
			return;
		}
		if (delay <= 0.0f)
			text->show();
	}

	bool shown = text->visible;
	if (delay <= 0.0f && shown && (missionObjectiveWindow != nullptr || HUD_Comm_IsSpeakerShown()))
	{
		Win3D_Destroy(this);
		return;
	}

	Win3D::update();

	if (!text->visible)
	{
		if (missionObjectiveWindow == nullptr && !HUD_Comm_IsSpeakerShown())
		{
			delay -= Timing_GetDelta();
			if (delay < 0.0f)
				text->show();
		}
	}
	else if (!text->typing)
	{
		showTime -= Timing_GetDelta();
		if (showTime < 0.0f)
		{
			Win3D_Destroy(this);
			return;
		}
	}

	// Typed out when it shows.
	if (!shown && text->visible)
		text->handle_message(TEXT_TYPE, 1, TYPE_INTERVAL);
}

// The two names in the format, in capitals; the text set. The buffers are
// the neural net's: the first half for the first name, the second for the
// other.
static void SetTwoNames(TextControl* text, unsigned int format, unsigned int name1, unsigned int name2)
{
	wchar_t formatText[64];
	wchar_t* first = NeuroNet_Buffer();
	wchar_t* second = first + neuroNetBufferSize / 2;
	wchar_t* result = NeuroNet_Text();

	LoadResourceString(resourceModule, format, formatText, _countof(formatText));
	LoadResourceString(resourceModule, name1, first, neuroNetBufferSize / 2);
	LoadResourceString(resourceModule, name2, second, neuroNetBufferSize / 2);
	swprintf(result, neuroNetBufferSize, formatText, first, second);
	CharUpperW(result);
	text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(result), 0);
}

void NN_ArrivalText::show_base(float time)
{
	if (!Player_InBase())
		return;

	named = false;
	unsigned int base = locationController.get_base_name();
	unsigned int system = GetSystemName();
	if (base == 0 || system == 0)
		return;

	SetTwoNames(text, IDS_ARRIVAL_PLACE, base, system);

	// Shown until the time: the delay is what the typing and the showing
	// leave of it.
	int length = static_cast<int>(wcslen(NeuroNet_Text()));
	if (time > 0.0f)
	{
		delay = time - (length * (TYPE_INTERVAL / 1000.0f) + showTime);
		if (delay < 0.0f)
			delay = 0.0f;
	}
}

void NN_ArrivalText::show_system(bool delayed)
{
	named = true;
	unsigned int system = GetSystemName();
	unsigned int region = GetRegion(system);
	if (system == 0)
		return;

	if (region != 0)
	{
		SetTwoNames(text, IDS_ARRIVAL_SYSTEM_REGION, system, region);
	}
	else
	{
		wchar_t format[64];
		wchar_t* name = NeuroNet_Buffer();
		wchar_t* result = NeuroNet_Text();
		LoadResourceString(resourceModule, IDS_ARRIVAL_SYSTEM, format, _countof(format));
		LoadResourceString(resourceModule, system, name, neuroNetBufferSize / 2);
		swprintf(result, neuroNetBufferSize, format, name);
		CharUpperW(result);
		text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(result), 0);
		delay = 2.0f;
	}

	if (delayed)
		delay = 2.0f;
}

void NN_ArrivalText::show_location(unsigned int name)
{
	named = false;
	unsigned int system = GetSystemName();
	if (name == 0 || system == 0)
		return;

	SetTwoNames(text, IDS_ARRIVAL_PLACE, name, system);
	delay = 2.0f;
}

bool NN_ArrivalText::is_shown()
{
	return text->visible;
}

// The window made unless it is open (nullptr: it could not be made).
static NN_ArrivalText* GetWindow()
{
	if (arrivalTextWindow == nullptr)
		Win3D_CreateWindow("NN_ArrivalText", "NN_ArrivalText", nullptr, 0);
	return arrivalTextWindow;
}

void ArrivalText_Show(float time)
{
	if (NN_ArrivalText* window = GetWindow())
		window->show_base(time);
}

void ArrivalText_ShowSystem()
{
	if (NN_ArrivalText* window = GetWindow())
		window->show_system(false);
}

void ArrivalText_ShowSystemDelayed()
{
	if (NN_ArrivalText* window = GetWindow())
		window->show_system(true);
}

void ArrivalText_ShowLocation(unsigned int name)
{
	if (NN_ArrivalText* window = GetWindow())
		window->show_location(name);
}

void ArrivalText_ShowString(float time, int ids)
{
	if (NN_ArrivalText* window = GetWindow())
	{
		window->delay = time;
		window->named = false;
		window->text->set_text_resource(ids);
	}
}

void ArrivalText_Finish()
{
	NN_ArrivalText* window = arrivalTextWindow;
	if (window != nullptr)
	{
		if (window->delay > 0.0f)
		{
			if (window->delay > 1.0f)
				window->delay = 1.0f;
		}
		else
		{
			Win3D_Destroy(window);
		}
	}
}

void ArrivalText_Close()
{
	Win3D_Destroy(arrivalTextWindow);
}
