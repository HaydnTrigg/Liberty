#include <wchar.h>
#include <windows.h>

#include <Common/CSimple.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/FmtStr.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <Server/IServer.h>
#include <x86math/3dMath.h>

#include "cmn/ResourceString.h"
#include "Interface/ButtonControl.h"
#include "Interface/RichTextWin.h"
#include "Interface/TextControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "cmn/Mouse.h"
#include "cmn/Timing.h"
#include "cmn/WString.h"
#include "gf/NavBar.h"
#include "network/ServerConnect.h"
#include "nn/NN_Buttons.h"
#include "nn/NN_MissionMessage.h"
#include "nn/NN_Pause.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/GameObject.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * nn/NN_MissionMessage.cpp
 *
 * The neural net's mission message window: a frame with a title, a rich text
 * and buttons, in one of two modes. The server's pop-up dialog
 * (MissionMessage_ShowPopUp: a title, a text and the buttons - 1 yes, 2 no,
 * 4 later, 8 ok) pauses the game in space and sends the button chosen back
 * (IServer::PopUpDialog). The scan notification (MissionMessage_ScanNotify):
 * a ship's scan found the player's cargo of a good - the title is the
 * scanning ship's pilot, the buttons drop the cargo or cancel; it closes
 * after 20 s or when the ship is gone or hostile.
 */

namespace
{
	// The window's modes.
	enum
	{
		MESSAGE_SCAN	= 4,		// a scan found the player's cargo
		MESSAGE_POPUP	= 6			// the server's pop-up dialog
	};

	// The pop-up dialog's buttons (missionButtons; IServer::PopUpDialog's
	// answer).
	enum
	{
		POPUP_YES	= 1,
		POPUP_NO	= 2,
		POPUP_LATER	= 4,
		POPUP_OK	= 8
	};

	// The time a scan's message stays open.
	const float SCAN_MESSAGE_TIME = 20.0f;

	class NeuroNetMissionMessage : public WinControl
	{
	public:
		NeuroNetMissionMessage();
		~NeuroNetMissionMessage() override;

		bool setup(Win3D* owner, MsgArg param) override;
		void update() override;
		void draw() override;
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

		bool mouseShown;				// Pause_Suspend's answer
		// (Only the buttons of the window's mode are created.)
		ButtonControl* closeButton = nullptr;
		TextControl* title;
		RichTextWin* text;
		WireButtonControl* dropCargoButton = nullptr;	// the scan's buttons
		TextControl* dropCargoText;
		WireButtonControl* cancelButton = nullptr;
		TextControl* cancelText;
		WireButtonControl* yesButton = nullptr;		// the pop-up dialog's buttons
		WireButtonControl* noButton = nullptr;
		WireButtonControl* laterButton = nullptr;
		WireButtonControl* okButton = nullptr;
		int mode;							// missionMessageMode when it opened
		float timer;						// the scan's message: the time open
		bool suspended;						// the window paused the game
	};

	WINFACTORY<NeuroNetMissionMessage> factory("NeuroNetMissionMessage");

	// What the next window shows: the text, the pop-up dialog's title and
	// buttons, the scanning ship and the good it found.
	FmtStr missionText;
	FmtStr missionTitle;
	unsigned int missionButtons;
	unsigned int scanObjectID;
	unsigned int scanGood;

	NeuroNetMissionMessage* missionMessageWindow = nullptr;	// the open window
	int missionMessageMode = 0;								// the mode of the window opened next

	// The window opened in the mode (the open one closed first).
	void OpenWindow(int mode)
	{
		MissionMessage_Close();
		missionMessageMode = mode;
		Win3D_CreateWindow("NeuroNetMissionMessage", "NeuroNetMissionMessage", nullptr, 0);
	}
}

void MissionMessage_Close()
{
	if (missionMessageWindow != nullptr)
	{
		neuroNetDialogOpen = false;
		Win3D_Destroy(missionMessageWindow);
	}
}

void MissionMessage_ScanNotify(unsigned int object, unsigned int good)
{
	scanObjectID = object;
	scanGood = good;

	// The count of the good in the player's cargo.
	int count = 0;
	for (const EquipDesc& item : Player_GetEquipment()->equip)
	{
		if (Arch2Good(item.get_arch_id()) == good)
		{
			count = item.get_count();
			break;
		}
	}

	FmtStr message;
	message.begin_mad_lib(0x51E);
	message.append_good(scanGood);
	message.append_string(0x3CA);
	message.append_int(count);
	message.append_string(0x3CB);
	message.end_mad_lib();

	missionText = message;
	OpenWindow(MESSAGE_SCAN);
}

