#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#include <string>
#include <vector>

#include <windows.h>

#include <Common/Archetype.h>
#include <Common/CHARACTER_ID.h>
#include <Common/Common.h>
#include <Common/ErrorHandler.h>
#include <Common/Universe.h>
#include <Core/Utf16.h>
#include <DACOM/DACOM.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>

#include "LoginMgr.h"
#include "Main.h"
#include "cmn/FadeToBlack.h"
#include "cmn/Mouse.h"
#include "cmn/ResourceString.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextEditWin.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/UIWin.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WinListBox.h"
#include "Interface/WireControls.h"
#include "network/ServerConnect.h"
#include "nn/NN_GeneralDialogs.h"
#include "nn/NN_LoadSave.h"
#include "nn/NN_Pause.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"

/*
 * nn/NN_LoadSave.cpp
 *
 * The load / save game window: two lists side by side (the save games'
 * descriptions and their times - the login manager's characters are the save
 * games), the chosen one's location, credits, rank and ship, the buttons
 * save, load, delete, main menu and resume, and in save mode a text entry
 * for the new save game's description. Saving and loading go through the
 * server (IServer::SaveGame) and main.cpp (Main_SetCharacter); deleting
 * through the login manager. The game is paused while the window is open.
 *
 * NN_Confirm is the yes / no dialog the window, the pause window and the
 * intro ask their questions with (LoadSave_Confirm).
 */

namespace
{
	// The question the window waits for an answer to (CONFIRM_ANSWERED).
	enum LoadSaveQuestion
	{
		QUESTION_NONE		= 0,
		QUESTION_DELETE		= 1,		// delete the chosen save game
		QUESTION_MAIN_MENU	= 2,		// back to the main menu
		QUESTION_ERROR		= 3,		// the error dialog of refresh (nothing to answer)
		QUESTION_OVERWRITE	= 4			// write over the chosen save game
	};

	// The buttons, in the order of NN_LoadSave::buttons.
	enum LoadSaveButton
	{
		BUTTON_SAVE,
		BUTTON_LOAD,
		BUTTON_DELETE,
		BUTTON_MAIN_MENU,
		BUTTON_RESUME,
		BUTTON_COUNT
	};

	const unsigned int IDS_LOADSAVE_TITLE = 0x586;
	const unsigned int IDS_SAVE_GAME = 0x587;
	const unsigned int IDS_LOAD_GAME = 0x588;
	const unsigned int IDS_DELETE = 0x589;
	const unsigned int IDS_MAIN_MENU = 0x58A;
	const unsigned int IDS_INFO_SHIP = 0x591;
	const unsigned int IDS_DESCRIPTION = 0x592;
	const unsigned int IDS_INFO_LOCATION = 0x593;
	const unsigned int IDS_INFO_CREDITS = 0x594;
	const unsigned int IDS_NO_SELECTION = 0x595;
	const unsigned int IDS_LOAD_FAILED = 0x5CD;
	const unsigned int IDS_INFO_RANK = 0x5EC;
	const unsigned int IDS_SAVE_GAME_NAME = 0x65D;
	const unsigned int IDS_OVERWRITE = 0x706;
	const unsigned int IDS_ASK_DELETE = 0x75C;
	const unsigned int IDS_CONFIRM_QUESTION = 0x4AD;

	// The tool tips of the buttons.
	const int TIP_SAVE_GAME = 0x58C;
	const int TIP_LOAD_GAME = 0x58D;
	const int TIP_DELETE = 0x58E;
	const int TIP_MAIN_MENU = 0x58F;
	const int TIP_RESUME_GAME = 0x590;
	const int TIP_DESCRIPTION = 0x596;

	// The characters of a save game's description, without the terminator.
	const int DESCRIPTION_LENGTH = 30;

	// What the confirmation dialog's setup gets from Win3D_CreateWindow.
	struct ConfirmSetup
	{
		const unsigned short* text;
		const char* style;				// the question's font style
	};

	// An entry of the window's lists: a save game.
	struct LoadSaveEntry
	{
		// The entry of a character: its description and its time.
		explicit LoadSaveEntry(CCharacterSet::CharacterInfo* character) : character(character)
		{
			description = AsWide(LoadSave_GetDescription(character));
			time = AsWide(filetime_to_wstring(*reinterpret_cast<const FILETIME*>(&character->unknown228)));
		}

		CCharacterSet::CharacterInfo* character;	// the login manager's (load plays it)
		std::wstring time;
		std::wstring description;
	};

	// LoadSave_GetDescription's text of a string resource.
	wchar_t descriptionText[256];
}

// ---- NN_LoadSave -----------------------------------------------------------

