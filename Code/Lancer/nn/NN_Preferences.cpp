#include <stdio.h>
#include <stdlib.h>
#include <wchar.h>

#include <algorithm>
#include <vector>

#include <windows.h>

#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <Common/ParagraphNode.h>
#include <Common/RenderDisplayList.h>
#include <Common/Timing.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RP9/RenderPipeline.h>
#include <Server/IServer.h>

#include "Config.h"
#include "Main.h"
#include "PerfOptions.h"
#include "PixelFormat.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "cmn/RenderMgr.h"
#include "cmn/ResourceString.h"
#include "cmn/Sound.h"
#include "cmn/Timing.h"
#include "network/ServerConnect.h"
#include "nn/NN_Pause.h"
#include "nn/NN_Preferences.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/Rollover.h"
#include "nn/ToolTip.h"
#include "supt/Support.h"

/*
 * nn/NN_Preferences.cpp
 *
 * The options window. Its pages (by tab): 0 the key map - three groups of
 * commands read from interface\keylist.ini, thirteen rows at a time, each
 * with two keys that are changed by clicking one and pressing the new key -,
 * 1 - 3 the options pages (interface, video, audio) of interface\optlist.ini,
 * each row a slider or a check box bound to a PerfOptions option, and 4 the
 * credits (out of the game only). The display mode is a row of the first
 * options page; a change of it is set at once and kept only when it is
 * confirmed within ten seconds.
 *
 * Out of the game (the intro's options) the window slides in from the left,
 * its model turns over between the pages and it slides out again when it is
 * accepted. In the game it pauses the game and shows its pages at once.
 * Leaving a changed page asks whether to keep the changes; the options are
 * saved to PerfOptions.ini when they are kept or the window is accepted, the
 * key map to the user's key file.
 */

namespace
{
	WINFACTORY<NN_Preferences> factory("NN_Preferences");

	// The files the window reads and writes.
	const char* const OPTIONS_FILE = "../Data/interface/optlist.ini";
	const char* const KEYS_FILE = "../Data/interface/keylist.ini";
	const char* const PERF_OPTIONS_FILE = "PerfOptions.ini";

	// The pages (NN_Preferences::page) and the buttons pressed
	// (NN_Preferences::button: a page's tab, accept or close).
	enum
	{
		PAGE_KEYS			= 0,
		PAGE_INTERFACE		= 1,
		PAGE_VIDEO			= 2,
		PAGE_AUDIO			= 3,
		PAGE_CREDITS		= 4,
		BUTTON_ACCEPT		= 5,
		BUTTON_CLOSE		= 6
	};

	// The rows of an options page and of the key map page.
	const int OPTION_ROWS = 14;
	const int KEY_ROWS = 13;

	// The options (their PerfOptions string ids) the pages treat on their own.
	enum
	{
		IDS_OPTION_GAMMA			= 1332,		// only when the device has gamma control
		IDS_OPTION_RESOLUTION		= 1334,		// the display mode: a cycle and its text instead of a slider
		IDS_OPTION_SFX_VOLUME		= 1336,
		IDS_OPTION_MUSIC_VOLUME		= 1337,
		IDS_OPTION_ASTEROIDS		= 1404,
		IDS_OPTION_NEBULA			= 1405,
		IDS_OPTION_APPLY_DISPLAY	= 1406,		// the button that sets the display mode chosen
		IDS_OPTION_DIFFICULTY		= 1407,
		IDS_OPTION_VOICE_VOLUME		= 1409,
		IDS_OPTION_INTERFACE_VOLUME	= 1411,
		IDS_OPTION_AMBIENT_VOLUME	= 1412,
		IDS_OPTION_SUN_EFFECT		= 1482,
		IDS_OPTION_ENVIRONMENT_MAPS	= 1623,		// only when the device has cube maps
		IDS_OPTION_DITHER			= 1663,		// not at 32 bits
		IDS_OPTION_MAX_SOUNDS		= 1671,
		IDS_OPTION_GRAPHICS_DETAIL	= 1895		// sets the video page's options by their ranges
	};

	// The window's texts (string resources).
	const unsigned int IDS_OPTIONS = 0x4F8;
	const unsigned int IDS_GENERAL = 0x52E;					// the tabs
	const unsigned int IDS_CONTROLS = 0x52F;
	const unsigned int IDS_PERFORMANCE = 0x5E2;
	const unsigned int IDS_AUDIO = 0x5E3;
	const unsigned int IDS_CREDITS = 0x532;
	const unsigned int IDS_MAIN_MENU = 0x533;
	const unsigned int IDS_CONTROL_OPTIONS = 0x691;			// the pages' titles
	const unsigned int IDS_GENERAL_OPTIONS = 0x68E;
	const unsigned int IDS_PERFORMANCE_OPTIONS = 0x68D;
	const unsigned int IDS_AUDIO_OPTIONS = 0x68F;
	const unsigned int IDS_ENABLED = 0x65F;					// a check box's state
	const unsigned int IDS_DISABLED = 0x67A;
	const unsigned int IDS_DEFAULT = 0x5E4;
	const unsigned int IDS_REPLAY = 0x765;					// the defaults button on the credits page
	const unsigned int IDS_APPLY = 0x60B;					// the display mode's button
	const unsigned int IDS_DIFFICULTY[4] = { 0x702, 0x703, 0x704, 0x705 };	// God Mode, Easy, Average, Hard
	const unsigned int IDS_SHIP_CONTROLS = 0x76E;			// the key map's groups
	const unsigned int IDS_USER_INTERFACE = 0x76F;
	const unsigned int IDS_MULTIPLAYER = 0x770;
	const unsigned int IDS_PRIMARY = 0x763;					// the key map's columns
	const unsigned int IDS_SECONDARY = 0x764;
	const unsigned int IDS_KEY_ASSIGNMENT_TIP = 0x68C;		// how to change a key
	const unsigned int IDS_SELECT_MOVE = 0xC2E;				// the second group's header row and its description
	const unsigned int IDS_SELECT_MOVE_INFO = 0xCF7;
	const unsigned int IDS_PRESS_NEW_KEY_FOR = 0x5E6;		// the prompt
	const unsigned int IDS_ALREADY_MAPPED_TO = 0x5EB;
	const unsigned int IDS_CONTINUE = 0x5E8;
	const unsigned int IDS_CLEAR = 0x698;
	const unsigned int IDS_KEEP_SETTINGS = 0x778;
	const unsigned int IDS_REVERTING_IN = 0x779;
	const unsigned int IDS_CREDITS_FIRST = 0x6003F;			// the credits' infocards
	const unsigned int IDS_CREDITS_LAST = 0x60048;

	// The resolutions the video page offers (at 16 bits, then at 32).
	const unsigned int RESOLUTION_WIDTHS[5] = { 800, 1024, 1152, 1280, 1600 };
	const unsigned int RESOLUTION_HEIGHTS[5] = { 600, 768, 864, 960, 1200 };

	// The seconds a display change waits to be confirmed.
	const double CONFIRM_TIME = 10.0;

	// A notification's control (arg1) is the control.
	bool IsControl(MsgArg arg, const void* control)
	{
		return arg == reinterpret_cast<MsgArg>(control);
	}

	void SetText(WinControl* control, const wchar_t* text)
	{
		control->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
	}

	// A string resource (up to 63 characters) as the control's text.
	void SetTextResource(WinControl* control, unsigned int ids)
	{
		wchar_t text[64];
		LoadResourceString(resourceModule, ids, text, 64);
		SetText(control, text);
	}

	void SetClickable(WinControl* control, bool clickable)
	{
		control->handle_message(TEXT_SET_CLICKABLE, clickable ? 1 : 0, 0);
	}

	int GetScrollPos(WinControl* scroll)
	{
		return scroll->handle_message(SCROLL_GET_POS, 0, 0);
	}

	// A position from a float, converted as the game always did (through an
	// int: -1 becomes 0xFFFFFFFF).
	unsigned int FloatArg(double value)
	{
		return static_cast<unsigned int>(static_cast<int>(value));
	}

	unsigned int GetToggleState(ButtonControl* toggle)
	{
		unsigned int state;
		toggle->handle_message(TOGGLE_GET_STATE, reinterpret_cast<MsgArg>(&state), 0);
		return state;
	}

	// A slider of whole steps, its thumb one step long.
	void MakeDiscrete(UIScroll* scroll)
	{
		scroll->discrete = true;
		scroll->page = 1.0f;
	}

	// "1024 x 768", with " x 32" / " x 16" when the 32-bit modes are offered
	// too.
	void FormatResolution(wchar_t* text, size_t size, unsigned int width, unsigned int height, bool showDepth,
		bool deep)
	{
		if (!showDepth)
			swprintf(text, size, L"%d x %d", width, height);
		else if (deep)
			swprintf(text, size, L"%d x %d x 32", width, height);
		else
			swprintf(text, size, L"%d x %d x 16", width, height);
	}

	void ShowTip(int ids)
	{
		ToolTipInfo tip;
		tip.id = ids;
		tip.ids = ids;
		Rollover_ShowTipAt(tip, 0.0f, 0.2f);
	}

	void StopTestSounds()
	{
		InterfaceSound_Stop(INTERFACE_SOUND_VOICE_TEST);
		InterfaceSound_Stop(INTERFACE_SOUND_EFFECTS_TEST);
		InterfaceSound_Stop(INTERFACE_SOUND_MUSIC_TEST);
	}

	// The row's option on the page shown, the rows scrolled to firstOption
	// (an empty one off the options pages).
	PreferenceOption GetPageOption(const NN_Preferences& window, int row)
	{
		const std::vector<PreferenceOption>* options = window.page_options();
		const int index = window.firstOption + row;
		if (options == nullptr || index < 0 || index >= static_cast<int>(options->size()))
			return PreferenceOption();
		return (*options)[index];
	}

	// An option's value as its row's control shows it (layout_rows): a
	// slider's position, a check box's state; -1 for a line without a value.
	float GetOptionRowValue(const PreferenceOption& option)
	{
		PerfOptions::CallbackClass* callback = PerfOptions::FindCallback(option.ids);
		if (option.single || callback == nullptr)
			return -1.0f;
		if (option.slider)
			return static_cast<float>(static_cast<unsigned int>(callback->applied * 100.0f));
		return callback->applied > 0.999f ? 1.0f : 0.0f;
	}

	// The interface page's row of the option (-1: none).
	int FindInterfaceRow(const NN_Preferences& window, int ids)
	{
		for (int i = 0; i < OPTION_ROWS; i++)
		{
			if (window.interfaceOptions[i].ids == ids)
				return i;
		}
		return -1;
	}

	// The graphics detail to default to: the device's (1; 0.75 without
	// hardware geometry, 0.5 when its ability 3 is below 0x011 in the top
	// twelve bits too) or the processor's (above 1000 MHz 1; from 800 0.75 with
	// hardware geometry, else 0.6; from 700 0.6; below that 0.25), the lower
	// one.
	float GetDefaultDetail()
	{
		float device = 1.0f;
		U32 geometry = 0;
		if (DALib::Pipeline->query_device_ability(RP_A_DEVICE_GEOMETRY, &geometry) >= GR_OK && !geometry)
		{
			device = 0.75f;
			U32 ability = 0;
			if (DALib::Pipeline->query_device_ability(RP_A_ABILITY3, &ability) >= GR_OK &&
				(ability & 0xFFF00000) < 0x01100000)
				device = 0.5f;
		}

		float speed = 1.0f;
		int mhz = Timing::GetMachineSpeed();
		if (mhz <= 1000)
		{
			speed = geometry ? 0.75f : 0.6f;
			if (mhz < 800)
			{
				speed = 0.6f;
				if (mhz < 700)
					speed = 0.25f;
			}
		}
		return device < speed ? device : speed;
	}

	// The prompt (the frame asking for a key or about a change) hidden.
	void HidePrompt(NN_Preferences& window)
	{
		window.setKeyText1->hide();
		window.setKeyText2->hide();
		window.setKeyText3->hide();
		window.setKeyOverwriteText->hide();
		window.setKeyCancelText->hide();
		window.setKeyOverwriteButton->hide();
		window.setKeyCancelButton->hide();
		window.setKeyFrame->hide();
	}

	// The wait for a key ended: the prompt hidden, the key map's rows and
	// their buttons and frames shown again. (As shipped the frames' loop
	// also showed one frame past the fourteen - the first row's button, shown
	// already; the fourteenth frame is shown by hide_rows.)
	void EndKeyWait(NN_Preferences& window)
	{
		window.awaitingKey = false;
		Win3D_ReleaseCapture(&window);
		HidePrompt(window);
		window.hide_rows(false);
		for (int i = 0; i < KEY_ROWS; i++)
		{
			window.keyButtons[i]->show();
			window.altKeyButtons[i]->show();
			window.rowFrames[i]->show();
		}
	}

	// The credits page hidden: its tab light blue, the defaults button's text
	// back to "DEFAULT" (the credits use it to start again), the button
	// and the title hidden.
	void HideCredits(NN_Preferences& window)
	{
		window.creditsMessage->hide();
		window.creditsText->color = colorLightBlue;
		SetTextResource(window.defaultsText, IDS_DEFAULT);
		window.defaultsButton->hide();
		window.defaultsText->hide();
		window.screenTitle->hide();
	}

