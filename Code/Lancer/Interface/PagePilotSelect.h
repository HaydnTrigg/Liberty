#pragma once

#ifndef LANCER_INTERFACE_PAGEPILOTSELECT_H
#define LANCER_INTERFACE_PAGEPILOTSELECT_H

#include <Common/RenderDisplayList.h>
#include <Server/FLNetTypes.h>
#include <x86math/3dMath.h>

#include "Interface/UIPage.h"

/*
 * Interface/PagePilotSelect.h
 *
 * The page a new character is named on (Interface/CharCreate.cpp; the class
 * name is the shipped one): the faction's base, package and pilot shown, the
 * name typed, the character made by the server. Interface/Intro.cpp has the
 * one page, loads it and asks it where to go next.
 */

struct UIRichTextWin;
struct UITextEdit;
struct UITextMsgButton;
struct UIWinDeform;
struct Win3D;
struct WinEvent;

// The character the page is filled in for (the intro's).
struct NewCharacter
{
	SCreateCharacterInfo info;
	int faction;						// the index of CLoginMgr::GetNewCharacters' faction it is made from
};

class PagePilotSelect : public UIPage::MasterWin
{
public:
	PagePilotSelect(NewCharacter* character);
	~PagePilotSelect() override;

	// The set-up: the page's windows, the texts, the character's view and the
	// name's edit control.
	bool setup(Win3D* parent, MsgArg param) override;
	void on_close() override;
	// Every frame: the page slides in and out.
	void update() override;
	// The name's edit control takes the keys when clicked.
	bool on_mouse_button(const WinEvent* event) override;
	// What the page's controls tell it.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	// Event::Handler: the cancel key - back.
	bool handle(int event) override;

	int get_next();									// the intro's next state (0: the page is still up)
	bool load(const char* filename);				// the page's description read, the page set up
	bool is_done();

	// The name and the description shown: the base, the package's money,
	// ship and equipment; with costume the character's costume too.
	void update_text(bool costume);

	// The character made of the name typed (nothing without one); the page
	// closes when the server took it.
	void create();

	void slide_out();								// the page starts to slide out

	UIPage::PageLoader loader;
	int nextState;						// 0: the page is up; 5: choice 2; 8: choice -1 or 1
	SCreateCharacterInfo* info;
	int* faction;						// NewCharacter::faction
	RenderDisplayList backText;			// infocard 0x60029
	RenderDisplayList selectText;		// infocard 0x60028
	double time;						// the slide's (-1: before the first frame; 1: in place)
	bool closing;						// slides out
	int choice;							// what closed the page (-1: back; 1 / 2: CreateNewCharacter's result)
	Vector unknownE8;
	Vector framePosition;				// the frame's place on the page
	UIPage::WinPtr<Win3D> dataFrame;	// "DataFrame" (a UIWinObject)
	UIPage::WinPtr<UIWinDeform> baseCostume;			// "BaseCostume"
	UIPage::WinPtr<UITextMsgButton> back;				// "Back"
	UIPage::WinPtr<UITextMsgButton> selectShip;			// "SelectShip"
	UIPage::WinPtr<UITextEdit> characterName;			// "CharacterName"
	UIPage::WinPtr<UIRichTextWin> startingDesc;			// "StartingDesc"
	UIPage::WinPtr<UIRichTextWin> title;				// "Title"
	UIPage::WinPtr<UIRichTextWin> nameLabel;			// "NameLabel"
	RenderDisplayList unknown120;
	RenderDisplayList nameLabelText;	// infocard 0x6006C
	RenderDisplayList baseHeading;		// infocard 0x6006B
	RenderDisplayList shipHeading;		// infocard 0x6006E
	RenderDisplayList loadoutHeading;	// infocard 0x6006A (read, not shown)
	RenderDisplayList moneyHeading;		// infocard 0x60063
	RenderDisplayList packageText;		// the package's infocard
	RenderDisplayList titleText;		// infocard 0x60034
};

#endif // LANCER_INTERFACE_PAGEPILOTSELECT_H