class NN_LoadSave : public WinControl, private Event::Handler
{
public:
	// setup's param: an int * - the mode (LoadSaveMode).
	bool setup(Win3D* parent, MsgArg param) override;
	// The line under the mouse in either list blinks in both; a close
	// requested by the main menu's question.
	void update() override;
	// The mouse shown first.
	void draw() override;
	// The lists' and the text entry's commands and the confirmation's answer,
	// to handle_message.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// Escape closes the window (not in the story's save).
	bool handle(int event) override;

private:
	// The game resumed as it was, the lists closed (they are members, not
	// children to delete), the window destroyed.
	void close()
	{
		Pause_Resume(mouseShown);
		descriptionList.on_close();
		timeList.on_close();
		release_mouse();
		Win3D_Destroy(this);
	}

	// The text of a button (nullptr: none of the five).
	TextControl* text_of(MsgArg button)
	{
		for (int i = 0; i < BUTTON_COUNT; i++)
		{
			if (button == reinterpret_cast<MsgArg>(buttons[i]))
				return buttonTexts[i];
		}
		return nullptr;
	}

	// A button on (its text not greyed, and it answers) or off.
	void enable(int button, bool on)
	{
		buttonTexts[button]->handle_message(WIN_DISABLE, !on, 0);
		enabled[button] = on;
	}

	// A question asked (the text entry gives up the keys meanwhile); the
	// lists do not select while it is open (lock).
	void ask(LoadSaveQuestion asked, const unsigned short* text, bool lock)
	{
		question = asked;
		if (edit != nullptr)
			edit->unfocus(false);
		if (lock)
		{
			descriptionList.selectable = false;
			timeList.selectable = false;
		}
		LoadSave_Confirm(this, text, nullptr);
	}

	// The lists emptied (before the save games change).
	void clear_lists()
	{
		entries.clear();
		descriptionList.count = 0;
		descriptionList.selected = -1;
		timeList.count = 0;
		timeList.selected = -1;
		show_entry(-1);
	}

	void save();
	void write();
	void delete_selected();
	void refresh();
	void show_entry(int index);
	void load(int index);

	bool mouseShown = false;				// Pause_Suspend's answer, given back to Pause_Resume
	int mode = 0;							// LoadSaveMode
	int question = QUESTION_NONE;
	bool exitRequested = false;				// the main menu's question answered yes (update leaves)
	bool saveReady = true;					// enter saves (set again once the window is drawn after a save)
	bool saveIdle = true;					// no save is being written
	std::vector<LoadSaveEntry> entries;
	std::wstring saveName;					// the new save games' name (a number follows it)
	int saveNameLength = 0;
	int nextSaveNumber = 1;					// one above the highest number after the name
	CHARACTER_ID saveId;					// the save game written over (none: a new one)
	wchar_t description[32];				// the description entered
	TextControl* title = nullptr;
	ButtonControl* buttons[BUTTON_COUNT] = {};
	TextControl* buttonTexts[BUTTON_COUNT] = {};
	bool enabled[BUTTON_COUNT] = {};
	ListBox descriptionList;
	Vector descriptionListOffset;			// its place in the window (WIN_VENDOR_SHOW_AT)
	ListBox timeList;
	Vector timeListOffset;
	int lineCount = 0;						// the lines the lists show
	UIScroll* scroll = nullptr;
	TextControl* descriptionTitle = nullptr;
	ButtonControl* descriptionButton = nullptr;
	RichTextEditWin* edit = nullptr;		// the description entered (save mode only)
	TextControl* infoTitles[4] = {};		// location, credits, rank, ship
	TextControl* infoData[4] = {};
	ButtonControl* closeButton = nullptr;
};

namespace
{
	WINFACTORY<NN_LoadSave> loadSaveFactory("NN_LoadSave");
}

