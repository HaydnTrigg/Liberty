#include <wchar.h>

#include <string>

#include <Common/Archetype.h>
#include <Common/ID_String.h>
#include <Common/JustifyNode.h>
#include <Common/NewChar.h>
#include <Common/ParagraphNode.h>
#include <Common/RDLRefNode.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <Common/TextNode.h>
#include <DACOM/FDump.h>
#include <EngBase/AnimTypes.h>
#include <x86math/3dMath.h>

#include "LoginMgr.h"
#include "cmn/EngineCamera.h"
#include "cmn/Timing.h"
#include "nn/NN_Chat.h"
#include "nn/NN_GeneralDialogs.h"
#include "nn/ToolTip.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/Intro.h"
#include "Interface/KeyMap.h"
#include "Interface/PagePilotSelect.h"
#include "Interface/RichTextEditWin.h"
#include "Interface/RichTextWin.h"
#include "Interface/TextMsgButton.h"
#include "Interface/UIWin.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"

/*
 * Interface/CharCreate.cpp
 *
 * The page a new character is named on (PagePilotSelect): the starting
 * base, money and ship of the package chosen before, the pilot's character
 * and a name to type. The page slides in, and out again when it is left -
 * back (the cancel key, the Back button) or on with the character made (the
 * enter key, the Select Ship button).
 */

namespace
{
	// The page's texts: the tool tips (string resources) and the infocards.
	const unsigned int IDS_NAME_TIP = 0xAD8;			// "Character Name"
	const unsigned int IDS_BACK_TIP = 0xADC;			// "Select another Character"
	const unsigned int IDS_SELECT_TIP = 0xADD;			// "Create this character"
	const unsigned int IDS_NAME_IN_USE = 0x738;			// the error: the name is taken on the server
	const unsigned int IDS_BACK = 0x60029;
	const unsigned int IDS_SELECT = 0x60028;
	const unsigned int IDS_NAME_LABEL = 0x6006C;
	const unsigned int IDS_BASE_HEADING = 0x6006B;
	const unsigned int IDS_SHIP_HEADING = 0x6006E;
	const unsigned int IDS_LOADOUT_HEADING = 0x6006A;
	const unsigned int IDS_MONEY_HEADING = 0x60063;
	const unsigned int IDS_TITLE = 0x60034;

	// The characters a name cannot have (the terminator too).
	const wchar_t invalidChars[] = L" \t\r\n";

	// The name "higeneko" is replaced by this one (hi-ge-ne-ko in hiragana).
	const wchar_t higeneko[] = { 0x3072, 0x3052, 0x306D, 0x3053, 0 };

	// The character's name as a wide string.
	wchar_t* CharacterName(SCreateCharacterInfo* info)
	{
		return reinterpret_cast<wchar_t*>(info->name);
	}

	// The name typed taken into the character.
	void ReadName(UITextEdit* edit, SCreateCharacterInfo* info)
	{
		wchar_t* name = CharacterName(info);
		edit->get_text(name, _countof(info->name));
		if (wcscmp(name, L"higeneko") == 0)
		{
			wcscpy(name, higeneko);
			edit->reset_text(name);
		}
	}

	// An infocard as one of the page's texts: without the paragraph break at
	// its end.
	void ReadText(unsigned int ids, RenderDisplayList& list)
	{
		list.nodes.clear();
		RichText_ReadInfocard(ids, list);
		RichText_RemoveLastParagraph(list);
	}

	// A character's animations started, looped.
	void PlayAnimations(EngineCharacter& character, const std::vector<std::string>& names)
	{
		for (const std::string& name : names)
		{
			character.play(name.c_str(), 0.0f, 0.0f, 1.0f, Animation::LOOP);
		}
	}

	// A character's animations played from their start: started, moved on by
	// a tenth of a second, stopped and started again.
	void RestartAnimations(EngineCharacter& character, const std::vector<std::string>& names)
	{
		PlayAnimations(character, names);
		character.advance(0.1f);
		character.stop();
		PlayAnimations(character, names);
	}
}

// The page's description is the loader's, which is constructed after the
// base.
PagePilotSelect::PagePilotSelect(NewCharacter* character) : MasterWin(nullptr), info(&character->info),
	faction(&character->faction)
{
	desc = loader.get_page();
	nextState = 0;
}

PagePilotSelect::~PagePilotSelect()
{
}

int PagePilotSelect::get_next()
{
	return nextState;
}

bool PagePilotSelect::load(const char* filename)
{
	if (loader.load(filename))
	{
		setup(nullptr, 0);
		return true;
	}
	return false;
}

bool PagePilotSelect::is_done()
{
	return nextState != 0;
}

void PagePilotSelect::on_close()
{
	Event::Handler::remove(USER_CANCEL);
	MasterWin::on_close();
}