void MissionMessage_ShowPopUp(const FmtStr& title, const FmtStr& text, unsigned int buttons)
{
	missionTitle = title;
	missionButtons = buttons;
	if (openMainButton != nullptr)
		openMainButton->close();
	missionText = text;
	OpenWindow(MESSAGE_POPUP);
}

NeuroNetMissionMessage::NeuroNetMissionMessage()
{
	missionMessageWindow = this;
	timer = 0.0f;
	suspended = false;
}

NeuroNetMissionMessage::~NeuroNetMissionMessage()
{
	missionMessageWindow = nullptr;
	if (suspended)
	{
		suspended = false;
		Pause_Resume(mouseShown);
	}
}

bool NeuroNetMissionMessage::setup(Win3D* owner, MsgArg param)
{
	mode = missionMessageMode;
	set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", nullptr);
	size.set(&object);

	if (mode == MESSAGE_POPUP)
	{
		// The game paused in space; the mouse shown.
		if (!Player_InBase())
		{
			mouseShown = Pause_Suspend();
			suspended = true;
		}
		neuroNetDialogOpen = true;
		Mouse_SetEnabled(true);
		Mouse_SetCursor("Arrow", false);
	}

	layer = 6;
	zOrder = 1;

	if (mode != MESSAGE_POPUP)
	{
		closeButton = create_button_control("MissionCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr,
			"ui_select_item", nullptr, Vector(0.401f, 0.237f, 0.0f), nullptr, Vector(0.018f, 0.018f, 0.0f), false,
			false, false, false, IDS_CLOSE, 0, 0);
	}

	title = create_text("MissionMessageTitle", "PageHeader", Vector(-0.417f, 0.258f, 0.0f), nullptr, 0.837f, 0.06f,
		1.5f, mode == MESSAGE_SCAN ? 0 : 0x412, 1, 0, true);

	if (mode == MESSAGE_POPUP)
	{
		missionTitle.sprintf(neuroNetText, neuroNetBufferSize);
		CharUpperW(NeuroNet_Text());
		title->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(neuroNetText), 0);

		if (missionButtons & POPUP_YES)
		{
			yesButton = create_button("MMYesButton", "ui_select_item", Vector(-0.23f, -0.209f, 0.0f),
				Vector(0.1f, 0.026f, 0.0f), false, false, 0x335, 0, 0);
			create_text("MMYesText", "ButtonText", Vector(-0.33f, -0.187f, 0.0f), nullptr, 0.198f, 0.03f, 1.9f, IDS_YES,
				1, 0, true);
		}
		if (missionButtons & POPUP_NO)
		{
			noButton = create_button("MMNoButton", "ui_select_item", Vector(0.0f, -0.209f, 0.0f),
				Vector(0.1f, 0.026f, 0.0f), false, false, 0x336, 0, 0);
			create_text("MMNoText", "ButtonText", Vector(-0.098f, -0.187f, 0.0f), nullptr, 0.198f, 0.03f, 1.9f, IDS_NO,
				1, 0, true);
		}
		if (missionButtons & POPUP_LATER)
		{
			laterButton = create_button("MMLaterButton", "ui_select_item", Vector(0.23f, -0.209f, 0.0f),
				Vector(0.1f, 0.026f, 0.0f), false, false, 0x337, 0, 0);
			create_text("MMLaterText", "ButtonText", Vector(0.132f, -0.187f, 0.0f), nullptr, 0.198f, 0.03f, 1.9f,
				0x622, 1, 0, true);
		}
		if (missionButtons & POPUP_OK)
		{
			closeButton = create_button_control("MissionCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db",
				nullptr, "ui_select_item", nullptr, Vector(0.401f, 0.237f, 0.0f), nullptr, Vector(0.018f, 0.018f, 0.0f),
				false, false, false, false, IDS_CLOSE, 0, 0);
			okButton = create_button("MMOkButton", "ui_select_item", Vector(-0.012f, -0.209f, 0.0f),
				Vector(0.1f, 0.026f, 0.0f), false, false, 0, 0, 0);
			create_text("MMOkText", "ButtonText", Vector(-0.109f, -0.187f, 0.0f), nullptr, 0.195f, 0.03f, 1.9f, IDS_OK,
				1, 0, true);
		}
	}

	if (mode == MESSAGE_SCAN)
	{
		dropCargoButton = create_button("DropCargoButton", "ui_select_item", Vector(-0.184f, -0.209f, 0.0f),
			Vector(0.133f, 0.026f, 0.0f), false, false, 0x338, 0, 0);
		dropCargoText = create_text("DropCargoText", "ButtonText", Vector(-0.313f, -0.187f, 0.0f), nullptr, 0.26f,
			0.03f, 1.9f, 0x51F, 1, 0, true);
		cancelButton = create_button("DCCancelButton", "ui_select_item", Vector(0.18f, -0.209f, 0.0f),
			Vector(0.133f, 0.026f, 0.0f), false, false, 0x63E, 0, 0);
		cancelText = create_text("DCCancelText", "ButtonText", Vector(0.05f, -0.187f, 0.0f), nullptr, 0.26f, 0.03f,
			1.9f, 0x63D, 1, 0, true);

		// The title: the scanning ship's pilot.
		GameObject* scanner = ObjDB_FindByID(scanObjectID, OBJDB_ANY);
		if (scanner != nullptr)
		{
			CSimple* simple = CSimple::cast(scanner);
			if (simple != nullptr)
			{
				WString name;
				Ship_GetPilotName(simple, name);
				if (!name.empty())
				{
					wcscpy(NeuroNet_Text(), name.str);
					title->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(neuroNetText), 0);
				}
			}
		}
	}

	text = create_rich_text("MissionMessageText", 0.77f, 0.37f, Vector(-0.39f, 0.276f, -1.288f), true);
	missionText.sprintf(neuroNetText, neuroNetBufferSize);
	const wchar_t* chars = NeuroNet_Text();
	RenderDisplayList list;
	list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	RichText_Read(chars, wcslen(chars), list, false);
	text->set_scroll(0, 0);
	text->clear();
	text->append(list);

	set_offset(Vector(0.0f, 0.076f, -1.288f));
	move_to(transform.translation);
	NeuroNet_CloseWindow();
	NavBar_ResumePendingEntry(true);
	return WinControl::setup(owner, param);
}