// The background, the frame, the title, the five buttons (save and load in
// the same place: the mode shows one), the chosen save game's information,
// the two lists (16 lines with the text entry of save mode, else 20), the
// text entry, the scroll bar and the close button - everything placed from
// the frame's position. The game paused, escape taken, the list filled.
bool NN_LoadSave::setup(Win3D* parent, MsgArg param)
{
	mode = *reinterpret_cast<const int*>(param);
	const Vector zero(0.0f, 0.0f, 0.0f);
	create_static("LoadSave_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", Vector(0.0f, 0.0f, -1.0f),
		nullptr, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
	const Vector frame(0.14f, 0.0f, -1.05f);
	create_static("LoadSave_Frame", "Interface\\LoadSave\\LS_background.cmp", frame, nullptr, zero, false, false, false,
		true, true, false, true, 0, 0, false, zero);
	title = create_text("LoadSave_Title", "PageHeader", frame + Vector(0.005f, 0.25f, 0.0f), nullptr, 0.27f, 0.03f,
		1.0f, 0, 1, 0, false);
	title->handle_message(TEXT_SET_IDS, IDS_LOADSAVE_TITLE, 0);

	const Vector position = frame + Vector(-0.47f, 0.27f, 0.0f);
	const Vector size(0.089f, 0.021f, 0.0f);
	const char* model = "Interface\\LoadSave\\FRONT_button.cmp";
	buttons[BUTTON_SAVE] = create_button_control("LoadSave_SaveGame", model, nullptr, nullptr, nullptr, position,
		nullptr, size, false, false, true, false, TIP_SAVE_GAME, 0, 0);
	buttons[BUTTON_LOAD] = create_button_control("LoadSave_LoadGame", model, nullptr, nullptr, nullptr, position,
		nullptr, size, false, false, true, false, TIP_LOAD_GAME, 0, 0);
	buttons[BUTTON_DELETE] = create_button_control("LoadSave_Delete", model, nullptr, nullptr, nullptr,
		position - Vector(0.0f, 0.0916f, 0.0f), nullptr, size, false, false, true, false, TIP_DELETE, 0, 0);
	buttons[BUTTON_MAIN_MENU] = create_button_control("LoadSave_MainMenu", model, nullptr, nullptr, nullptr,
		position - Vector(0.0f, 0.1832f, 0.0f), nullptr, size, false, false, true, false, TIP_MAIN_MENU, 0, 0);
	buttons[BUTTON_RESUME] = create_button_control("LoadSave_ResumeGame", model, nullptr, nullptr, nullptr,
		position - Vector(0.0f, 0.2748f, 0.0f), nullptr, size, false, false, true, false, TIP_RESUME_GAME, 0, 0);
	for (ButtonControl* button : buttons)
		button->set_unknown335(true);
	buttonTexts[BUTTON_SAVE] = create_text("LoadSave_SaveGameText", "ButtonText",
		position + Vector(0.0f, 0.0018f, 0.0f), nullptr, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
	buttonTexts[BUTTON_LOAD] = create_text("LoadSave_LoadGameText", "ButtonText",
		position + Vector(0.0f, 0.0018f, 0.0f), nullptr, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
	buttonTexts[BUTTON_DELETE] = create_text("LoadSave_DeleteText", "ButtonText",
		position - Vector(0.0f, 0.0898f, 0.0f), nullptr, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
	buttonTexts[BUTTON_MAIN_MENU] = create_text("LoadSave_MainMenuText", "ButtonText",
		position - Vector(0.0f, 0.1814f, 0.0f), nullptr, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
	buttonTexts[BUTTON_RESUME] = create_text("LoadSave_ResumeGameText", "ButtonText",
		position - Vector(0.0f, 0.273f, 0.0f), nullptr, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
	buttonTexts[BUTTON_SAVE]->handle_message(TEXT_SET_IDS, IDS_SAVE_GAME, 0);
	buttonTexts[BUTTON_LOAD]->handle_message(TEXT_SET_IDS, IDS_LOAD_GAME, 0);
	buttonTexts[BUTTON_DELETE]->handle_message(TEXT_SET_IDS, IDS_DELETE, 0);
	buttonTexts[BUTTON_MAIN_MENU]->handle_message(TEXT_SET_IDS, IDS_MAIN_MENU, 0);
	buttonTexts[BUTTON_RESUME]->handle_message(TEXT_SET_IDS, IDS_RETURN_TO_GAME, 0);
	for (int i = 0; i < BUTTON_COUNT; i++)
	{
		enabled[i] = true;
		// The texts blink between light blue and yellow under the mouse.
		buttonTexts[i]->blinkColor1 = colorLightBlueAlpha;
		buttonTexts[i]->blinkColor2 = colorYellow;
	}

	// The information: four titles 0.0425 apart, each value 0.02 below its
	// title.
	create_static("LoadSave_InfoFrame", "Interface\\LoadSave\\FRONT_infowindow.cmp",
		frame + Vector(-0.47f, -0.2f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0, false,
		zero);
	const Vector info = frame + Vector(-0.46f, -0.125f, 0.0f);
	static const char* const INFO_TITLES[4] =
	{
		"LoadSave_InfoLocationTitle", "LoadSave_InfoCreditsTitle", "LoadSave_InfoRankTitle", "LoadSave_InfoShipTitle"
	};
	static const char* const INFO_DATA[4] =
	{
		"LoadSave_InfoLocationData", "LoadSave_InfoCreditsData", "LoadSave_InfoRankData", "LoadSave_InfoShipData"
	};
	static const unsigned int INFO_IDS[4] = { IDS_INFO_LOCATION, IDS_INFO_CREDITS, IDS_INFO_RANK, IDS_INFO_SHIP };
	for (int i = 0; i < 4; i++)
	{
		float y = static_cast<float>(i) * 0.0425f;
		infoTitles[i] = create_text(INFO_TITLES[i], "Normal", info - Vector(0.0f, y, 0.0f), nullptr, 0.25f, 0.02f,
			1.0f, 0, 0, 0, false);
		infoData[i] = create_text(INFO_DATA[i], "Normal", info - Vector(0.0f, y + 0.02f, 0.0f), nullptr, 0.25f,
			0.02f, 1.0f, 0, 0, 0, false);
	}
	for (int i = 0; i < 4; i++)
	{
		infoTitles[i]->handle_message(TEXT_SET_IDS, INFO_IDS[i], 0);
		infoData[i]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(L""), 0);
	}

	lineCount = mode == LOADSAVE_SAVE ? 16 : 20;
	float lines = static_cast<float>(lineCount);
	float height = lines * 0.032538f;
	float textSize = 0.01773f / lines;
	float listY = mode == LOADSAVE_SAVE ? 0.11f : 0.21f;
	descriptionList.setup(this, 0);
	descriptionList.height = height;
	descriptionList.lines = lineCount;
	descriptionList.frame = false;
	descriptionList.grid = true;
	descriptionList.width = 0.4f;
	descriptionList.textSize = textSize;
	descriptionListOffset = frame + Vector(-0.282f, listY, 0.0f);
	timeList.setup(this, 0);
	timeList.height = height;
	timeList.frame = false;
	timeList.grid = true;
	timeList.width = 0.14f;
	timeList.lines = lineCount;
	timeList.textSize = textSize;
	timeListOffset = frame + Vector(0.118f, listY, 0.0f);

	if (mode == LOADSAVE_SAVE)
	{
		Vector editPosition = frame + Vector(-0.015f, 0.158f, 0.0f);
		edit = create_text_edit("LoadSave_Edit2", editPosition + Vector(-0.26f, 0.015f, 0.0f), 0.52f, 0.03f, L"");
		edit->set_max_length(DESCRIPTION_LENGTH);
		edit->focus();
		descriptionButton = create_button_control("LoadSave_DescripButton", "Interface\\LoadSave\\LS_bottomframe.3db",
			nullptr, nullptr, nullptr, editPosition, nullptr, Vector(0.27f, 0.029f, 0.0f), false, false, true, false,
			TIP_DESCRIPTION, 0, 0);
		descriptionButton->set_unknown335(true);
		descriptionButton->handle_message(BUTTON_SET_NO_MESH_RENDER, 1, 0);
		descriptionTitle = create_text("LoadSave_DescripText", "ListText", Vector(-0.009f, 0.204f, -1.05f), nullptr,
			0.27f, 0.03f, 1.0f, 0, 0, 0, false);
		descriptionTitle->handle_message(TEXT_SET_IDS, IDS_DESCRIPTION, 0);
	}
	else
	{
		edit = nullptr;
		descriptionButton = nullptr;
		descriptionTitle = nullptr;
	}

	Vector scrollPosition;
	float scrollHeight;
	if (mode == LOADSAVE_SAVE)
	{
		scrollPosition = frame + Vector(0.266f, 0.107f, 0.0f);
		scrollHeight = 0.37f;
	}
	else
	{
		scrollPosition = frame + Vector(0.266f, 0.21f, 0.0f);
		scrollHeight = 0.465f;
	}
	scroll = create_scroll("LoadSave_Scroll", scrollPosition, 0.02f, scrollHeight, 0, 100, lineCount, false);
	closeButton = create_button_control("LoadSave_Close", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr, nullptr,
		nullptr, frame + Vector(0.275f, 0.26f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false, true, false, false,
		IDS_CLOSE, 0, 0);
	closeButton->set_unknown335(true);

	wchar_t name[256];
	if (!LoadResourceString(resourceModule, IDS_SAVE_GAME_NAME, name, 256))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Failed to find string resource %d\n", __FILE__,
			__LINE__, IDS_SAVE_GAME_NAME);
	}
	saveName = name;
	saveNameLength = static_cast<int>(saveName.length());
	nextSaveNumber = 1;

	if (mode == LOADSAVE_LOAD)
	{
		title->handle_message(TEXT_SET_IDS, IDS_LOAD_GAME, 0);
		buttons[BUTTON_SAVE]->hide();
		buttons[BUTTON_LOAD]->show();
		buttonTexts[BUTTON_SAVE]->hide();
		buttonTexts[BUTTON_LOAD]->show();
	}
	else if (mode == LOADSAVE_SAVE)
	{
		title->handle_message(TEXT_SET_IDS, IDS_SAVE_GAME, 0);
		buttons[BUTTON_SAVE]->show();
		buttons[BUTTON_LOAD]->hide();
		buttonTexts[BUTTON_SAVE]->show();
		buttonTexts[BUTTON_LOAD]->hide();
	}
	else if (mode == LOADSAVE_STORY_SAVE)
	{
		// A load window without delete, resume and close.
		title->handle_message(TEXT_SET_IDS, IDS_LOAD_GAME, 0);
		buttons[BUTTON_SAVE]->hide();
		buttons[BUTTON_LOAD]->show();
		buttonTexts[BUTTON_SAVE]->hide();
		buttonTexts[BUTTON_LOAD]->show();
		buttons[BUTTON_DELETE]->hide();
		buttons[BUTTON_RESUME]->hide();
		buttonTexts[BUTTON_DELETE]->hide();
		buttonTexts[BUTTON_RESUME]->hide();
		closeButton->hide();
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Invalid load/save mode %d\n", __FILE__,
			__LINE__, mode);
	}
	zOrder = 110;
	layer = 6;
	mouseShown = Pause_Suspend();
	add(USER_CANCEL);
	refresh();
	show_entry(-1);
	return WinControl::setup(parent, param);
}

bool NN_LoadSave::handle(int event)
{
	if (event != USER_CANCEL)
		return false;
	if (mode != LOADSAVE_STORY_SAVE)
		close();
	return true;
}

void NN_LoadSave::draw()
{
	if (!Mouse_IsEnabled())
		Mouse_SetEnabled(true);
	NeuroNet_FlushControls();
	WinControl::draw();
	if (saveIdle)
		saveReady = true;
}

bool NN_LoadSave::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	switch (command)
	{
	case LISTBOX_CLICKED:
	case LISTBOX_DOUBLECLICKED:
	case CONFIRM_ANSWERED:
	case RICHTEXTEDIT_CANCEL:
	case RICHTEXTEDIT_ENTER:
		handle_message(command, arg1, arg2);
		break;
	}
	return false;
}

int NN_LoadSave::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_VENDOR_SHOW_AT:
		set_offset(*reinterpret_cast<const Vector*>(arg1));
		move_to(transform.translation);
		descriptionList.move_to(transform.translation + descriptionListOffset);
		timeList.move_to(transform.translation + timeListOffset);
		break;

	case WIN_CLICKED:
		if (arg1 == reinterpret_cast<MsgArg>(buttons[BUTTON_SAVE]))
		{
			if (enabled[BUTTON_SAVE])
				save();
		}
		else if (arg1 == reinterpret_cast<MsgArg>(buttons[BUTTON_LOAD]))
		{
			if (enabled[BUTTON_LOAD] && descriptionList.selected != -1)
				load(descriptionList.selected);
		}
		else if (arg1 == reinterpret_cast<MsgArg>(buttons[BUTTON_DELETE]))
		{
			if (enabled[BUTTON_DELETE] && descriptionList.selected != -1)
			{
				const std::wstring& name = entries[descriptionList.selected].description;
				question = QUESTION_DELETE;
				if (edit != nullptr)
					edit->unfocus(false);
				LoadSave_ConfirmDelete(this, AsU16(name.c_str()), nullptr);
			}
		}
		else if (arg1 == reinterpret_cast<MsgArg>(buttons[BUTTON_MAIN_MENU]))
		{
			if (enabled[BUTTON_MAIN_MENU])
			{
				wchar_t text[1024];
				LoadResourceString(resourceModule, IDS_QUIT_TO_MAIN_MENU, text, 1024);
				ask(QUESTION_MAIN_MENU, AsU16(text), true);
			}
		}
		else if (arg1 == reinterpret_cast<MsgArg>(buttons[BUTTON_RESUME]))
		{
			if (enabled[BUTTON_RESUME])
				close();
		}
		else if (arg1 != reinterpret_cast<MsgArg>(descriptionButton))
		{
			if (arg1 == reinterpret_cast<MsgArg>(closeButton))
				close();
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
					"Unknown button\n");
			}
		}
		break;

	case WIN_MOUSE_ENTER:
	{
		TextControl* text = text_of(arg1);
		if (text != nullptr && text->active)
			text->handle_message(WIN_SET_BLINK, 1, 0);
		break;
	}

	case WIN_MOUSE_LEAVE:
	{
		TextControl* text = text_of(arg1);
		if (text != nullptr && text->active)
		{
			text->handle_message(WIN_SET_BLINK, 0, 0);
			text->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&colorLightBlueAlpha), 0);
		}
		break;
	}

	case SCROLL_CHANGED:
		descriptionList.top = static_cast<int>(arg2);
		timeList.top = static_cast<int>(arg2);
		break;

	case CONFIRM_ANSWERED:
		switch (question)
		{
		case QUESTION_DELETE:
			if (arg1 == 1 && descriptionList.selected != -1)
				delete_selected();
			break;
		case QUESTION_MAIN_MENU:
			if (arg1 == 1)
				exitRequested = true;
			break;
		case QUESTION_ERROR:
			break;
		case QUESTION_OVERWRITE:
			if (arg1 == 1)
				write();
			break;
		default:
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Invalid confirmation mode %d\n",
				__FILE__, __LINE__, question);
			break;
		}
		// No question open: the text entry and the lists back.
		question = QUESTION_NONE;
		if (edit != nullptr)
			edit->focus();
		descriptionList.selectable = true;
		timeList.selectable = true;
		break;

	case LISTBOX_CLICKED:
	{
		descriptionList.set_selected(static_cast<int>(arg2));
		int line = descriptionList.selected;
		timeList.set_selected(line);
		show_entry(line);
		break;
	}

	case LISTBOX_DOUBLECLICKED:
		if (mode == LOADSAVE_LOAD || mode == LOADSAVE_STORY_SAVE)
		{
			descriptionList.set_selected(static_cast<int>(arg2));
			int line = descriptionList.selected;
			timeList.set_selected(line);
			show_entry(line);
			if (line != -1)
				load(line);
		}
		break;

	case RICHTEXTEDIT_CANCEL:
		handle(USER_CANCEL);
		break;

	case RICHTEXTEDIT_ENTER:
		if (saveReady && mode == LOADSAVE_SAVE)
			save();
		break;
	}
	return 0;
}