bool PagePilotSelect::setup(Win3D* parent, MsgArg param)
{
	MasterWin::setup(parent, 0);
	nextState = 0;

	dataFrame = find("DataFrame");
	baseCostume = find("BaseCostume");
	back = find("Back");
	selectShip = find("SelectShip");
	characterName = find("CharacterName");
	startingDesc = find("StartingDesc");
	title = find("Title");
	nameLabel = find("NameLabel");
	Event::Handler::add(USER_CANCEL);

	characterName->get_tool_tip()->ids = IDS_NAME_TIP;
	back->get_tool_tip()->ids = IDS_BACK_TIP;
	selectShip->get_tool_tip()->ids = IDS_SELECT_TIP;

	ReadText(IDS_BACK, backText);
	ReadText(IDS_SELECT, selectText);
	ReadText(IDS_NAME_LABEL, nameLabelText);
	ReadText(IDS_BASE_HEADING, baseHeading);
	ReadText(IDS_SHIP_HEADING, shipHeading);
	ReadText(IDS_LOADOUT_HEADING, loadoutHeading);
	ReadText(IDS_MONEY_HEADING, moneyHeading);
	ReadText(IDS_TITLE, titleText);

	nameLabel->append(JustifyNode(JUSTIFY_CENTER));
	nameLabel->append(StyleNode(RICHTEXT_TEXT_STYLE));
	nameLabel->append(RDLRefNode(nameLabelText));

	title->clear();
	title->append(StyleNode(RICHTEXT_TITLE_STYLE));
	title->append(RDLRefNode(titleText));

	// The character's camera sees as much per pixel as the interface's.
	baseCostume->distance = -6.0f;
	baseCostume->floorHeight = -0.9f;
	int width = interfaceCamera.get_pane()->x1 - interfaceCamera.get_pane()->x0;
	EngineCamera& camera = baseCostume->camera;
	const ViewRect* pane = camera.get_pane();
	camera.set_fovx((pane->x1 - pane->x0) * interfaceCamera.get_fovx() / width);
	camera.set_clip(1.0f, 100.0f);

	back->text.nodes.clear();
	back->text.nodes.push_back(RDLRefNode(backText));
	back->rebuild();

	startingDesc->set_auto_scroll_bar(true);
	update_text(true);

	characterName->focus();
	characterName->set_max_length(_countof(info->name) - 1);
	characterName->add_invalid_chars(invalidChars, _countof(invalidChars));
	characterName->set_use_style(true);
	characterName->get_style().nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	characterName->get_prefix().nodes.push_back(JustifyNode(JUSTIFY_CENTER));
	characterName->get_prefix().nodes.push_back(TextNode(reinterpret_cast<const unsigned short*>(L" "), -1));
	characterName->set_outline(true);
	characterName->set_outline_color(colorLightBlueAlpha);
	characterName->set_vertical_align(RICHTEXT_ALIGN_CENTER);
	characterName->set_wrap(false);

	time = -1.0;
	choice = 0;
	closing = false;
	framePosition = dataFrame->transform.get_position();

	characterName->hide();
	baseCostume->hide();
	nameLabel->hide();
	startingDesc->hide();
	title->hide();
	back->set_frozen(true);
	selectShip->set_frozen(true);
	return true;
}

void PagePilotSelect::update_text(bool costume)
{
	characterName->reset_text(CharacterName(info));

	startingDesc->clear();
	startingDesc->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
	startingDesc->append(RDLRefNode(baseHeading));
	startingDesc->append(ParagraphNode());
	startingDesc->append(StyleNode(RICHTEXT_TEXT_STYLE));
	startingDesc->append(JustifyNode(JUSTIFY_CENTER));
	startingDesc->append(RDLRefNode(Chat_GetBaseName(info->base)));
	startingDesc->append(ParagraphNode());
	startingDesc->append(ParagraphNode());

	const NewChar::Package* package = NewChar::TheDB->find_package(info->package);
	if (package != nullptr)
	{
		startingDesc->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
		startingDesc->append(RDLRefNode(moneyHeading));
		startingDesc->append(ParagraphNode());
		startingDesc->append(StyleNode(RICHTEXT_TEXT_STYLE));
		startingDesc->append(JustifyNode(JUSTIFY_CENTER));
		std::wstring money = std::to_wstring(package->money);
		startingDesc->append(TextNode(reinterpret_cast<const unsigned short*>(money.c_str()), -1));
		startingDesc->append(ParagraphNode());
		startingDesc->append(ParagraphNode());

		startingDesc->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
		startingDesc->append(RDLRefNode(shipHeading));
		startingDesc->append(ParagraphNode());
		startingDesc->append(StyleNode(RICHTEXT_TEXT_STYLE));
		startingDesc->append(JustifyNode(JUSTIFY_CENTER));
		startingDesc->append(RDLRefNode(Chat_GetShipName(Archetype::GetShipID(ID_String(package->ship.c_str())))));
		startingDesc->append(ParagraphNode());
		startingDesc->append(ParagraphNode());

		packageText.nodes.clear();
		if (RichText_ReadInfocard(package->stridDesc, packageText))
		{
			startingDesc->append(StyleNode(RICHTEXT_TEXT_STYLE));
			startingDesc->append(JustifyNode(JUSTIFY_LEFT));
			startingDesc->append(RDLRefNode(packageText));
		}
	}

	if (costume)
	{
		const NewChar::Pilot* pilot = NewChar::TheDB->find_pilot(info->pilot);
		if (pilot != nullptr)
		{
			baseCostume->set_costume(pilot->baseCostume.c_str());
			RestartAnimations(baseCostume->character, pilot->bodyAnims);
		}
		else
		{
			GENERAL_WARNING("Failed to retrieve pilot information.\n");
		}
	}
}