	// The page shown hidden (a changed page asks first).
	void HideShownPage(NN_Preferences& window)
	{
		switch (window.page)
		{
		case PAGE_KEYS:
			window.hide_page0();
			break;
		case PAGE_INTERFACE:
			window.hide_page1();
			break;
		case PAGE_VIDEO:
			window.hide_page2();
			break;
		case PAGE_AUDIO:
			window.hide_page3();
			break;
		case PAGE_CREDITS:
			HideCredits(window);
			break;
		}
	}

	// The page chosen shown.
	void ShowChosenPage(NN_Preferences& window)
	{
		switch (window.page)
		{
		case PAGE_KEYS:
			window.show_page0();
			break;
		case PAGE_INTERFACE:
			window.show_page1();
			break;
		case PAGE_VIDEO:
			window.show_page2();
			break;
		case PAGE_AUDIO:
			window.show_page3();
			break;
		case PAGE_CREDITS:
			window.show_page4();
			break;
		}
	}

	// A tab, accept or close pressed: the page shown hidden and, unless it
	// asks about its changes first, the button pressed. (The window may be
	// destroyed by it.)
	void Press(NN_Preferences& window, int button)
	{
		if (window.page != button)
		{
			window.button = button;
			HideShownPage(window);
			if (!window.pageChanged)
				window.press_button();
		}
	}
}

// ---- The options' defaults --------------------------------------------------

bool NN_Preferences_ApplyDefaults()
{
	// A window that is never set up: only its option lists and the members
	// that set the options are used. (Value-initialised: the shipped one's
	// members - the page among them - were whatever the heap held.)
	NN_Preferences* window = new NN_Preferences();
	window->apply = true;
	window->read_options(OPTIONS_FILE);

	float detail = GetDefaultDetail();
	if (detail < 0.0f)
	{
		delete window;
		return false;
	}

	PerfOptions::CallbackClass* option = PerfOptions::FindCallback("default_graphics");
	if (option)
	{
		option->set_value(detail);
		option->update();
	}
	option = PerfOptions::FindCallback("general_graphics");
	if (option)
	{
		option->set_value(detail);
		option->update();
	}
	option = PerfOptions::FindCallback("advanced_graphics");
	if (option)
	{
		option->set_value(0.0f);
		option->update();
	}

	window->show_options(static_cast<int>(detail * 100.0f));
	delete window;
	return true;
}

void PreferenceOption::read(INI_Reader& ini, bool apply)
{
	int count = ini.get_num_parameters();
	ids = ini.get_value_int(0);
	if (count > 1)
	{
		toolTip = ini.get_value_int(1);
		percent = ini.get_value_int(2);
		slider = ini.get_value_bool(3);
		greyInGame = ini.get_value_bool(4);
		if (count > 5)
		{
			detailFrom = ini.get_value_int(5);
			detailTo = ini.get_value_int(6);
		}
	}
	else
		single = true;

	if (apply)
	{
		PerfOptions::CallbackClass* option = PerfOptions::FindCallback(ids);
		if (option)
			option->set_value(percent * 0.01);
	}
}

// ---- The window ---------------------------------------------------------------