// The game saved under the description entered (none: the save games' name
// and the next number): over the chosen save game while its description is
// kept - asked first -, else as a new one.
void NN_LoadSave::save()
{
	const LoadSaveEntry* entry = nullptr;
	saveId.invalidate();
	if (descriptionList.selected != -1)
	{
		entry = &entries[descriptionList.selected];
		saveId = entry->character->id;
	}
	if (edit != nullptr)
		edit->get_text(description, DESCRIPTION_LENGTH + 1);
	else
		description[0] = 0;
	if (entry != nullptr && wcscmp(entry->description.c_str(), description) != 0)
		saveId.invalidate();
	if (description[0] == 0)
		swprintf(description, std::size(description), L"%ls%d", saveName.c_str(), nextSaveNumber);
	if (saveId.is_valid())
	{
		wchar_t text[1024];
		LoadResourceString(resourceModule, IDS_OVERWRITE, text, 1024);
		ask(QUESTION_OVERWRITE, AsU16(text), true);
		return;
	}
	write();
}

// The game saved as saveId through the server, the list read again.
void NN_LoadSave::write()
{
	CHARACTER_ID id = saveId;
	clear_lists();
	saveReady = false;
	saveIdle = false;
	if (g_pServer != nullptr)
		g_pServer->SaveGame(id, AsU16(description), clientID);
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"No server, cannot save\n");
	}
	refresh();
	saveIdle = true;
}