void PagePilotSelect::create()
{
	ReadName(characterName, info);
	if (info->name[0] == 0)
	{
		return;
	}

	// The page closes when the server took the character, or did not answer.
	switch (loginMgr.CreateNewCharacter(*info))
	{
		case ANSWER_RECEIVED:
			choice = 1;
			closing = true;
			slide_out();
			break;

		case CREATE_NAME_TAKEN:
			NN_GeneralDialogs_ShowError(IDS_NAME_IN_USE, false, nullptr);
			break;

		default:
			choice = 2;
			closing = true;
			slide_out();
			break;
	}
}

bool PagePilotSelect::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == TEXTMSGBUTTON_CLICKED)
	{
		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
		ReadName(characterName, info);
		switch (arg1)
		{
			case TEXTMSGBUTTON_BACK:
				choice = -1;
				slide_out();
				return true;

			case TEXTMSGBUTTON_NEXT:
				create();
				return true;
		}
		return false;
	}

	switch (command)
	{
		case RICHTEXTEDIT_CANCEL:
			choice = -1;
			slide_out();
			return true;

		case RICHTEXTEDIT_ENTER:
			create();
			return true;
	}
	return false;
}

bool PagePilotSelect::handle(int event)
{
	if (event == USER_CANCEL)
	{
		choice = -1;
		slide_out();
		return true;
	}
	return MasterWin::handle(event);
}

bool PagePilotSelect::on_mouse_button(const WinEvent* event)
{
	if (event->type == WINEVENT_PRESSED)
	{
		characterName->unfocus(false);
		if (characterName->hit_test(Win3D_GetMousePosition()))
		{
			characterName->focus();
		}
	}
	return false;
}

void PagePilotSelect::update()
{
	selectShip->active = characterName->has_text();
	selectShip->enabled = selectShip->active;

	// Sliding in: the buttons from the sides, the frame from above.
	if (time <= 1.0 && !closing)
	{
		float dt = static_cast<float>(Timing_GetDelta());
		if (dt < 0.5)
		{
			time += dt * 1.5;
		}
		if (time < 0.0)
		{
			Vector left(static_cast<float>(time), 0.0f, 0.0f);
			Vector right(static_cast<float>(-time), 0.0f, 0.0f);
			Vector down(0.0f, static_cast<float>(time), 0.0f);
			back->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&left), 0);
			selectShip->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&right), 0);
			dataFrame->move_to(framePosition + down);
		}
		else
		{
			Vector none(0.0f, 0.0f, 0.0f);
			back->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&none), 0);
			selectShip->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&none), 0);
			dataFrame->move_to(framePosition);
			characterName->show();
			baseCostume->show();
			nameLabel->show();
			startingDesc->show();
			title->show();
			back->set_frozen(false);
			selectShip->set_frozen(false);
			characterName->set_has_tip(true);
			back->set_has_tip(true);
			selectShip->set_has_tip(true);
			time = 2.0;
		}
		if (time > -0.8 && time < -0.1)
		{
			InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		}
	}

	// Sliding out; then where the intro goes.
	if (closing && choice != 0)
	{
		time -= Timing_GetDelta() * 1.5;
		Vector left(static_cast<float>(time), 0.0f, 0.0f);
		Vector right(static_cast<float>(-time), 0.0f, 0.0f);
		Vector down(0.0f, static_cast<float>(time), 0.0f);
		back->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&left), 0);
		selectShip->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&right), 0);
		dataFrame->move_to(framePosition + down);
		if (time <= -0.9)
		{
			switch (choice)
			{
				case 2:
					nextState = INTRO_SERVERS;
					break;

				case 3:		// (nothing sets it)
					NN_GeneralDialogs_ShowError(IDS_NAME_IN_USE, false, nullptr);
					[[fallthrough]];
				case -1:
				case 1:
					nextState = INTRO_CHARACTER_MADE;
					break;
			}
			closing = false;
		}
	}

	MasterWin::update();
}

void PagePilotSelect::slide_out()
{
	closing = true;
	time = 0.0;
	characterName->hide();
	baseCostume->hide();
	nameLabel->hide();
	startingDesc->hide();
	title->hide();
	back->enabled = false;
	selectShip->enabled = false;
	back->set_frozen(true);
	selectShip->set_frozen(true);
	characterName->set_has_tip(false);
	back->set_has_tip(false);
	selectShip->set_has_tip(false);
	InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
}