void NeuroNetMissionMessage::update()
{
	WinControl::update();

	// Closed when a main button's or a vendor's window opens, unless the
	// window paused the game (the pop-up dialog answered "later").
	if (!suspended && (NeuroNet_IsWindowOpen() || NavBar_IsVendorOpen()))
	{
		if (mode == MESSAGE_POPUP)
			g_pServer->PopUpDialog(clientID, POPUP_LATER);
		Win3D_Destroy(this);
		return;
	}

	// The scan's message: closed after its time, at once when the scanning
	// ship is gone or hostile.
	if (mode == MESSAGE_SCAN)
	{
		GameObject* player = Space_GetPlayer();
		GameObject* scanner = ObjDB_FindByID(scanObjectID, OBJDB_ANY);
		if (scanner == nullptr || player == nullptr || CSimple::cast(scanner) == nullptr ||
			NeuroNet_GetAttitude(player, scanner) == -1)
		{
			timer = SCAN_MESSAGE_TIME;
		}
		timer += Timing_GetDelta();
		if (timer > SCAN_MESSAGE_TIME)
			Win3D_Destroy(this);
	}
}

void NeuroNetMissionMessage::draw()
{
	if (Mouse_IsEnabled())
		WinControl::draw();
}

int NeuroNetMissionMessage::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message != WIN_CLICKED)
		return 0;

	// Drop the cargo: the player's ship jettisons all of the good.
	if (arg1 == reinterpret_cast<MsgArg>(dropCargoButton))
	{
		unsigned int arch = Good2Arch(scanGood);
		if (arch != 0)
		{
			const EquipDesc* item = Player_FindCargo(arch);
			GameObject* player = Space_GetPlayer();
			if (item != nullptr && !item->is_equipped() && player != nullptr)
				player->jettison_cargo(item->get_id(), item->get_count(), clientID);
		}
		Win3D_Destroy(this);
		return 1;
	}
	if (arg1 == reinterpret_cast<MsgArg>(cancelButton))
	{
		Win3D_Destroy(this);
		return 1;
	}

	// The pop-up dialog's answers.
	unsigned int answer = 0;
	if (arg1 == reinterpret_cast<MsgArg>(yesButton))
		answer = POPUP_YES;
	else if (arg1 == reinterpret_cast<MsgArg>(noButton))
		answer = POPUP_NO;
	else if (arg1 == reinterpret_cast<MsgArg>(laterButton))
		answer = POPUP_LATER;
	else if (arg1 == reinterpret_cast<MsgArg>(closeButton) || arg1 == reinterpret_cast<MsgArg>(okButton))
		answer = missionMessageMode == MESSAGE_POPUP ? POPUP_OK : 0;
	else
		return 0;

	if (answer != 0)
		g_pServer->PopUpDialog(clientID, answer);
	neuroNetDialogOpen = false;
	Win3D_Destroy(this);
	return 1;
}