// The chosen save game deleted by the login manager, the list read again.
void NN_LoadSave::delete_selected()
{
	CHARACTER_ID id = entries[descriptionList.selected].character->id;
	clear_lists();
	if (loginMgr.DestroyCharacter(id) != 1)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"Failed to delete character\n");
	}
	refresh();
}

// The save games read again: the login manager's characters but the hidden
// ones. The next save game's number is one above the highest of those named
// with the save games' name. The lists show at most 256; the scroll bar only
// when they do not fit.
void NN_LoadSave::refresh()
{
	entries.clear();
	if (loginMgr.RequestCharacters() == 1)
	{
		int count = loginMgr.GetCharacterCount();
		entries.reserve(count);
		for (int i = 0; i < count; i++)
		{
			CCharacterSet::CharacterInfo* character = loginMgr.GetCharacter(i);
			if (!character->unknown200)
				entries.emplace_back(character);
		}
		if (loginMgr.failedSaves)
		{
			question = QUESTION_ERROR;
			if (edit != nullptr)
				edit->unfocus(false);
			NN_GeneralDialogs_OpenError(IDS_LOAD_FAILED, this);
		}
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"Failed to retrieve available save games\n");
	}

	int highest = 0;
	for (const LoadSaveEntry& entry : entries)
	{
		const wchar_t* name = entry.description.c_str();
		if (wcsncmp(name, saveName.c_str(), saveNameLength) == 0)
		{
			wchar_t* end = nullptr;
			long number = wcstol(name + saveNameLength, &end, 10);
			if (end != nullptr && *end == 0 && number <= 1000000000 && number > highest)
				highest = number;
		}
	}
	nextSaveNumber = highest + 1;

	int count = static_cast<int>(entries.size());
	if (count > ListBox::MAX_ITEMS)
		count = ListBox::MAX_ITEMS;
	descriptionList.count = count;
	timeList.count = count;
	for (int line = 0; line < count; line++)
	{
		descriptionList.set_text(line, entries[line].description.c_str());
		timeList.set_text(line, entries[line].time.c_str());
	}
	if (count - lineCount + 1 <= 1)
	{
		scroll->set_range(0.0f, 1.0f);
		scroll->hide();
	}
	else
	{
		scroll->set_range(0.0f, static_cast<float>(count));
		scroll->show();
	}
}