bool NN_Preferences::setup(Win3D* parent, MsgArg menu)
{
	settingUp = true;
	apply = false;
	turn = 0.0;
	turnSpeed = 360.0;
	pageChosen = false;
	turnedOver = false;
	slidingOut = false;
	slide = -2.0;
	deepModes = false;
	awaitingKey = false;
	confirmingDisplay = false;
	closed = false;
	spreadingDetail = false;
	pageChanged = false;
	keyFound = false;
	questionShown = false;
	// Made only in the game / only out of it.
	box = nullptr;
	closeButton = nullptr;
	creditsButton = nullptr;
	creditsText = nullptr;

	int i, j;
	for (i = 0; i < 5; i++)
	{
		resolutions[i].width = RESOLUTION_WIDTHS[i];
		resolutions[i].height = RESOLUTION_HEIGHTS[i];
		resolutions[i].depth = 16;
		resolutions[i + 5].width = RESOLUTION_WIDTHS[i];
		resolutions[i + 5].height = RESOLUTION_HEIGHTS[i];
		resolutions[i + 5].depth = 32;
	}
	for (i = 0; i < 10; i++)
	{
		available[i] = false;
		offeredIndex[i] = -1;
	}
	offered = 0;
	find_resolutions();

	group = 0;
	neuroNetDialogOpen = true;
	inGame = !menu;
	if (inGame)
		mouseShown = Pause_Suspend();
	page = PAGE_KEYS;

	const Vector zero(0.0f, 0.0f, 0.0f);
	if (inGame)
	{
		create_static("Options_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", Vector(0.0f, 0.0f, -1.0f),
			nullptr, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
		create_static("OptionsBox", "Interface\\NeuroNet\\Inventory\\FRONT_options_box2.cmp",
			Vector(0.0f, -0.075f, -1.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
	}
	else
	{
		box = create_static("big box", "Interface\\NeuroNet\\Inventory\\FRONT_shortoptions_box2.cmp",
			Vector(0.15f, -0.051f, -1.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0, false,
			zero);
	}

	// The display mode in use (32 bits only when the 32-bit modes are offered).
	chosenWidth = 0;
	displayWidth = 0;
	displayDeep = clientConfig.display.color_bpp == 32;
	chosenDeep = displayDeep;
	if (!deepModes && displayDeep)
	{
		displayDeep = false;
		chosenDeep = false;
	}

	// The close button and the title.
	if (inGame)
	{
		closeButton = create_button_control("PreferencesCloseButton", "Interface\\NeuroNet\\Inventory\\X.3db", nullptr,
			"ui_select_item", nullptr, Vector(0.43f, 0.231f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false, false,
			false, false, IDS_CLOSE, 0, 0);
		screenTitle = create_text("Screen Title", "PageHeader", Vector(-0.09f, 0.247f, 0.0f), nullptr, 0.481f, 0.06f,
			1.75f, IDS_OPTIONS, 1, 0, true);
	}
	else
	{
		screenTitle = create_text("Screen Title", "PageHeader", Vector(-0.09f, 0.279f, 0.0f), nullptr, 0.481f, 0.06f,
			1.75f, IDS_OPTIONS, 1, 0, true);
	}
	screenTitle->color = colorLightBlue;

	// The tabs' buttons and their texts, top to bottom; the main menu's (in
	// the game: return to the game) two steps below the last.
	float x = -0.3f;
	float y = 0.205f;
	float step = 0.077f;
	if (!inGame)
	{
		x = -0.33f;
		y = 0.21f;
		step = 0.085f;
	}
	const char* const buttonModel = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";
	interfaceButton = create_button_control("interfaceButton", buttonModel, nullptr, "ui_select_item", nullptr,
		Vector(x, y, 0.0f), nullptr, Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
	interfaceButton->set_unknown335(true);
	keymapButton = create_button_control("keymapButton", buttonModel, nullptr, "ui_select_item", nullptr,
		Vector(x, y - step, 0.0f), nullptr, Vector(0.13f, 0.025f, 0.0f), false, false, false, false, 0, 0, 0);
	keymapButton->set_unknown335(true);
	videoButton = create_button_control("VideoButton", buttonModel, nullptr, "ui_select_item", nullptr,
		Vector(x, y - step * 2, 0.0f), nullptr, Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
	videoButton->set_unknown335(true);
	audioButton = create_button_control("AudioButton", buttonModel, nullptr, "ui_select_item", nullptr,
		Vector(x, y - step * 3, 0.0f), nullptr, Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
	audioButton->set_unknown335(true);
	if (!inGame)
	{
		creditsButton = create_button_control("CreditsButton", buttonModel, nullptr, "ui_select_item", nullptr,
			Vector(x, y - step * 4, 0.0f), nullptr, Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
	}
	mainMenuButton = create_button_control("MainMenuButton", buttonModel, nullptr, "ui_select_item", nullptr,
		Vector(x, y - step * 6, 0.0f), nullptr, Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
	mainMenuButton->set_unknown335(true);

	x -= 0.13;
	tabs[1] = create_text("InterfaceText", "ButtonText", Vector(x, y + 0.015, 0.0f), nullptr, 0.258f, 0.03f, 1.25f,
		IDS_GENERAL, 1, 0, true);
	SetClickable(tabs[1], true);
	tabs[0] = create_text("keymapText", "ButtonText", Vector(x, y + 0.015 - step, 0.0f), nullptr, 0.258f, 0.03f,
		1.25f, IDS_CONTROLS, 1, 0, true);
	SetClickable(tabs[0], true);
	tabs[2] = create_text("VideoText", "ButtonText", Vector(x, y + 0.015 - step * 2, 0.0f), nullptr, 0.258f, 0.03f,
		1.25f, IDS_PERFORMANCE, 1, 0, true);
	SetClickable(tabs[2], true);
	tabs[3] = create_text("AudioText", "ButtonText", Vector(x, y + 0.015 - step * 3, 0.0f), nullptr, 0.258f, 0.03f,
		1.25f, IDS_AUDIO, 1, 0, true);
	SetClickable(tabs[3], true);
	if (!inGame)
	{
		creditsText = create_text("CreditsText", "ButtonText", Vector(x, y + 0.015 - step * 4, 0.0f), nullptr, 0.258f,
			0.03f, 1.25f, IDS_CREDITS, 1, 0, true);
		SetClickable(creditsText, true);
		mainMenuText = create_text("mainMenuText", "ButtonText", Vector(x, y + 0.015 - step * 6, 0.0f), nullptr, 0.258f,
			0.03f, 1.25f, IDS_MAIN_MENU, 1, 0, true);
	}
	else
	{
		mainMenuText = create_text("mainMenuText", "ButtonText", Vector(x, y + 0.015 - step * 6, 0.0f), nullptr, 0.258f,
			0.03f, 1.25f, IDS_RETURN_TO_GAME, 1, 0, true);
	}
	SetClickable(mainMenuText, true);
	mainMenuText->color = colorLightBlue;

	// The options pages' rows: a title (a line naming the option only), the
	// option's name, a check box and its "on" / "off", a slider with its
	// value and its ends' texts, a small button and its text.
	y = 0.195f;
	if (!inGame)
		y = 0.205f;
	read_options(OPTIONS_FILE);
	char name[256];
	for (i = 0; i < OPTION_ROWS; i++)
	{
		float rowY = y - i * 0.035f;
		sprintf(name, "opt_titleText %d", i);
		optTitleTexts[i] = create_text(name, "PageHeader", Vector(-0.03f, rowY, 0.0f), nullptr, 0.215f, 0.03f, 1.43f, 0,
			0, 0, false);
		sprintf(name, "opt_text %d", i);
		optTexts[i] = create_text(name, "SubHeader", Vector(0.0f, rowY, 0.0f), nullptr, 0.215f, 0.03f, 1.0f, 0, 0, 0,
			false);
		SetClickable(optTexts[i], true);
		optTexts[i]->mouseBlink = false;
		sprintf(name, "opt_toggle %d", i);
		optToggles[i] = create_toggle_button(name, "Interface\\NeuroNet\\Inventory\\check.3db",
			"Interface\\NeuroNet\\Inventory\\repairblackbox.3db", "ui_shipview_select", nullptr,
			Vector(0.415f, rowY, 0.0f), nullptr, Vector(0.015f, 0.015f, 0.0f), false, false, false, false, IDS_ENABLED,
			IDS_DISABLED);
		optToggles[i]->handle_message(BUTTON_SET_DRAW_WIRE, 1, 0);
		optToggles[i]->customColor = colorGrey;
		sprintf(name, "opt_toggleText %d", i);
		optToggleTexts[i] = create_text(name, "SubHeader", Vector(0.28f, rowY - 0.003f, 0.0f), nullptr, 0.22f, 0.03f, 0.9f,
			0, 2, 0, false);
		sprintf(name, "opt_scroll %d", i);
		optScrolls[i] = create_scroll(name, Vector(0.19f, y + 0.007f - i * 0.035f, -1.0f), 0.24f, 0.014f, 0, 100, 1,
			true);
		optScrolls[i]->handle_message(SCROLL_SET_RANGE, 0, 100);
		MakeDiscrete(optScrolls[i]);
		sprintf(name, "opt_smallText %d", i);
		optSmallTexts[i] = create_text(name, "HudSmall", Vector(0.133f, rowY, 0.0f), nullptr, 0.11f, 0.02f, 0.8f, 0, 2, 0,
			false);
		sprintf(name, "opt_scrollTextLeft %d", i);
		optScrollTextsLeft[i] = create_text(name, "ToolTip", Vector(0.26f, rowY + 0.017f, 0.0f), nullptr, 0.11f, 0.02f, 0.8f, 0,
			0, 0, false);
		sprintf(name, "opt_scrollTextRight %d", i);
		optScrollTextsRight[i] = create_text(name, "ToolTip", Vector(0.359f, rowY + 0.017f, 0.0f), nullptr, 0.11f, 0.02f, 0.8f,
			0, 2, 0, false);
		sprintf(name, "opt_smallBtn %d", i);
		optSmallButtons[i] = create_button(name, "ui_select_item", Vector(0.32f, rowY, 0.0f), Vector(0.09f, 0.011f, 0.0f),
			false, false, 0, 0, 0);
		optSmallButtons[i]->color = colorGrey;
		optSmallButtons[i]->flush = true;
		sprintf(name, "opt_smallBtnText %d", i);
		optSmallButtonTexts[i] = create_text(name, "ItemName", Vector(0.32f, rowY - 0.003f, 0.0f), nullptr, 0.18f, 0.03f, 0.9f,
			0, 1, 0, false);
	}

	// The rows' scroll bar, at their right (a page with more options than
	// rows; scroll_options shows it).
	firstOption = 0;
	optionsScroll = create_scroll("opt_rows_scroll", Vector(0.445f, y + 0.015f, -1.0f), 0.015f,
		OPTION_ROWS * 0.035f - 0.005f, 0, OPTION_ROWS - 1, OPTION_ROWS, false);
	optionsScroll->hide();

	// The bar, cancel and defaults, the display mode's controls.
	optStaticBar = create_wire_static("opt_static_bar", Vector(0.31f, 0.31f, -1.0f), Vector(0.53f, 0.0295f, 0.0f), false,
		false, 0, WIRE_TOP);
	cancelButton = create_button("opt_cancel_btn", "ui_select_item", Vector(0.301f, -0.295f, 0.0f),
		Vector(0.07f, 0.015f, 0.0f), false, false, 0, 0, 0);
	defaultsButton = create_button("opt_set_defaults_btn", "ui_select_item", Vector(-0.015f, -0.295f, 0.0f),
		Vector(0.07f, 0.015f, 0.0f), false, false, 0, 0, 0);
	cancelButton->color = colorGrey;
	defaultsButton->color = colorGrey;
	cancelText = create_text("opt_cancel_txt", "ItemName", Vector(0.301f, -0.297f, 0.0f), nullptr, 0.27f, 0.03f, 1.0f,
		IDS_CANCEL, 1, 0, false);
	defaultsText = create_text("opt_set_defaults_txt", "ItemName", Vector(-0.015f, -0.297f, 0.0f), nullptr, 0.27f,
		0.03f, 1.0f, IDS_DEFAULT, 1, 0, false);
	UICycle* cycle = create_cycle("video_mode_cycle", Vector(0.415f, 0.219f, -1.0f), 0.012f, 0.025f, 0, 0, 0, false);
	videoMode[0] = cycle;
	videoMode[1] = create_wire_static("video_mode_box", Vector(0.604f, 0.412f, -1.0f), Vector(0.22f, 0.025f, 0.0f),
		false, false, 0, WIRE_ALL_SIDES);
	videoMode[2] = create_wire_static("video_mode_box2", Vector(0.842f, 0.412f, -1.0f), Vector(0.013f, 0.025f, 0.0f),
		false, false, 0, WIRE_ALL_SIDES);
	videoMode[3] = create_text("video_mode_text", "ItemName", Vector(0.301f, 0.202f, 0.0f), nullptr, 0.219f, 0.03f,
		0.9f, 0, 1, 0, false);
	MakeDiscrete(cycle);
	SetClickable(videoMode[3], true);
	set_changed(false);
	hide_page3();
	hide_page2();

	// The key map page: its scroll bar, the groups' buttons and tabs, the
	// thirteen rows (a button for each key, the command, the two keys), the
	// columns' heads and the rows' frames.
	read_key_groups(KEYS_FILE);
	keymapScroll = create_scroll("keymap_scroll", Vector(0.415f, 0.135f, -1.0f), 0.015f, 0.39f, 0,
		static_cast<int>(keyGroups[0].size()), KEY_ROWS, false);
	for (j = 0; j < 3; j++)
	{
		sprintf(name, "IGroup_Btn_Row%d", j);
		groupButtons[j] = create_button(name, "ui_select_item", Vector(j * 0.175 - 0.03, 0.19f, 0.0f),
			Vector(0.07f, 0.015f, 0.0f), false, false, 0, 0, WIRE_ALL_SIDES);
		groupButtons[j]->blinkOver = false;
	}
	groupTexts[0] = create_text("IGroup_Txt_Row1", "ItemName", Vector(-0.028f, 0.1875f, 0.0f), nullptr, 0.125f, 0.0295f,
		0.9f, IDS_SHIP_CONTROLS, 1, 0, false);
	groupTexts[1] = create_text("IGroup_Txt_Row2", "ItemName", Vector(0.148f, 0.1875f, 0.0f), nullptr, 0.125f, 0.0295f,
		0.9f, IDS_USER_INTERFACE, 1, 0, false);
	groupTexts[2] = create_text("IGroup_Txt_Row3", "ItemName", Vector(0.324f, 0.1875f, 0.0f), nullptr, 0.125f, 0.0295f,
		0.9f, IDS_MULTIPLAYER, 1, 0, false);
	for (i = 0; i < 3; i++)
		SetClickable(groupTexts[i], true);
	for (j = 0; j < KEY_ROWS; j++)
	{
		sprintf(name, "IBtn_Row%d", j);
		keyButtons[j] = create_button(name, "ui_select_item", Vector(0.34f, 0.1745 - (j - 1) * 0.059, -1.0f),
			Vector(0.15f, 0.0295f, 0.0f), false, false, 0, 0, WIRE_RIGHT | WIRE_LEFT);
		keyButtons[j]->blinkOver = false;
		sprintf(name, "IBtn_alt_Row%d", j);
		altKeyButtons[j] = create_button(name, "ui_select_item", Vector(0.64f, 0.1745 - (j - 1) * 0.059, -1.0f),
			Vector(0.15f, 0.0295f, 0.0f), false, false, 0, 0, 0);
		altKeyButtons[j]->sides = 0;
		sprintf(name, "ICommand_Row%d", j);
		commandTexts[j] = create_text(name, "ItemName", Vector(-0.014f, 0.128f - (j + 0.5) * 0.0295f, 0.0f), nullptr,
			0.196f, 0.03f, 1.1f, 0, 0, 0, false);
		SetClickable(commandTexts[j], true);
		commandTexts[j]->mouseBlink = false;
		sprintf(name, "IKey_Row%d", j);
		keyTexts[j] = create_text(name, "ItemName", Vector(0.17f, 0.133f - (j + 0.5) * 0.0295f, 0.0f), nullptr,
			0.145f, 0.017f, 1.1f, 0, 1, 0, false);
		sprintf(name, "IKey_alt_Row%d", j);
		altKeyTexts[j] = create_text(name, "ItemName", Vector(0.316f, 0.133f - (j + 0.5) * 0.0295f, 0.0f), nullptr,
			0.145f, 0.017f, 1.1f, 0, 1, 0, false);
		SetClickable(keyTexts[j], true);
		SetClickable(altKeyTexts[j], true);
	}
	keymapColumn1 = create_text("keymap_col1", "ItemName", Vector(0.17f, 0.153f, 0.0f), nullptr, 0.145f, 0.017f, 1.1f,
		IDS_PRIMARY, 1, 0, false);
	keymapColumn2 = create_text("keymap_col2", "ItemName", Vector(0.316f, 0.153f, 0.0f), nullptr, 0.145f, 0.017f, 1.1f,
		IDS_SECONDARY, 1, 0, false);
	for (i = 0; i < OPTION_ROWS; i++)
	{
		sprintf(name, "Istatics_Row%d", i);
		rowFrames[i] = create_wire_static(name, Vector(0.287f, 0.1745 - (i - 1) * 0.059, -1.0f),
			Vector(0.53f, 0.0295f, 0.0f), false, false, 0, WIRE_TOP);
	}
	rowFrames[13]->flush = true;
	fill_key_rows(0);
	hide_page0();

	// The credits: twenty empty paragraphs (it scrolls in from below), then
	// the credits' infocards.
	RichTextWin* credits = create_rich_text("CreditsMessageText", 0.5f, 0.44f, Vector(-0.113f, 0.208f, -1.0f), false);
	creditsMessage = credits;
	credits->clear();
	creditsSpeed = 20.0;
	RenderDisplayList infocards;
	for (i = 0; i < 20; i++)
		credits->append(ParagraphNode());
	for (unsigned int ids = IDS_CREDITS_FIRST; ids <= IDS_CREDITS_LAST; ids++)
		RichText_ReadInfocard(ids, infocards);
	credits->append(infocards);
	if (!inGame)
		HideCredits(*this);

	// The frame asking for a key or about a change (hidden).
	setKeyFrame = create_static("SetKeyFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp",
		Vector(0.0f, 0.0f, -1.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
	setKeyText1 = create_text("SetKeyFrameText1", "ConfirmText", Vector(-0.011f, 0.08f, 0.0f), nullptr, 0.27f, 0.03f,
		1.5f, IDS_PRESS_NEW_KEY_FOR, 1, 0, false);
	setKeyText2 = create_text("SetKeyFrameText2", "ConfirmText", Vector(-0.011f, 0.04f, 0.0f), nullptr, 0.27f, 0.03f,
		1.5f, 0, 1, 0, false);
	setKeyText3 = create_text("SetKeyFrameText3", "ConfirmText", Vector(-0.011f, -0.006f, 0.0f), nullptr, 0.27f, 0.03f,
		1.5f, 0, 1, 0, false);
	setKeyOverwriteButton = create_button("SetKeyOverwriteBtn", "ui_select_item", Vector(-0.112f, -0.07f, 0.0f),
		Vector(0.1f, 0.021f, 0.0f), false, false, 0, 0, 0);
	setKeyCancelButton = create_button("SetKeyCancelBtn", "ui_select_item", Vector(0.112f, -0.07f, 0.0f),
		Vector(0.1f, 0.021f, 0.0f), false, false, 0, 0, 0);
	setKeyCancelButton->flush = true;
	setKeyOverwriteText = create_text("keymap_keyBtnText1", "ButtonText", Vector(-0.112f, -0.07f, 0.0f), nullptr, 0.27f, 0.03f,
		1.5f, IDS_CONTINUE, 1, 0, false);
	setKeyCancelText = create_text("keymap_keyBtnText2", "ButtonText", Vector(0.112f, -0.07f, 0.0f), nullptr, 0.27f, 0.03f,
		1.5f, IDS_CANCEL, 1, 0, false);
	HidePrompt(*this);

	hide_rows(false);
	hide_rows(true);
	hide_page1();
	if (inGame)
		show_page1();
	set_offset(Vector(0.0f, 0.0f, -1.0f));
	move_to(transform.translation);
	zOrder = 100;
	layer = 6;
	settingUp = false;
	if (!WinControl::setup(parent, menu))
	{
		closed = true;
		return false;
	}
	return true;
}

void NN_Preferences::update()
{
	WinControl::update();
	double delta = Timing_GetDelta();

	// Out of the game the tabs' buttons (left) and texts (right) slide in from
	// the left one after another, the model with them; accepted, they slide
	// out the other way and the window closes.
	Win3D* left[6] = { interfaceButton, keymapButton, videoButton, audioButton, creditsButton, mainMenuButton };
	Win3D* right[6] = { tabs[1], tabs[0], tabs[2], tabs[3], creditsText, mainMenuText };
	auto slideTabs = [&]()
	{
		for (int i = 0; i < 6; i++)
		{
			double x = (6 - i) * 0.1 + slide;
			if (x > 0.0)
			{
				left[i]->move_to(Vector(0.0f, 0.0f, 0.0f));
				right[i]->move_to(Vector(0.0f, 0.0f, 0.0f));
			}
			else
			{
				left[i]->move_to(Vector(x, 0.0f, 0.0f));
				right[i]->move_to(Vector(x, 0.0f, 0.0f));
			}
		}
	};
	if (delta > 0.2)
		delta = 0.2;
	if (slide < 1.0 && !inGame && !slidingOut)
	{
		slide += delta * 1.5;
		slideTabs();
		if (slide > 0.0)
		{
			// In: the interface page chosen and shown at once.
			show_page1();
			show_page1();
			pageChosen = false;
			box->move_to(Vector(0.0f, 0.0f, 0.0f));
			slide = 1.0;
		}
		else
			box->move_to(Vector(slide * -1.2, 0.0f, 0.0f));
		if (slide > -0.8 && slide < -0.1)
			InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
	}
	else if (slidingOut && !inGame)
	{
		if (delta > 0.03)
			delta = 0.03;
		slide -= delta * 1.5;
		slideTabs();
		if (slide + 0.6 > 0.0)
			InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		if (slide < -1.0)
		{
			for (int i = 0; i < 6; i++)
			{
				left[i]->hide();
				right[i]->hide();
			}
			closed = true;
			neuroNetDialogOpen = false;
			return;
		}
		box->move_to(Vector(slide * -1.2, 0.0f, 0.0f));
	}

	// A page chosen: out of the game the model turns over and the page is
	// shown half way; in the game at once.
	if (!inGame)
	{
		if (pageChosen)
		{
			if (delta > 0.03)
				delta = 0.03;
			turn += delta * turnSpeed;
			if (turn >= 180.0)
			{
				turn = 0.0;
				ShowChosenPage(*this);
				turnedOver = !turnedOver;
				pageChosen = false;
			}
			Matrix orientation = RotateMatrix(Vector(turnedOver ? turn + 180.0 : turn, 0.0f, 0.0f));
			DALib::Engine->set_orientation(box->object.get_instance(), orientation);
			DALib::Engine->update_instance(box->object.get_instance(), 0, 0);
		}
	}
	else
	{
		ShowChosenPage(*this);
		pageChosen = false;
	}

	// The credits scroll.
	if (page == PAGE_CREDITS && !pageChosen)
	{
		creditsScroll += delta * creditsSpeed;
		creditsMessage->set_scroll(0, static_cast<int>(creditsScroll));
	}

	// A display change waiting to be confirmed: the seconds left, cancelled
	// at 0.
	if (confirmingDisplay)
	{
		confirmTime -= delta;
		if (confirmTime <= 0.0)
		{
			cancel();
			return;
		}
		wchar_t text[32];
		swprintf(text, 32, L"%1.0f", confirmTime);
		SetText(setKeyText3, text);
	}
}

void NN_Preferences::draw()
{
	NeuroNet_FlushControls();
	for (Win3D* window = child; window != nullptr; window = window->next)
	{
		if (window->visible)
		{
			// The prompt's frame covers the controls: theirs flushed first.
			if (window->as_control() == setKeyFrame)
				NeuroNet_FlushControls();
			window->draw();
		}
	}
}

void NN_Preferences::hide_rows(bool hide)
{
	if (page == PAGE_KEYS)
	{
		for (int i = 0; i < KEY_ROWS; i++)
		{
			if (hide)
			{
				keyButtons[i]->hide();
				altKeyButtons[i]->hide();
				SetClickable(keyTexts[i], false);
				SetClickable(altKeyTexts[i], false);
				commandTexts[i]->hide();
				keyTexts[i]->hide();
				altKeyTexts[i]->hide();
				rowFrames[i]->hide();
			}
			else
			{
				keyButtons[i]->show();
				altKeyButtons[i]->show();
				commandTexts[i]->show();
				keyTexts[i]->show();
				altKeyTexts[i]->show();
				rowFrames[i]->show();
				SetClickable(keyTexts[i], true);
				SetClickable(altKeyTexts[i], true);
			}
		}
		if (!hide)
		{
			keymapScroll->show();
			rowFrames[13]->show();
			return;
		}
		keymapScroll->hide();
		rowFrames[13]->hide();
	}
	else if (page == PAGE_INTERFACE || page == PAGE_AUDIO || page == PAGE_VIDEO)
	{
		for (int i = 0; i < OPTION_ROWS; i++)
		{
			if (hide)
			{
				optToggles[i]->hide();
				optScrolls[i]->hide();
				optSmallButtons[i]->hide();
				optSmallButtonTexts[i]->hide();
				SetClickable(optTexts[i], false);
			}
			else
				SetClickable(optTexts[i], true);
		}
		if (!hide)
		{
			scroll_options(firstOption);
			return;
		}
		optionsScroll->hide();
	}
	if (hide)
		creditsMessage->hide();
}

void NN_Preferences::show_prompt()
{
	SetTextResource(setKeyOverwriteText, IDS_CONTINUE);
	SetTextResource(setKeyCancelText, IDS_CANCEL);
	setKeyFrame->show();
	hide_rows(true);
	setKeyOverwriteButton->show();
	setKeyCancelButton->show();
	setKeyOverwriteText->show();
	setKeyCancelText->show();
	setKeyText1->show();
	if (confirmingDisplay || awaitingKey)
	{
		setKeyText2->show();
		setKeyText3->show();
	}
}

int NN_Preferences::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	// The mouse on a row: its tool tip (a key: how to change it).
	if (message == TEXT_MOUSE_OVER || message == WIN_MOUSE_OVER)
	{
		if (page != PAGE_KEYS)
		{
			if (page == PAGE_INTERFACE && (IsControl(arg1, videoMode[0]) || IsControl(arg1, videoMode[3])))
			{
				for (int i = 0; i < OPTION_ROWS; i++)
				{
					if (interfaceOptions[i].ids == IDS_OPTION_RESOLUTION)
						show_row_tip(i);
				}
			}
			else
			{
				for (int i = 0; i < OPTION_ROWS; i++)
				{
					if (IsControl(arg1, optTexts[i]) || IsControl(arg1, optToggles[i]) ||
						IsControl(arg1, optToggleTexts[i]) || IsControl(arg1, optScrolls[i]) ||
						IsControl(arg1, optSmallTexts[i]) || IsControl(arg1, optSmallButtons[i]) ||
						IsControl(arg1, optSmallButtonTexts[i]))
						show_row_tip(i);
				}
			}
		}
		else
		{
			for (int i = 0; i < KEY_ROWS; i++)
			{
				if (IsControl(arg1, keyTexts[i]) || IsControl(arg1, altKeyTexts[i]))
					Rollover_ShowAt(IDS_KEY_ASSIGNMENT_TIP, 0.0f, 0.2f);
				else if (IsControl(arg1, commandTexts[i]))
					show_row_tip(i);
			}
		}
	}
	// No other tool tips while the window slides out.
	if (message == WIN_HANDLES_TOOLTIP && slide < 0.0)
		return 1;
	if (pageChosen)
		return 0;

	if (questionShown)
	{
		// The question about the page's changes: keep them (the key map
		// saved, or the display mode kept and the values read back) or cancel.
		if (message == WIN_CLICKED)
		{
			if (IsControl(arg1, setKeyOverwriteButton))
			{
				if (page == PAGE_KEYS)
					KeyMap_SaveUser(KeyMap_GetUserPath());
				else
				{
					if (confirmingDisplay)
					{
						confirmingDisplay = false;
						displayWidth = chosenWidth;
						displayDeep = chosenDeep;
						layout_rows(IDS_OPTION_RESOLUTION);
					}
					read_row_values();
				}
				set_changed(false);
				show_question(false);
				HideShownPage(*this);
				if (!pageChanged)
					press_button();
				PerfOptions::Save(PERF_OPTIONS_FILE);
				return 1;
			}
			if (IsControl(arg1, setKeyCancelButton))
			{
				cancel();
				return 1;
			}
		}
	}
	else if (confirmingDisplay)
	{
		// A display change to confirm: kept or set back.
		if (message == WIN_CLICKED)
		{
			if (IsControl(arg1, setKeyOverwriteButton))
			{
				confirmingDisplay = false;
				HidePrompt(*this);
				hide_rows(false);
				for (int i = 0; i < OPTION_ROWS; i++)
					SetClickable(optTexts[i], true);
				displayWidth = chosenWidth;
				displayDeep = chosenDeep;
				layout_rows(IDS_OPTION_RESOLUTION);
				update_changed(-1, -1.0f);
				return 1;
			}
			if (IsControl(arg1, setKeyCancelButton))
			{
				set_resolution(displayWidth, displayDeep);
				confirmingDisplay = false;
				HidePrompt(*this);
				hide_rows(false);
				for (int i = 0; i < OPTION_ROWS; i++)
					SetClickable(optTexts[i], true);
				chosenWidth = displayWidth;
				chosenDeep = displayDeep;
				layout_rows(IDS_OPTION_RESOLUTION);
				update_changed(-1, -1.0f);
				return 1;
			}
		}
	}
	else if (awaitingKey)
	{
		// A key awaited. The first button: the key another command has taken
		// from it (the question), or (no question) the row's key cleared; the
		// second: the wait cancelled.
		if (message == WIN_CLICKED)
		{
			if (IsControl(arg1, setKeyOverwriteButton))
			{
				const KeyBinding& old = awaitingAltKey ? awaitedKey.second : awaitedKey.first;
				if (keyFound)
				{
					std::vector<PreferenceKey> others = get_group_keys(foundGroup);
					const PreferenceKey& other = others[foundRow];
					const KeyBinding& taken = foundAltKey ? other.second : other.first;
					KeyMap_SetKey(awaitedKey.id, taken.key, taken.modifiers, old.key, old.modifiers);
					KeyMap_SetKey(foundCommand, 0, 0, taken.key, taken.modifiers);
					EndKeyWait(*this);
					set_changed(true);
					read_key_groups(KEYS_FILE);
					fill_key_rows(GetScrollPos(keymapScroll));
					keyFound = false;
					return 1;
				}
				KeyMap_SetKey(awaitedKey.id, 0, 0, old.key, old.modifiers);
				set_changed(true);
				read_key_groups(KEYS_FILE);
				fill_key_rows(GetScrollPos(keymapScroll));
				EndKeyWait(*this);
				return 1;
			}
			if (IsControl(arg1, setKeyCancelButton))
			{
				EndKeyWait(*this);
				return 1;
			}
		}
	}
	else
	{
		switch (message)
		{
		case WIN_CLICKED:
			switch (page)
			{
			case PAGE_KEYS:
				{
					for (int g = 0; g < 3; g++)
					{
						if (IsControl(arg1, groupButtons[g]))
							choose_key_group(g);
					}
					const char* user = KeyMap_GetUserPath();
					const char* standard = KeyMap_GetDefaultPath();
					if (IsControl(arg1, defaultsButton))
					{
						KeyMap_LoadUser(standard);
						set_changed(true);
						read_key_groups(KEYS_FILE);
						fill_key_rows(GetScrollPos(keymapScroll));
					}
					else if (IsControl(arg1, cancelButton))
					{
						if (KeyMap_LoadUser(user) == 0)
							KeyMap_LoadUser(standard);
						set_changed(false);
						read_key_groups(KEYS_FILE);
						fill_key_rows(GetScrollPos(keymapScroll));
					}
					else
					{
						for (int i = 0; i < KEY_ROWS; i++)
						{
							if (IsControl(arg1, keyButtons[i]))
								await_key(GetScrollPos(keymapScroll) + i, false);
							else if (IsControl(arg1, altKeyButtons[i]))
								await_key(GetScrollPos(keymapScroll) + i, true);
						}
					}
				}
				break;
			case PAGE_INTERFACE:
			case PAGE_AUDIO:
			case PAGE_VIDEO:
				{
					const std::vector<PreferenceOption>& options = page == PAGE_INTERFACE ? interfaceOptions :
						page == PAGE_AUDIO ? audioOptions : videoOptions;
					if (IsControl(arg1, cancelButton))
					{
						restore_row_values(true);
						set_changed(false);
					}
					else if (IsControl(arg1, defaultsButton))
					{
						// The page's options' defaults, the graphics detail's.
						for (size_t i = 0; i < options.size(); i++)
						{
							PreferenceOption option = options[i];
							if (option.single || option.percent == -1)
								continue;
							if (option.slider)
								set_slider_option(option.ids, option.percent, -1);
							else
								set_check_option(option.ids, option.percent, -1);
						}
						PerfOptions::CallbackClass* detail = PerfOptions::FindCallback("default_graphics");
						set_slider_option(IDS_OPTION_GRAPHICS_DETAIL, static_cast<int>(detail->applied * 100.0f), -1);
						if (page == PAGE_INTERFACE)
						{
							// The default display mode: 1024 x 768 x 32 with
							// hardware geometry, else 800 x 600 (32 bits when
							// ability 3's top twelve bits are above 16).
							U32 geometry = 0;
							DALib::Pipeline->query_device_ability(RP_A_DEVICE_GEOMETRY, &geometry);
							U32 ability = 0;
							DALib::Pipeline->query_device_ability(RP_A_ABILITY3, &ability);
							ability >>= 20;
							layout_rows(-1);
							unsigned int width;
							int depth;
							if (geometry)
							{
								width = 1024;
								depth = 32;
							}
							else
							{
								width = 800;
								depth = ability > 16 ? 32 : 16;
							}
							chosenWidth = width;
							int position = -1;
							for (int j = 0; j < 10; j++)
							{
								if (available[j] && resolutions[j].width == width && resolutions[j].depth == depth)
								{
									position = offeredIndex[j];
									break;
								}
							}
							if (position == -1)
								position = 0;
							int row = FindInterfaceRow(*this, IDS_OPTION_RESOLUTION);
							if (row >= 0)
							{
								videoMode[0]->handle_message(SCROLL_SET_RANGE, 0, offered - 1);
								videoMode[0]->handle_message(SCROLL_SET_POS, position, 0);
								set_slider_option(IDS_OPTION_RESOLUTION, position, row);
							}
						}
						else
							layout_rows(-1);
						update_changed(-1, -1.0f);
					}
					else
					{
						for (int i = 0; i < OPTION_ROWS; i++)
						{
							if (IsControl(arg1, optToggles[i]))
								set_check_option(GetPageOption(*this, i).ids, GetToggleState(optToggles[i]), i);
							else if (page == PAGE_INTERFACE && IsControl(arg1, optSmallButtons[i]))
								set_check_option(GetPageOption(*this, i).ids, 0, i);
						}
					}
				}
				break;
			case PAGE_CREDITS:
				// The credits' defaults button starts them again.
				if (IsControl(arg1, defaultsButton))
					creditsScroll = 0.0;
				break;
			}

			// The tabs.
			if (IsControl(arg1, keymapButton))
				Press(*this, PAGE_KEYS);
			else if (IsControl(arg1, interfaceButton))
				Press(*this, PAGE_INTERFACE);
			else if (IsControl(arg1, audioButton))
				Press(*this, PAGE_AUDIO);
			else if (IsControl(arg1, videoButton))
				Press(*this, PAGE_VIDEO);
			else if (IsControl(arg1, creditsButton))
				Press(*this, PAGE_CREDITS);
			if (IsControl(arg1, closeButton) || IsControl(arg1, mainMenuButton))
				Press(*this, BUTTON_ACCEPT);
			break;

		case WIN_RELEASED_OUTSIDE:
			// A volume's slider let go: its test sound stopped.
			if (page == PAGE_AUDIO)
			{
				for (int i = 0; i < OPTION_ROWS; i++)
				{
					if (IsControl(arg1, optScrolls[i]))
					{
						const int ids = GetPageOption(*this, i).ids;
						if (ids == IDS_OPTION_VOICE_VOLUME)
							InterfaceSound_Stop(INTERFACE_SOUND_VOICE_TEST);
						if (ids == IDS_OPTION_SFX_VOLUME)
							InterfaceSound_Stop(INTERFACE_SOUND_EFFECTS_TEST);
						if (ids == IDS_OPTION_MUSIC_VOLUME)
							InterfaceSound_Stop(INTERFACE_SOUND_MUSIC_TEST);
					}
				}
			}
			break;

		case SCROLL_CHANGED:
			if (IsControl(arg1, optionsScroll))
			{
				if (static_cast<int>(arg2) != firstOption)
					scroll_options(static_cast<int>(arg2));
				break;
			}
			switch (page)
			{
			case PAGE_KEYS:
				if (IsControl(arg1, keymapScroll))
					fill_key_rows(static_cast<int>(arg2));
				break;
			case PAGE_INTERFACE:
				for (int i = 0; i < OPTION_ROWS; i++)
				{
					if (IsControl(arg1, optScrolls[i]))
						set_slider_option(GetPageOption(*this, i).ids, static_cast<int>(arg2), i);
				}
				if (IsControl(arg1, videoMode[0]))
					set_slider_option(IDS_OPTION_RESOLUTION, static_cast<int>(arg2), FindInterfaceRow(*this, IDS_OPTION_RESOLUTION));
				break;
			case PAGE_AUDIO:
				for (int i = 0; i < OPTION_ROWS; i++)
				{
					if (IsControl(arg1, optScrolls[i]))
						set_slider_option(GetPageOption(*this, i).ids, static_cast<int>(arg2), i);
				}
				break;
			case PAGE_VIDEO:
				for (int i = 0; i < OPTION_ROWS; i++)
				{
					if (IsControl(arg1, optScrolls[i]))
						set_slider_option(GetPageOption(*this, i).ids, static_cast<int>(arg2), i);
				}
				break;
			}
			break;
		}
	}
	return 0;
}

bool NN_Preferences::take_key(int key, int modifiers)
{
	// Keys no command can have.
	static const int reserved[] = { VK_SHIFT, VK_CONTROL, VK_MENU, VK_ESCAPE, VK_F1, KEY_BUTTON0, VK_LWIN, VK_RWIN };
	for (int r : reserved)
	{
		if (key == r)
			return false;
	}

	// The first command (of every group) that has the key.
	foundRow = -1;
	foundAltKey = false;
	for (int g = 0; g < 4 && foundRow == -1; g++)
	{
		std::vector<PreferenceKey> keys = get_group_keys(g);
		for (size_t j = 0; j < keys.size() && foundRow == -1; j++)
		{
			if (key == keys[j].first.key && keys[j].first.modifiers == modifiers)
			{
				foundRow = static_cast<int>(j);
				foundGroup = g;
				foundCommand = keys[j].id;
				foundAltKey = false;
				keyFound = true;
			}
			else if (key == keys[j].second.key && keys[j].second.modifiers == modifiers)
			{
				foundRow = static_cast<int>(j);
				foundGroup = g;
				foundCommand = keys[j].id;
				foundAltKey = true;
				keyFound = true;
			}
		}
	}

	if (foundRow < 0)
	{
		// Free: set for the row awaited.
		const KeyBinding& old = awaitingAltKey ? awaitedKey.second : awaitedKey.first;
		KeyMap_SetKey(awaitedKey.id, key, modifiers, old.key, old.modifiers);
		set_changed(true);
		read_key_groups(KEYS_FILE);
		fill_key_rows(GetScrollPos(keymapScroll));
		EndKeyWait(*this);
		return true;
	}

	// Taken: asked whether to take it from the command that has it. (As
	// shipped the frames' loop also hid one frame past the fourteen: the first
	// row's button again.)
	for (int i = 0; i < KEY_ROWS; i++)
	{
		keyButtons[i]->hide();
		altKeyButtons[i]->hide();
		rowFrames[i]->hide();
	}
	wchar_t name[256];
	name[0] = 0;
	PreferenceKey other = get_group_keys(foundGroup)[foundRow];
	KeyMap_GetKeyName(foundAltKey ? &other.second : &other.first, name, 256);
	setKeyText1->set_text(name);
	SetTextResource(setKeyText2, IDS_ALREADY_MAPPED_TO);
	SetTextResource(setKeyText3, other.ids);
	SetTextResource(setKeyOverwriteText, IDS_CONTINUE);
	show_prompt();
	return true;
}

bool NN_Preferences::handle_command(int message, MsgArg arg1, MsgArg arg2)
{
	return false;
}

bool NN_Preferences::on_mouse_button(const WinEvent* event)
{
	if (awaitingKey)
	{
		// The left button is the one that clicked the key; a mouse button
		// pressed is the key awaited.
		if (event->key == KEY_BUTTON0)
			return true;
		if (event->type != WINEVENT_PRESSED || take_key(event->key, 0))
			return true;
	}
	return false;
}

bool NN_Preferences::on_key(int key, const WinKey& state)
{
	if (awaitingKey)
	{
		if (!state.down)
			return false;
		int held = KeyMap_GetModifiers();
		if (key == VK_F4)
		{
			if (held == KEYMOD_ALT)
				return false;
		}
		else if (key == VK_PRINT)
			return false;
		else if (key == VK_ESCAPE)
		{
			EndKeyWait(*this);
			return true;
		}
		int modifiers = 0;
		if (GetKeyState(VK_SHIFT) & 0x8000)
			modifiers = KEYMOD_SHIFT;
		else if (GetKeyState(VK_CONTROL) & 0x8000)
			modifiers = KEYMOD_CONTROL;
		else if (GetKeyState(VK_MENU) & 0x8000)
			modifiers = KEYMOD_ALT;
		take_key(key, modifiers);
		return true;
	}

	// Escape: the question cancelled, else the window closed.
	if (!state.down || key != VK_ESCAPE)
		return false;
	if (questionShown)
	{
		cancel();
		return true;
	}
	Press(*this, BUTTON_CLOSE);
	StopTestSounds();
	return true;
}

std::vector<PreferenceKey> NN_Preferences::get_group_keys(int group)
{
	if (group >= 0 && group < 3)
		return keyGroups[group];
	return std::vector<PreferenceKey>();
}

std::vector<PreferenceKey> NN_Preferences::get_shown_group_keys()
{
	return get_group_keys(group);
}

void NN_Preferences::choose_key_group(int index)
{
	group = index;
	size_t count = get_shown_group_keys().size();
	keymapScroll->handle_message(SCROLL_SET_POS, 0, 0);
	keymapScroll->handle_message(SCROLL_SET_RANGE, 0, static_cast<unsigned int>(count - 1));
	for (int i = 0; i < KEY_ROWS; i++)
	{
		if (static_cast<size_t>(i) < count)
		{
			keyButtons[i]->enabled = true;
			altKeyButtons[i]->enabled = true;
			commandTexts[i]->show();
			keyTexts[i]->show();
			altKeyTexts[i]->show();
		}
		else
		{
			keyButtons[i]->enabled = false;
			altKeyButtons[i]->enabled = false;
			commandTexts[i]->hide();
			keyTexts[i]->hide();
			altKeyTexts[i]->hide();
		}
	}
	fill_key_rows(0);
	if (count <= KEY_ROWS)
		keymapScroll->hide();
	else
		keymapScroll->show();
	for (int j = 0; j < 3; j++)
	{
		if (j != index)
			groupTexts[j]->color = colorLightBlue;
	}
	groupTexts[index]->color = colorYellow;
}

void NN_Preferences::show_page0()
{
	if (page == PAGE_KEYS && !pageChosen)
		return;
	if (!pageChosen)
	{
		page = PAGE_KEYS;
		pageChosen = true;
		tabs[0]->color = colorYellow;
		return;
	}
	choose_key_group(0);
	int i;
	for (i = 0; i < KEY_ROWS; i++)
	{
		commandTexts[i]->show();
		keyTexts[i]->show();
		keyButtons[i]->show();
		altKeyTexts[i]->show();
		altKeyButtons[i]->show();
	}
	for (i = 0; i < OPTION_ROWS; i++)
		rowFrames[i]->show();
	for (i = 0; i < 3; i++)
	{
		groupTexts[i]->show();
		groupButtons[i]->show();
	}
	keymapColumn1->show();
	keymapColumn2->show();
	cancelButton->show();
	cancelText->show();
	defaultsButton->show();
	defaultsText->show();
	screenTitle->show();
	SetTextResource(screenTitle, IDS_CONTROL_OPTIONS);
	hide_rows(false);
	creditsMessage->hide();
}

void NN_Preferences::show_page1()
{
	if (page == PAGE_INTERFACE && !pageChosen)
		return;
	if (!pageChosen)
	{
		page = PAGE_INTERFACE;
		pageChosen = true;
		tabs[1]->color = colorYellow;
		return;
	}
	scroll_options(0);
	read_row_values();
	set_changed(false);
	cancelButton->show();
	cancelText->show();
	defaultsButton->show();
	defaultsText->show();
	screenTitle->show();
	SetTextResource(screenTitle, IDS_GENERAL_OPTIONS);
	hide_rows(false);
	find_resolutions();
}

void NN_Preferences::show_page2()
{
	if (page == PAGE_VIDEO && !pageChosen)
		return;
	if (!pageChosen)
	{
		page = PAGE_VIDEO;
		pageChosen = true;
		tabs[2]->color = colorYellow;
		return;
	}
	scroll_options(0);
	read_row_values();
	set_changed(false);
	cancelButton->show();
	cancelText->show();
	defaultsButton->show();
	defaultsText->show();
	screenTitle->show();
	optStaticBar->show();
	SetTextResource(screenTitle, IDS_PERFORMANCE_OPTIONS);
	hide_rows(false);
}

void NN_Preferences::show_page3()
{
	if (page == PAGE_AUDIO && !pageChosen)
		return;
	if (!pageChosen)
	{
		page = PAGE_AUDIO;
		pageChosen = true;
		tabs[3]->color = colorYellow;
		return;
	}
	scroll_options(0);
	read_row_values();
	set_changed(false);
	cancelButton->show();
	cancelText->show();
	defaultsButton->show();
	defaultsText->show();
	screenTitle->show();
	SetTextResource(screenTitle, IDS_AUDIO_OPTIONS);
	hide_rows(false);
}

void NN_Preferences::show_page4()
{
	if (page == PAGE_CREDITS && !pageChosen)
		return;
	if (!pageChosen)
	{
		page = PAGE_CREDITS;
		pageChosen = true;
		creditsText->color = colorYellow;
		return;
	}
	// The defaults button starts the credits again.
	SetTextResource(defaultsText, IDS_REPLAY);
	creditsScroll = 0.0;
	creditsMessage->show();
	defaultsButton->show();
	defaultsText->show();
	screenTitle->show();
	SetTextResource(screenTitle, IDS_CREDITS);
	hide_rows(false);
}

void NN_Preferences::hide_page0()
{
	if (pageChanged)
	{
		show_question(true);
		return;
	}
	int i;
	for (i = 0; i < KEY_ROWS; i++)
	{
		commandTexts[i]->hide();
		keyTexts[i]->hide();
		altKeyTexts[i]->hide();
		keyButtons[i]->hide();
		altKeyButtons[i]->hide();
	}
	for (i = 0; i < OPTION_ROWS; i++)
		rowFrames[i]->hide();
	for (i = 0; i < 3; i++)
	{
		groupTexts[i]->hide();
		groupButtons[i]->hide();
	}
	keymapColumn1->hide();
	keymapColumn2->hide();
	keymapScroll->hide();
	cancelButton->hide();
	cancelText->hide();
	defaultsButton->hide();
	defaultsText->hide();
	screenTitle->hide();
	tabs[0]->color = colorLightBlue;
}

void NN_Preferences::hide_page1()
{
	if (pageChanged)
	{
		show_question(true);
		return;
	}
	for (int i = 0; i < OPTION_ROWS; i++)
	{
		optTitleTexts[i]->hide();
		optTexts[i]->hide();
		optToggles[i]->hide();
		optScrolls[i]->hide();
		optSmallTexts[i]->hide();
		optScrollTextsLeft[i]->hide();
		optScrollTextsRight[i]->hide();
		optSmallButtons[i]->hide();
		optSmallButtonTexts[i]->hide();
		optToggleTexts[i]->hide();
		optToggles[i]->enabled = true;
	}
	videoMode[0]->hide();
	videoMode[1]->hide();
	videoMode[2]->hide();
	videoMode[3]->hide();
	optionsScroll->hide();
	screenTitle->hide();
	cancelButton->hide();
	cancelText->hide();
	defaultsButton->hide();
	defaultsText->hide();
	tabs[1]->color = colorLightBlue;
}

void NN_Preferences::hide_page2()
{
	if (pageChanged)
	{
		show_question(true);
		return;
	}
	for (int i = 0; i < OPTION_ROWS; i++)
	{
		optTitleTexts[i]->hide();
		optTexts[i]->hide();
		optToggles[i]->hide();
		optScrolls[i]->hide();
		optSmallTexts[i]->hide();
		optScrollTextsLeft[i]->hide();
		optScrollTextsRight[i]->hide();
		optSmallButtons[i]->hide();
		optSmallButtonTexts[i]->hide();
		optToggleTexts[i]->hide();
	}
	optionsScroll->hide();
	screenTitle->hide();
	cancelButton->hide();
	cancelText->hide();
	defaultsButton->hide();
	defaultsText->hide();
	optStaticBar->hide();
	tabs[2]->color = colorLightBlue;
}

void NN_Preferences::hide_page3()
{
	if (pageChanged)
	{
		show_question(true);
		return;
	}
	for (int i = 0; i < OPTION_ROWS; i++)
	{
		optTitleTexts[i]->hide();
		optTexts[i]->hide();
		optToggles[i]->hide();
		optScrolls[i]->hide();
		optSmallTexts[i]->hide();
		optScrollTextsLeft[i]->hide();
		optScrollTextsRight[i]->hide();
		optSmallButtons[i]->hide();
		optSmallButtonTexts[i]->hide();
		optToggleTexts[i]->hide();
	}
	optionsScroll->hide();
	screenTitle->hide();
	cancelButton->hide();
	cancelText->hide();
	defaultsButton->hide();
	defaultsText->hide();
	tabs[3]->color = colorLightBlue;
}

void NN_Preferences::press_button()
{
	if (button != BUTTON_ACCEPT && button != BUTTON_CLOSE)
	{
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WINDOW_OPEN);
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_EXPAND);
	}
	switch (button)
	{
	case PAGE_KEYS:
		show_page0();
		return;
	case PAGE_INTERFACE:
		show_page1();
		return;
	case PAGE_VIDEO:
		show_page2();
		return;
	case PAGE_AUDIO:
		show_page3();
		return;
	case PAGE_CREDITS:
		show_page4();
		return;
	case BUTTON_ACCEPT:
		if (!inGame)
		{
			// Out of the game the window slides out (update closes it).
			slidingOut = true;
			slide = 0.0;
			keymapButton->enabled = false;
			interfaceButton->enabled = false;
			videoButton->enabled = false;
			audioButton->enabled = false;
			mainMenuButton->enabled = false;
			HideShownPage(*this);
			PerfOptions::Save(PERF_OPTIONS_FILE);
			return;
		}
		closed = true;
		Pause_Resume(mouseShown);
		neuroNetDialogOpen = false;
		PerfOptions::Save(PERF_OPTIONS_FILE);
		Win3D_Destroy(this);
		return;
	case BUTTON_CLOSE:
		closed = true;
		neuroNetDialogOpen = false;
		if (inGame)
		{
			Pause_Resume(mouseShown);
			PerfOptions::Save(PERF_OPTIONS_FILE);
			Win3D_Destroy(this);
		}
		return;
	}
}

bool NN_Preferences::find_display_mode(DisplayMode* mode, unsigned int width, unsigned int height, int bits)
{
	// The first of the device's modes of the size (0: any) that is not
	// palettized, has the bits per pixel (bits <= 0: the mode's colour depth)
	// and an aspect of 4:3. (RP9 writes the 0x14-byte RPDISPLAYMODEINFO; the
	// shipped exe passed a larger record of its own but read only these
	// fields.)
	mode->width = 0;
	mode->height = 0;
	U32 count = 0;
	DALib::Pipeline->get_num_display_modes(&count);
	for (U32 i = 0; i < count; i++)
	{
		RPDISPLAYMODEINFO info;
		if (DALib::Pipeline->get_display_mode(&info, i) != GR_OK || info.render_pf == PF_NEW_P8)
			continue;
		if (width && width != info.width)
			continue;
		if (height && height != info.height)
			continue;
		U32 formatBits = pf_to_pixel_format(info.render_pf)->bits;
		if (bits > 0)
		{
			if (static_cast<U32>(bits) != formatBits)
				continue;
		}
		else if (static_cast<U32>(mode->color_bpp) != formatBits)
			continue;
		if (info.width * 3 == info.height * 4)
		{
			mode->width = info.width;
			mode->height = info.height;
			break;
		}
	}
	return mode->width > 0 && mode->height > 0;
}

void NN_Preferences::read_key_groups(const char* file)
{
	for (std::vector<PreferenceKey>& keys : keyGroups)
		keys.clear();
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Could not open %s", __FILE__, __LINE__, file);
		return;
	}
	// (As shipped a [Key] before the first [Group] used the group
	// uninitialised; -1 adds no row.)
	int group = -1;
	while (ini.read_header())
	{
		if (ini.is_header("Group"))
		{
			group = -1;
			while (ini.read_value())
			{
				if (ini.is_value("group_num"))
					group = ini.get_value_int(0);
				else if (ini.is_value("name") && group >= 0 && group < 3)
					groupNames[group] = ini.get_value_int(0);
			}
			if (group == 1)
			{
				// The second group starts with a header row: no command, no key.
				PreferenceKey key = {};
				key.first.id = 0;
				key.first.key = -1;
				key.first.modifiers = 0;
				key.id = 0;
				key.kind = 1;
				key.ids = IDS_SELECT_MOVE;
				key.info = IDS_SELECT_MOVE_INFO;
				key.changeable = false;
				keyGroups[1].push_back(key);
			}
		}
		if (ini.is_header("Key"))
		{
			int id = -1;
			while (ini.read_value())
			{
				if (ini.is_value("id"))
				{
					// A command's nickname, or -1: none.
					const char* name = ini.get_value_string();
					if (atoi(name) != -1)
					{
						KeyCmd* cmd = KeyMap_FindCmd(name);
						if (cmd)
							id = cmd->id;
					}
					else
						id = -1;
				}
			}
			add_key_row(id, group);
		}
	}
	ini.close();
}

void NN_Preferences::add_key_row(int id, int group)
{
	if (group < 0 || group > 3)
		return;
	PreferenceKey key = {};
	int name = -1;
	int info = -1;
	key.changeable = true;
	if (id >= 0)
	{
		if (KeyMap_GetKey(id, &key.first))
			key.kind = KeyMap_GetAltKey(id, &key.second) ? 2 : 1;
		else
			key.kind = 3;
		KeyCmd* cmd = KeyMap_FindCmd(id);
		if (cmd)
		{
			if (cmd->ids_name)
			{
				name = cmd->ids_name;
				// The pause key cannot be changed.
				if (id == USER_PAUSE)
					key.changeable = false;
			}
			if (cmd->ids_info)
				info = cmd->ids_info;
		}
		key.id = id;
	}
	else
	{
		key.kind = 0;
		key.id = 0;
	}
	key.ids = name;
	key.info = info;
	// (Group 3 is accepted but has no list.)
	if (group < 3)
		keyGroups[group].push_back(key);
}

void NN_Preferences::fill_key_rows(int first)
{
	std::vector<PreferenceKey> keys = get_shown_group_keys();
	// As shipped the test is unsigned: with fewer than thirteen keys it never
	// returns.
	if (static_cast<unsigned int>(first) > keys.size() - KEY_ROWS)
		return;
	wchar_t name[256];
	name[0] = 0;
	for (int i = 0; i < KEY_ROWS; i++)
	{
		if (static_cast<unsigned int>(first + i) >= keys.size())
			continue;
		PreferenceKey& key = keys[first + i];
		TextControl* firstText = keyTexts[i];
		TextControl* secondText = altKeyTexts[i];
		commandTexts[i]->color = colorLightBlue;
		keyButtons[i]->sides = WIRE_RIGHT | WIRE_LEFT;
		if (key.changeable)
		{
			firstText->color = colorLightBlue;
			secondText->color = colorLightBlue;
		}
		else
		{
			firstText->color = colorGrey;
			secondText->color = colorGrey;
		}
		switch (key.kind)
		{
		case 1:
			KeyMap_GetKeyName(&key.first, name, 256);
			firstText->set_text(name);
			if (key.changeable)
				secondText->set_text(L"");
			else
				secondText->set_text(name);
			break;
		case 2:
			KeyMap_GetKeyName(&key.first, name, 256);
			firstText->set_text(name);
			KeyMap_GetKeyName(&key.second, name, 256);
			secondText->set_text(name);
			break;
		default:
			firstText->set_text(L"");
			secondText->set_text(L"");
			break;
		}
		if (key.ids > 0)
			SetTextResource(commandTexts[i], key.ids);
		else
			SetText(commandTexts[i], L"");
	}
}

void NN_Preferences::await_key(int row, bool second)
{
	std::vector<PreferenceKey> keys = get_shown_group_keys();
	const PreferenceKey& key = keys[row];
	if (!key.kind || !key.changeable)
		return;
	awaitingKey = true;
	Win3D_SetCapture(this);
	awaitedKey = key;
	SetTextResource(setKeyText1, IDS_PRESS_NEW_KEY_FOR);
	SetTextResource(setKeyText2, key.ids);
	SetTextResource(setKeyOverwriteText, IDS_CLEAR);
	SetTextResource(setKeyCancelText, IDS_CANCEL);
	hide_rows(true);
	setKeyFrame->show();
	setKeyText1->show();
	setKeyText2->show();
	setKeyCancelButton->show();
	setKeyCancelText->show();
	// The first button clears the key: there for a second key only when the
	// command has one, for the first unless it has none.
	if (second)
	{
		awaitingAltKey = true;
		if (key.kind == 2)
		{
			setKeyOverwriteButton->show();
			setKeyOverwriteText->show();
		}
	}
	else
	{
		awaitingAltKey = false;
		if (key.kind != 3)
		{
			setKeyOverwriteButton->show();
			setKeyOverwriteText->show();
		}
	}
}

bool NN_Preferences::read_options(const char* file)
{
	INI_Reader ini;
	bool opened = ini.open(file, false);
	if (!opened)
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Could not open %s", __FILE__, __LINE__, file);

	// Each section's "option = " lines.
	auto readSection = [&](std::vector<PreferenceOption>& options)
	{
		while (ini.read_value())
		{
			if (ini.is_value("option"))
			{
				PreferenceOption option;
				option.read(ini, apply);
				options.push_back(option);
			}
		}
	};
	while (opened && ini.read_header())
	{
		if (ini.is_header("Interface"))
			readSection(interfaceOptions);
		if (ini.is_header("Audio"))
			readSection(audioOptions);
		if (ini.is_header("Video"))
			readSection(videoOptions);
	}

	// Each list filled up to fifteen rows with empty ones, whatever the file
	// held: the pages index rows 0 - 13.
	for (std::vector<PreferenceOption>* options : { &interfaceOptions, &audioOptions, &videoOptions })
	{
		if (options->size() <= OPTION_ROWS)
			options->resize(OPTION_ROWS + 1);
	}

	// After the video page's first fourteen rows (all the shipped game
	// showed of its list), Liberty's own: run in the background, on by
	// default.
	PreferenceOption runInBackground;
	runInBackground.ids = PerfOptions::IDS_RUN_IN_BACKGROUND;
	runInBackground.toolTip = PerfOptions::IDS_RUN_IN_BACKGROUND_INFO;
	runInBackground.percent = 100;
	if (apply)
	{
		PerfOptions::CallbackClass* option = PerfOptions::FindCallback(runInBackground.ids);
		if (option)
			option->set_value(runInBackground.percent * 0.01f);
	}
	videoOptions.insert(videoOptions.begin() + OPTION_ROWS, runInBackground);
	if (!opened)
		return false;
	ini.close();
	if (apply)
		PerfOptions::ApplyAll();
	return true;
}

void NN_Preferences::show_options(int detail)
{
	for (const std::vector<PreferenceOption>* options : { &interfaceOptions, &audioOptions, &videoOptions })
	{
		for (size_t i = 0; i < options->size(); i++)
		{
			const PreferenceOption& option = (*options)[i];
			if (option.percent == -1)
				continue;
			if (option.slider)
				set_slider_option(option.ids, option.percent, -1);
			else
				set_check_option(option.ids, option.percent, -1);
		}
	}

	if (detail == -1)
		detail = static_cast<int>(PerfOptions::FindCallback("default_graphics")->applied * 100.0f);
	set_slider_option(IDS_OPTION_GRAPHICS_DETAIL, detail, -1);
	PerfOptions::CallbackClass* advanced = PerfOptions::FindCallback("advanced_graphics");
	advanced->set_value(0.0f);
	advanced->update();
}

const std::vector<PreferenceOption>* NN_Preferences::page_options() const
{
	switch (page)
	{
	case PAGE_INTERFACE:
		return &interfaceOptions;
	case PAGE_VIDEO:
		return &videoOptions;
	case PAGE_AUDIO:
		return &audioOptions;
	}
	return nullptr;
}

int NN_Preferences::page_rows() const
{
	const std::vector<PreferenceOption>* options = page_options();
	if (options == nullptr)
		return 0;
	// The video page offers its whole list (also the options the shipped
	// game left out of sight), the others their fourteen rows.
	const int rows = page == PAGE_VIDEO ? static_cast<int>(options->size()) : OPTION_ROWS;
	const int count = static_cast<int>(options->size());
	return rows < count ? rows : count;
}

void NN_Preferences::scroll_options(int first)
{
	const int rows = page_rows();
	const int last = rows > OPTION_ROWS ? rows - OPTION_ROWS : 0;
	firstOption = std::clamp(first, 0, last);
	optionsScroll->handle_message(SCROLL_SET_RANGE, 0, static_cast<unsigned int>(rows > 0 ? rows - 1 : 0));
	optionsScroll->handle_message(SCROLL_SET_POS, firstOption, 0);
	if (last > 0)
		optionsScroll->show();
	else
		optionsScroll->hide();
	// The video page's bar under its first row goes with that row.
	if (page == PAGE_VIDEO && firstOption > 0)
		optStaticBar->hide();
	else if (page == PAGE_VIDEO)
		optStaticBar->show();
	layout_rows(-1);
}

void NN_Preferences::read_row_values()
{
	if (apply)
		return;
	// Every option the page offers: a shown one from its row's control, one
	// scrolled out of sight from the option.
	const int count = page_rows();
	rowValues.assign(count, -1.0f);
	for (int k = 0; k < count; k++)
	{
		const int i = k - firstOption;
		PreferenceOption option = GetPageOption(*this, i);
		if (option.single)
			rowValues[k] = -1.0f;
		else if (i < 0 || i >= OPTION_ROWS)
			rowValues[k] = GetOptionRowValue(option);
		else if (option.slider)
		{
			WinControl* slider = option.ids == IDS_OPTION_RESOLUTION ? videoMode[0] : optScrolls[i];
			rowValues[k] = static_cast<float>(static_cast<unsigned int>(GetScrollPos(slider)));
		}
		else
			rowValues[k] = GetToggleState(optToggles[i]) >= 0.999 ? 1.0f : 0.0f;
	}
	StopTestSounds();
}

void NN_Preferences::restore_row_values(bool show)
{
	if (apply)
		return;
	const int count = static_cast<int>(rowValues.size());
	for (int k = 0; k < count; k++)
	{
		const int i = k - firstOption;
		PreferenceOption option = GetPageOption(*this, i);
		if (option.single)
			continue;
		if (i < 0 || i >= OPTION_ROWS)
		{
			// Scrolled out of sight: the option only.
			if (option.ids != IDS_OPTION_RESOLUTION && GetOptionRowValue(option) != rowValues[k])
			{
				if (option.slider)
					set_slider_option(option.ids, static_cast<int>(rowValues[k]), -1);
				else
					set_check_option(option.ids, static_cast<int>(rowValues[k]), -1);
			}
			continue;
		}
		if (option.slider)
		{
			if (option.ids == IDS_OPTION_RESOLUTION)
			{
				// The display mode chosen back to the one in use.
				if (displayWidth != chosenWidth || displayDeep != chosenDeep)
				{
					for (int j = 0; j < 10; j++)
					{
						if (available[j] && resolutions[j].width == displayWidth &&
							displayDeep == (resolutions[j].depth == 32))
						{
							if (show)
							{
								videoMode[0]->handle_message(SCROLL_SET_POS, offeredIndex[j], 0);
								set_slider_option(IDS_OPTION_RESOLUTION, offeredIndex[j], i);
							}
							else
								set_slider_option(IDS_OPTION_RESOLUTION, offeredIndex[j], -1);
						}
					}
				}
			}
			else if (static_cast<unsigned int>(GetScrollPos(optScrolls[i])) != rowValues[k])
			{
				int value = static_cast<int>(rowValues[k]);
				if (show)
				{
					optScrolls[i]->handle_message(SCROLL_SET_POS, value, 0);
					set_slider_option(option.ids, value, i);
				}
				else
					set_slider_option(option.ids, value, -1);
			}
		}
		else if (optToggleTexts[i]->visible)
		{
			int on = rowValues[k] >= 0.999 ? 1 : 0;
			optToggles[i]->handle_message(TOGGLE_SET_STATE, !on, 0);
			set_check_option(option.ids, !on, show ? i : -1);
		}
	}
	StopTestSounds();
}

void NN_Preferences::layout_rows(int ids)
{
	if (!apply)
	{
		// Row 0 may have been the graphics detail's wider slider.
		optScrolls[0]->set_size(0.24f, 0.014f);
		optScrolls[0]->move_to(Vector(0.0f, 0.0f, 0.0f));
		optTexts[0]->set_font("SubHeader");
		optTexts[0]->set_width(0.215f);
	}
	for (int i = 0; i < OPTION_ROWS; i++)
	{
		if (!apply)
			optToggles[i]->enabled = true;
		PreferenceOption option = GetPageOption(*this, i);

		// The options the device or the game rule out.
		bool disabled = false;
		if (option.ids == IDS_OPTION_GAMMA)
		{
			U32 ability = 0;
			DALib::Pipeline->query_device_ability(RP_A_DEVICE_GAMMA, &ability);
			disabled = !ability;
		}
		else if (option.ids == IDS_OPTION_ENVIRONMENT_MAPS)
		{
			U32 ability = 0;
			DALib::Pipeline->query_device_ability(RP_A_TEXTURE_CUBEMAPS, &ability);
			disabled = !ability;
		}
		else if (option.ids == IDS_OPTION_DITHER)
		{
			if (clientConfig.display.color_bpp == 32)
				disabled = true;
		}
		else if (option.ids == IDS_OPTION_DIFFICULTY)
		{
			if (!SinglePlayer())
				disabled = true;
		}
		if (ids != -1 && ids != option.ids)
			continue;

		optScrolls[i]->handle_message(SCROLL_SET_RANGE, 0, 100);
		optToggles[i]->hide();
		optTitleTexts[i]->hide();
		optScrolls[i]->hide();
		optSmallTexts[i]->hide();
		optScrollTextsLeft[i]->hide();
		optScrollTextsRight[i]->hide();
		optSmallButtons[i]->hide();
		optSmallButtonTexts[i]->hide();
		optToggleTexts[i]->hide();
		if (option.ids == -1)
		{
			optTexts[i]->hide();
			continue;
		}
		if (option.single)
		{
			optTexts[i]->hide();
			SetTextResource(optTitleTexts[i], option.ids);
			optTitleTexts[i]->show();
			continue;
		}
		if (disabled)
		{
			// (Scrolled rows: the row's text was another option's.)
			optTexts[i]->hide();
			continue;
		}

		// Greyed while the game's view is not refreshed (in the game).
		if (option.greyInGame && inGame)
		{
			optTexts[i]->color = colorGrey;
			optSmallButtonTexts[i]->color = colorGrey;
			optSmallButtons[i]->hasColor = true;
			optSmallButtons[i]->enabled = false;
			optToggleTexts[i]->color = colorGrey;
			optToggles[i]->useCustomColor = true;
			optToggles[i]->enabled = false;
			optScrollTextsLeft[i]->color = colorGrey;
			optScrollTextsRight[i]->color = colorGrey;
			optSmallTexts[i]->color = colorGrey;
			optScrolls[i]->useColor = true;
			optScrolls[i]->enabled = false;
		}
		else
		{
			optTexts[i]->color = colorLightBlue;
			optSmallButtonTexts[i]->color = colorLightBlue;
			optSmallButtons[i]->hasColor = false;
			optSmallButtons[i]->enabled = true;
			optToggleTexts[i]->color = colorLightBlue;
			optToggles[i]->useCustomColor = false;
			optToggles[i]->enabled = true;
			optScrollTextsLeft[i]->color = colorLightBlue;
			optScrollTextsRight[i]->color = colorLightBlue;
			optSmallTexts[i]->color = colorLightBlue;
			optScrolls[i]->useColor = false;
			optScrolls[i]->enabled = true;
		}
		optTexts[i]->show();
		SetTextResource(optTexts[i], option.ids);

		// The slider or the check box with the option's applied value.
		PerfOptions::CallbackClass* callback = PerfOptions::FindCallback(option.ids);
		if (callback)
		{
			float applied = callback->applied;
			if (option.slider)
			{
				optScrolls[i]->handle_message(SCROLL_SET_POS, FloatArg(applied * 100.0f), 0);
				optScrolls[i]->show();
			}
			else
			{
				int on = applied > 0.999 ? 1 : 0;
				optToggles[i]->handle_message(TOGGLE_SET_STATE, on, 0);
				optToggles[i]->show();
				SetTextResource(optToggleTexts[i], on ? IDS_ENABLED : IDS_DISABLED);
				optToggleTexts[i]->show();
			}
		}

		switch (option.ids)
		{
		case IDS_OPTION_GAMMA:
			if (callback)
			{
				wchar_t gamma[32];
				swprintf(gamma, 32, L"%3.2f", callback->applied);
				SetText(optSmallTexts[i], gamma);
				optSmallTexts[i]->show();
			}
			break;
		case IDS_OPTION_RESOLUTION:
			{
				// The display mode's cycle, frames and text by the row; the
				// mode in use chosen.
				float y = -i * 0.035f;
				videoMode[0]->move_to(Vector(0.0f, y, 0.0f));
				videoMode[1]->move_to(Vector(0.0f, y * 2, 0.0f));
				videoMode[2]->move_to(Vector(0.0f, y * 2, 0.0f));
				videoMode[3]->move_to(Vector(0.0f, y, 0.0f));
				videoMode[0]->handle_message(SCROLL_SET_RANGE, 0, offered - 1);
				const DisplayMode& mode = clientConfig.display;
				bool found = false;
				wchar_t resolution[32];
				for (int j = 0; j < 10; j++)
				{
					if (available[j])
					{
						const PreferenceResolution& res = resolutions[j];
						if (mode.width == res.width && mode.color_bpp == res.depth)
						{
							displayWidth = res.width;
							chosenWidth = res.width;
							chosenDeep = res.depth == 32;
							FormatResolution(resolution, 32, res.width, res.height, false, false);
							videoMode[0]->handle_message(SCROLL_SET_POS, offeredIndex[j], 0);
							found = true;
						}
					}
				}
				if (!found)
				{
					displayWidth = mode.width;
					chosenWidth = mode.width;
					chosenDeep = mode.color_bpp == 32;
					FormatResolution(resolution, 32, mode.width, mode.height, false, false);
					videoMode[0]->handle_message(SCROLL_SET_POS, 0, 0);
				}
				if (deepModes)
					wcscat(resolution, chosenDeep ? L" x 32" : L" x 16");
				SetText(videoMode[3], resolution);
				videoMode[0]->show();
				videoMode[1]->show();
				videoMode[2]->show();
				videoMode[3]->show();
			}
			break;
		case IDS_OPTION_APPLY_DISPLAY:
			// Greyed while the mode chosen is the one in use.
			optSmallButtons[i]->show();
			optSmallButtonTexts[i]->show();
			SetTextResource(optSmallButtonTexts[i], IDS_APPLY);
			if (chosenWidth == displayWidth && chosenDeep == displayDeep)
			{
				optSmallButtonTexts[i]->color = colorGrey;
				optSmallButtons[i]->hasColor = true;
				optSmallButtons[i]->enabled = false;
			}
			else
			{
				optSmallButtonTexts[i]->color = colorLightBlue;
				optSmallButtons[i]->hasColor = false;
				optSmallButtons[i]->enabled = true;
			}
			break;
		case IDS_OPTION_DIFFICULTY:
			{
				// Four steps of a half.
				float scale = callback->applied;
				optScrolls[i]->handle_message(SCROLL_SET_RANGE, 0, 3);
				optScrolls[i]->handle_message(SCROLL_SET_POS, FloatArg(scale * 2), 0);
				optScrolls[i]->show();
				// (As shipped the text was not set for a scale outside 0 - 1.5:
				// empty here.)
				wchar_t name[64];
				name[0] = 0;
				int step = static_cast<int>(scale * 2);
				if (step >= 0 && step < 4)
					LoadResourceString(resourceModule, IDS_DIFFICULTY[step], name, 64);
				SetText(optSmallTexts[i], name);
				optSmallTexts[i]->show();
			}
			break;
		case IDS_OPTION_MAX_SOUNDS:
			if (callback)
			{
				optScrolls[i]->handle_message(SCROLL_SET_RANGE, 8, 32);
				float sounds = static_cast<float>(PerfOptions::GetMaxSubmittedSounds());
				optScrolls[i]->handle_message(SCROLL_SET_POS, FloatArg(sounds), 0);
				optScrolls[i]->show();
				wchar_t count[32];
				swprintf(count, 32, L"%1.0f", sounds);
				SetText(optSmallTexts[i], count);
				optSmallTexts[i]->show();
			}
			break;
		case IDS_OPTION_GRAPHICS_DETAIL:
			// The wider slider, at general_graphics' value (unless it is the
			// one being moved).
			optScrolls[i]->set_size(0.353f, 0.018f);
			optScrolls[i]->move_to(Vector(-0.11f, 0.0f, 0.0f));
			if (!spreadingDetail)
			{
				float applied = PerfOptions::FindCallback("general_graphics")->applied;
				optScrolls[i]->handle_message(SCROLL_SET_POS, FloatArg(applied * 100.0f), 0);
			}
			optScrolls[i]->show();
			optTexts[i]->set_width(0.185f);
			optTexts[i]->set_font("PageHeader");
			break;
		default:
			// Without its option the row shows its name only.
			if (!callback)
			{
				optTexts[i]->hide();
				SetTextResource(optTexts[i], option.ids);
				optTexts[i]->show();
			}
			break;
		}
	}
}

void NN_Preferences::set_slider_option(int ids, int value, int row)
{
	if (ids == IDS_OPTION_GAMMA)
	{
		U32 ability = 0;
		DALib::Pipeline->query_device_ability(RP_A_DEVICE_GAMMA, &ability);
		if (!ability)
			return;
	}
	else if (ids == IDS_OPTION_ENVIRONMENT_MAPS)
	{
		U32 ability = 0;
		DALib::Pipeline->query_device_ability(RP_A_TEXTURE_CUBEMAPS, &ability);
		if (!ability)
			return;
	}

	// The value (in percent) set and applied, with the options that follow
	// it.
	PerfOptions::CallbackClass* option = PerfOptions::FindCallback(ids);
	if (option && ids != IDS_OPTION_DIFFICULTY)
	{
		float percent = value * 0.01;
		option->set_value(percent);
		option->update();
		if (ids == IDS_OPTION_SFX_VOLUME)
		{
			option = PerfOptions::FindCallback(IDS_OPTION_INTERFACE_VOLUME);
			option->set_value(percent);
			option->update();
		}
		else if (ids == IDS_OPTION_MUSIC_VOLUME)
		{
			option = PerfOptions::FindCallback(IDS_OPTION_AMBIENT_VOLUME);
			option->set_value(percent);
			option->update();
		}
		else if (ids == IDS_OPTION_ASTEROIDS)
		{
			option = PerfOptions::FindCallback(IDS_OPTION_NEBULA);
			option->set_value(percent);
			option->update();
			option = PerfOptions::FindCallback(IDS_OPTION_SUN_EFFECT);
			option->set_value(percent);
			option->update();
		}
	}

	wchar_t text[64];
	text[0] = 0;
	switch (ids)
	{
	case IDS_OPTION_DIFFICULTY:
		{
			// A half a step; the server told of a change.
			float scale = value * 0.5;
			if (PerfOptions::GetEnumOption(PerfOptions::DIFFICULTY_SCALE) != scale)
			{
				option->set_value(scale);
				option->update();
				if (g_pServer && clientID)
					g_pServer->ReqDifficultyScale(scale, clientID);
			}
			if (row >= 0)
			{
				if (value >= 0 && value < 4)
					LoadResourceString(resourceModule, IDS_DIFFICULTY[value], text, 64);
				SetText(optSmallTexts[row], text);
			}
		}
		break;
	case IDS_OPTION_SFX_VOLUME:
		if (row >= 0)
			InterfaceSound_PlayLooped(INTERFACE_SOUND_EFFECTS_TEST);
		break;
	case IDS_OPTION_MUSIC_VOLUME:
		if (row >= 0)
		{
			// The music test only while no music plays.
			Sound::Source* music = nullptr;
			if (!Sound_GetMusic(&music))
				InterfaceSound_PlayLooped(INTERFACE_SOUND_MUSIC_TEST);
			else
				music->Release();
		}
		break;
	case IDS_OPTION_RESOLUTION:
		{
			if (value < 0)
				return;
			int index = 0;
			for (int i = 0; i < 10; i++)
			{
				if (offeredIndex[i] == value)
					index = i;
			}
			const PreferenceResolution& mode = resolutions[index];
			chosenWidth = mode.width;
			if (deepModes)
				chosenDeep = mode.depth == 32;
			FormatResolution(text, 64, mode.width, mode.height, deepModes, chosenDeep);
			if (row >= 0)
			{
				SetText(videoMode[3], text);
				layout_rows(IDS_OPTION_APPLY_DISPLAY);
			}
		}
		break;
	case IDS_OPTION_GAMMA:
		if (row >= 0)
		{
			swprintf(text, 64, L"%3.2f", value * 0.01f);
			SetText(optSmallTexts[row], text);
		}
		break;
	case IDS_OPTION_VOICE_VOLUME:
		if (row >= 0)
			InterfaceSound_PlayLooped(INTERFACE_SOUND_VOICE_TEST);
		break;
	case IDS_OPTION_AMBIENT_VOLUME:
		if (row >= 0)
			InterfaceSound_PlayLooped(INTERFACE_SOUND_AMBIANCE_TEST);
		break;
	case IDS_OPTION_INTERFACE_VOLUME:
		if (row >= 0)
			InterfaceSound_PlayLooped(INTERFACE_SOUND_INTERFACE_TEST);
		break;
	case IDS_OPTION_MAX_SOUNDS:
		if (row >= 0)
		{
			swprintf(text, 64, L"%d", value);
			SetText(optSmallTexts[row], text);
		}
		break;
	case IDS_OPTION_GRAPHICS_DETAIL:
		{
			// Each video option with a range set by the detail: a slider from
			// 0 at the range's start to 100 at its end, a check box on within
			// it.
			for (size_t i = 0; i < videoOptions.size(); i++)
			{
				if (videoOptions[i].detailFrom == -1 || videoOptions[i].ids == IDS_OPTION_GRAPHICS_DETAIL)
					continue;
				int start = videoOptions[i].detailFrom;
				int end = videoOptions[i].detailTo;
				if (videoOptions[i].slider)
				{
					if (value <= start)
						set_slider_option(videoOptions[i].ids, 0, -1);
					else if (value >= end)
						set_slider_option(videoOptions[i].ids, 100, -1);
					else
					{
						set_slider_option(videoOptions[i].ids,
							static_cast<int>((100.0 / (end - start)) * static_cast<float>(value - start)), -1);
					}
				}
				else if (value >= start && value <= end)
					set_check_option(videoOptions[i].ids, 1, -1);
				else
					set_check_option(videoOptions[i].ids, 0, -1);
			}
			PerfOptions::CallbackClass* detail = PerfOptions::FindCallback("general_graphics");
			detail->set_value(value * 0.01);
			detail->update();
			if (apply)
				layout_rows(IDS_OPTION_GRAPHICS_DETAIL);
			else
			{
				spreadingDetail = true;
				layout_rows(-1);
				spreadingDetail = false;
			}
		}
		break;
	}
	update_changed(-1, -1.0f);
}

bool NN_Preferences::set_resolution(unsigned int width, bool deep)
{
	DisplayMode mode = clientConfig.display;
	displayWidth = mode.width;
	displayDeep = mode.color_bpp == 32;
	int depth = deep ? 32 : 16;
	mode.width = 0;
	mode.height = 0;
	mode.color_bpp = depth;
	for (int i = 0; i < 10; i++)
	{
		if (available[i] && width == resolutions[i].width && depth == resolutions[i].depth)
		{
			find_display_mode(&mode, resolutions[i].width, resolutions[i].height, -1);
			if (!inGame)
				Support_RefreshView(resolutions[i].width, resolutions[i].height);
		}
	}
	if (mode.width > 0 && mode.height > 0)
	{
		RenderMgr_SetDisplayMode(mainWindow, mode);
		confirmTime = CONFIRM_TIME;
		return true;
	}
	return false;
}

void NN_Preferences::set_check_option(int ids, int value, int row)
{
	if (ids == IDS_OPTION_GAMMA)
	{
		U32 ability = 0;
		DALib::Pipeline->query_device_ability(RP_A_DEVICE_GAMMA, &ability);
		if (!ability)
			return;
	}
	else if (ids == IDS_OPTION_ENVIRONMENT_MAPS)
	{
		U32 ability = 0;
		DALib::Pipeline->query_device_ability(RP_A_TEXTURE_CUBEMAPS, &ability);
		if (!ability)
			return;
	}
	value = value > 0.999 ? 1 : 0;
	PerfOptions::CallbackClass* option = PerfOptions::FindCallback(ids);
	if (option)
	{
		option->set_value(static_cast<float>(value));
		option->update();
		// (As shipped a row of -1 sent the text to the control before the
		// row texts - the last check box, which ignores it.)
		if (!apply && row >= 0)
			SetTextResource(optToggleTexts[row], value ? IDS_ENABLED : IDS_DISABLED);
	}

	// The display button: the mode chosen set, to be confirmed.
	if (ids == IDS_OPTION_APPLY_DISPLAY)
	{
		if (set_resolution(chosenWidth, chosenDeep))
		{
			confirmingDisplay = true;
			wchar_t text[64];
			LoadResourceString(resourceModule, IDS_KEEP_SETTINGS, text, 64);
			setKeyText1->set_text(text);
			LoadResourceString(resourceModule, IDS_REVERTING_IN, text, 64);
			setKeyText2->set_text(text);
			show_prompt();
			for (int i = 0; i < OPTION_ROWS; i++)
				SetClickable(optTexts[i], false);
		}
		else
			layout_rows(-1);
	}
	update_changed(ids, static_cast<float>(value));
}

void NN_Preferences::update_changed(int ids, float value)
{
	if (apply)
		return;
	bool changed = displayWidth != chosenWidth || displayDeep != chosenDeep;
	const int count = static_cast<int>(rowValues.size());
	for (int k = 0; k < count && !changed; k++)
	{
		const int i = k - firstOption;
		PreferenceOption option = GetPageOption(*this, i);
		if (option.single)
			continue;
		if (i < 0 || i >= OPTION_ROWS)
		{
			// Scrolled out of sight: the option against its value.
			if (option.ids != IDS_OPTION_RESOLUTION && GetOptionRowValue(option) != rowValues[k])
				changed = true;
			continue;
		}
		if (option.slider)
		{
			if (option.ids == IDS_OPTION_RESOLUTION)
				continue;
			float position = static_cast<float>(static_cast<unsigned int>(GetScrollPos(optScrolls[i])));
			if (static_cast<int>(rowValues[k]) != static_cast<int>(position))
				changed = true;
		}
		else
		{
			if (!optToggles[i]->visible)
				continue;
			if (option.ids == ids)
			{
				if (rowValues[k] == value)
					changed = true;
			}
			else
			{
				int on = GetToggleState(optToggles[i]) > 0.999 ? 1 : 0;
				if (on != rowValues[k])
					changed = true;
			}
		}
	}
	set_changed(changed);
}

void NN_Preferences::set_changed(bool changed)
{
	pageChanged = changed;
	cancelText->color = changed ? colorLightBlue : colorGrey;
	cancelButton->hasColor = !changed;
	cancelButton->enabled = changed;
}

void NN_Preferences::show_row_tip(int row)
{
	if (page == PAGE_KEYS)
	{
		// The command's description.
		int first = GetScrollPos(keymapScroll);
		// (As shipped uninitialised for a group past the three: no tip here.)
		int info = 0;
		if (group >= 0 && group < 3)
			info = keyGroups[group][first + row].info;
		if (info > 0)
			ShowTip(info);
		return;
	}
	if (page != PAGE_INTERFACE && page != PAGE_VIDEO && page != PAGE_AUDIO)
		return;
	PreferenceOption option = GetPageOption(*this, row);
	if (option.toolTip > 0 && !awaitingKey && !confirmingDisplay)
		ShowTip(option.toolTip);
}

void NN_Preferences::find_resolutions()
{
	// The 32-bit modes only when ability 3's top twelve bits are 17 or more.
	U32 ability = 0;
	DisplayMode mode = clientConfig.display;
	mode.width = 0;
	mode.height = 0;
	DALib::Pipeline->query_device_ability(RP_A_ABILITY3, &ability);
	ability >>= 20;
	deepModes = ability >= 17;
	offered = 0;
	for (int i = 0; i < 10; i++)
	{
		offeredIndex[i] = -1;
		available[i] = find_display_mode(&mode, resolutions[i].width, resolutions[i].height, resolutions[i].depth);
		if (available[i])
		{
			if (!deepModes && resolutions[i].depth != 16)
				available[i] = false;
			else
				offeredIndex[i] = offered++;
		}
	}
}

void NN_Preferences::show_question(bool show)
{
	if (settingUp)
		return;
	questionShown = show;
	if (!show)
	{
		HidePrompt(*this);
		hide_rows(false);
		return;
	}

	// A display mode chosen and not set yet is set now, to be confirmed.
	if (displayWidth != chosenWidth || displayDeep != chosenDeep)
	{
		if (set_resolution(chosenWidth, chosenDeep))
		{
			confirmingDisplay = true;
			wchar_t text[64];
			LoadResourceString(resourceModule, IDS_REVERTING_IN, text, 64);
			setKeyText2->set_text(text);
			creditsMessage->hide();
		}
		else
			layout_rows(IDS_OPTION_RESOLUTION);
	}
	wchar_t title[64];
	LoadResourceString(resourceModule, IDS_KEEP_SETTINGS, title, 64);
	setKeyText1->set_text(title);
	show_prompt();
	SetTextResource(setKeyOverwriteText, IDS_YES);
	SetTextResource(setKeyCancelText, IDS_NO);
}

void NN_Preferences::cancel()
{
	if (page == PAGE_KEYS)
	{
		if (KeyMap_LoadUser(KeyMap_GetUserPath()) == 0)
			KeyMap_LoadUser(KeyMap_GetDefaultPath());
		read_key_groups(KEYS_FILE);
		fill_key_rows(GetScrollPos(keymapScroll));
	}
	else
	{
		if (confirmingDisplay)
		{
			set_resolution(displayWidth, displayDeep);
			confirmingDisplay = false;
			chosenWidth = displayWidth;
			chosenDeep = displayDeep;
			layout_rows(IDS_OPTION_RESOLUTION);
		}
		restore_row_values(true);
	}
	set_changed(false);
	show_question(false);
	HideShownPage(*this);
	if (!pageChanged)
		press_button();
}