// An entry's information and description, and the buttons that apply to it:
// an autosave or a restart save (unknown200, unknown201) cannot be written
// over or deleted. -1: none chosen - save, main menu and resume only.
void NN_LoadSave::show_entry(int index)
{
	if (index == -1)
	{
		for (TextControl* data : infoData)
			data->handle_message(TEXT_SET_IDS, IDS_NO_SELECTION, 0);
		if (edit != nullptr)
			edit->clear_text();
		enable(BUTTON_SAVE, true);
		enable(BUTTON_LOAD, false);
		enable(BUTTON_DELETE, false);
		enable(BUTTON_MAIN_MENU, true);
		enable(BUTTON_RESUME, true);
		return;
	}
	if (index >= 0 && index < static_cast<int>(entries.size()))
	{
		CCharacterSet::CharacterInfo* character = entries[index].character;
		wchar_t text[1024];
		const Universe::ISystem* system = Universe::get_system(character->unknown260);
		if (system != nullptr)
			infoData[0]->handle_message(TEXT_SET_IDS, system->get_name(), 0);
		else
			infoData[0]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(L""), 0);
		swprintf(text, 1024, L"%d", character->unknown234);
		infoData[1]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
		swprintf(text, 1024, L"%d", character->unknown270);
		infoData[2]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
		const Archetype::Ship* ship = character->unknown230 ? Archetype::GetShip(character->unknown230) : nullptr;
		if (ship != nullptr)
			infoData[3]->handle_message(TEXT_SET_IDS, ship->idsName, 0);
		else
			infoData[3]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(L""), 0);
		if (edit != nullptr)
			edit->reset_text(AsWide(LoadSave_GetDescription(character)));
		bool special = character->unknown200 || character->unknown201;
		enable(BUTTON_SAVE, !special);
		enable(BUTTON_LOAD, true);
		enable(BUTTON_DELETE, !special);
		enable(BUTTON_MAIN_MENU, true);
		enable(BUTTON_RESUME, true);
		return;
	}
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Invalid index %d for savegame\n", __FILE__,
		__LINE__, index);
}

// The save game of an entry played (Main_SetCharacter), the window closed,
// the screen faded in from black.
void NN_LoadSave::load(int index)
{
	if (index >= 0 && index < static_cast<int>(entries.size()))
	{
		CCharacterSet::CharacterInfo* character = entries[index].character;
		Main_SetCharacter(character->id, character->unknown201);
		close();
		FadeToBlack_FadeIn(true);
		return;
	}
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Invalid index %d for savegame\n", __FILE__,
		__LINE__, index);
}

void NN_LoadSave::update()
{
	WinControl::update();
	if (question != QUESTION_MAIN_MENU)
	{
		// The second list's line wins when the mouse is over both.
		int line = -1;
		if (descriptionList.mouseOver != -1)
			line = descriptionList.mouseOver;
		if (timeList.mouseOver != -1)
			line = timeList.mouseOver;
		descriptionList.set_blink_line(line);
		timeList.set_blink_line(line);
	}
	if (exitRequested)
	{
		exitRequested = false;
		KeyMap_SendEvent(USER_EXIT_GAME, false);
		close();
	}
}

// ---- NN_Confirm --------------------------------------------------------------

class NN_Confirm : public WinControl, private Event::Handler
{
public:
	// No longer a modal dialog; the keys to every window again.
	~NN_Confirm() override
	{
		win3DModalCount--;
		Win3D_SetFocus(nullptr);
	}

	// setup's param: a ConfirmSetup *.
	bool setup(Win3D* parent, MsgArg param) override;
	void draw() override;
	// The text entry's escape and enter (to handle_message).
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// Escape and no answer 0, enter and yes 1.
	bool handle(int event) override;

private:
	// The answer told to the parent, the dialog destroyed.
	void close(int answer)
	{
		if (parent != nullptr)
			parent->handle_command(CONFIRM_ANSWERED, answer, 0);
		release_mouse();
		Win3D_Destroy(this);
	}

	StaticControl* box = nullptr;
	TextControl* text = nullptr;			// the question
	WireButtonControl* yes = nullptr;		// the answer 1
	WireButtonControl* no = nullptr;		// the answer 0
	TextControl* yesText = nullptr;
	TextControl* noText = nullptr;
};

namespace
{
	WINFACTORY<NN_Confirm> confirmFactory("NN_Confirm");
}

// The frame, the question in the setup's style, the yes / no buttons and
// their texts; the keys taken, a modal dialog with the focus.
bool NN_Confirm::setup(Win3D* parent, MsgArg param)
{
	const ConfirmSetup* confirm = reinterpret_cast<const ConfirmSetup*>(param);
	const Vector zero(0.0f, 0.0f, 0.0f);
	const Vector position(-0.018f, 0.0f, -1.0f);
	box = create_static("Confirm_deleteBox", "Interface\\NeuroNet\\Options\\alt-f4window.cmp",
		position + Vector(0.02f, 0.015f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0,
		false, zero);
	text = create_text("Confirm_delTxt", confirm->style, position + Vector(0.025f, 0.05f, 0.0f), nullptr, 0.4f, 0.12f,
		1.0f, IDS_CONFIRM_QUESTION, 1, 0, false);
	text->block->set_wrap(true);
	text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(confirm->text), 0);
	const Vector yesPosition = position - Vector(0.085f, 0.05f, 0.0f);
	const Vector noPosition = position + Vector(0.13f, -0.05f, 0.0f);
	const Vector buttonSize(0.09f, 0.021f, 0.0f);
	yes = create_button("Confirm_delBtnYes", nullptr, yesPosition, buttonSize, false, false, 0, 0, 0);
	no = create_button("Confirm_delBtnNo", nullptr, noPosition, buttonSize, false, false, 0, 0, 0);
	yesText = create_text("Confirm_delBtnYesText", "ButtonText", yesPosition, nullptr, 0.27f, 0.03f, 1.0f, IDS_YES, 1,
		0, false);
	noText = create_text("Confirm_delBtnNoText", "ButtonText", noPosition, nullptr, 0.27f, 0.03f, 1.0f, IDS_NO, 1, 0,
		false);
	zOrder = 110;
	layer = 7;
	add(USER_YES);
	add(USER_NO);
	add(USER_CANCEL);
	add(USER_ENTER);
	Win3D_SetFocus(this);
	win3DModalCount++;
	return WinControl::setup(parent, param);
}

bool NN_Confirm::handle(int event)
{
	switch (event)
	{
	case USER_CANCEL:
	case USER_NO:
		close(0);
		return true;

	case USER_ENTER:
	case USER_YES:
		close(1);
		return true;
	}
	return false;
}

bool NN_Confirm::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == RICHTEXTEDIT_CANCEL || command == RICHTEXTEDIT_ENTER)
		handle_message(command, arg1, arg2);
	return false;
}

// Escape; placed (WIN_VENDOR_SHOW_AT); a button answers.
int NN_Confirm::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case RICHTEXTEDIT_CANCEL:
		handle(USER_CANCEL);
		break;

	case WIN_VENDOR_SHOW_AT:
		set_offset(*reinterpret_cast<const Vector*>(arg1));
		move_to(transform.translation);
		break;

	case WIN_CLICKED:
		if (arg1 == reinterpret_cast<MsgArg>(yes))
			close(1);
		else if (arg1 == reinterpret_cast<MsgArg>(no))
			close(0);
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
				"Invalid button in confirmation dialog\n");
		}
		break;
	}
	return 0;
}

void NN_Confirm::draw()
{
	NeuroNet_FlushControls();
	WinControl::draw();
}

// ---- The functions ---------------------------------------------------------

void LoadSave_Open(int mode)
{
	if (Win3D_FindByType("NN_LoadSave") == nullptr)
	{
		Win3D* window = Win3D_CreateWindow("NN_LoadSave", "NN_LoadSave", nullptr, reinterpret_cast<MsgArg>(&mode));
		if (window != nullptr)
		{
			WinControl* control = window->as_control();
			Vector position(0.0f, 0.0f, 0.0f);
			control->handle_message(WIN_VENDOR_SHOW_AT, reinterpret_cast<MsgArg>(&position), 0);
			control->capture_mouse();
		}
	}
}

Win3D* LoadSave_Confirm(Win3D* parent, const unsigned short* text, const char* style)
{
	ConfirmSetup setup;
	setup.text = text;
	setup.style = style != nullptr ? style : "ConfirmText";
	if (Win3D_FindByType("NN_Confirm") != nullptr)
		return nullptr;
	Win3D* dialog = Win3D_CreateWindow("NN_Confirm", "NN_Confirm", parent, reinterpret_cast<MsgArg>(&setup));
	if (dialog == nullptr)
		return nullptr;
	WinControl* control = dialog->as_control();
	Vector position(0.0f, 0.0f, 0.0f);
	control->handle_message(WIN_VENDOR_SHOW_AT, reinterpret_cast<MsgArg>(&position), 0);
	control->capture_mouse();
	return dialog;
}

void LoadSave_ConfirmDelete(Win3D* parent, const unsigned short* name, const char* style)
{
	wchar_t format[1024];
	wchar_t text[1024];
	LoadResourceString(resourceModule, IDS_ASK_DELETE, format, 1024);
	swprintf(text, 1024, format, AsWide(name));
	LoadSave_Confirm(parent, AsU16(text), style != nullptr ? style : "ConfirmPlayerText");
}

const unsigned short* LoadSave_GetDescription(CCharacterSet::CharacterInfo* character)
{
	if (character->unknown224)
	{
		if (!LoadResourceString(resourceModule, character->unknown224, descriptionText, 256))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Failed to find string resource %d\n",
				__FILE__, __LINE__, character->unknown224);
		}
		return AsU16(descriptionText);
	}
	return AsU16(character->description.c_str());
}
