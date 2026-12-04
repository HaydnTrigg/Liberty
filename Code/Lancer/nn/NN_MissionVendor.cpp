#include <stdio.h>
#include <wchar.h>

#include <iterator>

#include <Common/FmtStr.h>
#include <Common/MissionVendorAcceptance.h>
#include <Common/MissionVendorProperties.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <DALib/DALib.h>
#include <Server/IServer.h>
#include <Shading/IMaterialLibrary.h>

#include "cmn/MiscUtil.h"
#include "cmn/SwappedMaterial.h"
#include "gf/LocationController.h"
#include "gf/MirrorDatabase.h"
#include "gf/NavBar.h"
#include "gf/RoomControl.h"
#include "Interface/ButtonControl.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "network/ServerConnect.h"
#include "nn/KnowledgeMap.h"
#include "nn/MissionVendor.h"
#include "nn/Player.h"

/*
 * nn/NN_MissionVendor.cpp
 *
 * The base's mission vendor window of the neural net (nn/NN_NewsVendor.cpp's
 * sibling): the missions offered in five rows (an icon, its frame, a box, the
 * destination, the title, the reward) with a scroll bar, the mission chosen
 * (its destination, title, reward and text, and on the video screen its
 * type's icon texture on MV_vidmaterial) and the accept button. Accepting
 * asks the server (IServer::MissionResponse); its answer
 * (MissionVendor_Acceptance) closes the window or shows why not. Without
 * missions only the reason is shown.
 */

unsigned int missionVendorWhyEmpty = 0;

namespace
{
	// The rows of the list.
	const int ROW_COUNT = 5;

	// The string resources of the window.
	const unsigned int IDS_CLOSE_TIP = 0x72E;
	const unsigned int IDS_TITLE = 0x72B;
	const unsigned int IDS_ACCEPT = 0x3E9;
	const unsigned int IDS_ACCEPT_TIP = 0x331;
	const unsigned int IDS_ROW_TIP = 0x72C;
	const unsigned int IDS_NO_MISSION_CHOSEN = 0x72F;
	const unsigned int IDS_REWARD = 0x732;			// the reward with the credits
	const unsigned int IDS_NO_REWARD = 0x741;

	// Why there are no missions: the player has no ship, the server's reason
	// (GFMISSIONVENDORWHYEMPTY: 1 - 3), or none known.
	const unsigned int IDS_EMPTY_NO_SHIP = 0x3B0;
	const unsigned int IDS_EMPTY_REASON1 = 0x384;
	const unsigned int IDS_EMPTY_REASON2 = 0x385;
	const unsigned int IDS_EMPTY_REASON3 = 0x386;
	const unsigned int IDS_EMPTY = 0x3D0;

	// The missions' tool tips (string resources) by type.
	const unsigned int MISSION_TIPS[] = { 0, 0x32FA, 0x32FB, 0x32FC, 0x32FD, 0x32FE, 0x32FF };

	// The icon models of the mission types (0: none).
	const char* const MISSION_ICONS[] =
	{
		"Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
		"Interface\\NeuroNet\\MissionVendor\\MV_missiondestroy.3db",
		"Interface\\NeuroNet\\MissionVendor\\MV_missiondestroyinstall.3db",
		"Interface\\NeuroNet\\MissionVendor\\MV_missionassassinate.3db",
		"Interface\\NeuroNet\\MissionVendor\\MV_missiondestroycontra.3db",
		"Interface\\NeuroNet\\MissionVendor\\MV_missionbounty.3db",
		"Interface\\NeuroNet\\MissionVendor\\MV_missionretrieve.3db"
	};

	// The draw orders of the window's parts: the background, the controls, the
	// row under the mouse, the row of the mission shown, the text.
	const unsigned int ORDER_BACKGROUND = 99;
	const unsigned int ORDER_CONTROLS = 100;
	const unsigned int ORDER_HOVER = 101;
	const unsigned int ORDER_SELECTED = 102;
	const unsigned int ORDER_TEXT = 103;

	WINFACTORY<NN_MissionVendor> factory("NN_MissionVendor");

	// The reward of a mission ("%d credits", or none) written into the buffer.
	void FormatReward(const MissionVendorProperties& mission, wchar_t* buffer, int count)
	{
		FmtStr reward;
		if (mission.reward != 0)
		{
			reward.begin_mad_lib(IDS_REWARD);
			reward.append_int(mission.reward);
		}
		else
		{
			reward.begin_mad_lib(IDS_NO_REWARD);
		}
		reward.end_mad_lib();
		reward.sprintf(reinterpret_cast<unsigned short*>(buffer), count);
	}

	// A text as the rich text window's only content, in the text style, at the
	// top.
	void ShowText(RichTextWin* window, const wchar_t* text)
	{
		RenderDisplayList list;
		list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
		RichText_Read(text, static_cast<unsigned int>(wcslen(text)), list, false);
		window->clear();
		window->append(list);
		window->set_scroll(0, 0);
	}
}

NN_MissionVendor::NN_MissionVendor()
{
	callback = nullptr;
	user = nullptr;
	closing = false;
	// (Not set as shipped: the destructor released an undefined library
	// when the window was closed without missions - BUGS.md.)
	materials = -1;
	firstRow = 0;
	unknown374 = 0;
	selected = 0;
	missions = nullptr;
	missionCount = 0;
	clear_video();
	hoverRow = -1;
	selectedRow = 0;
	noMissions = false;
}

NN_MissionVendor::~NN_MissionVendor()
{
	text.destroy();
	delete[] missions;
	release_video();
	DALib::MaterialLib->free_library(materials);
	materials = -1;
}

bool NN_MissionVendor::setup(Win3D* parent, MsgArg param)
{
	char name[256];

	size = Vector(0.43f, 0.3f, 0.0f);
	mouseAreaOffset = Vector(0.0f, 0.033f, -1.0f);
	position = Vector(0.0f, -0.1f, -1.498f);
	const Vector zero(0.0f, 0.0f, 0.0f);
	background = create_static("MissionVendorBackground", "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp",
		position, nullptr, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
	closeButton = create_button_control("MissionVendorCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr,
		"ui_select_item", nullptr, position + Vector(0.584f, 0.455f, 0.0f), nullptr, Vector(0.025f, 0.025f, 0.0f),
		false, false, false, false, IDS_CLOSE_TIP, 0, 0);
	title = create_text("MissionVendorTitle", "PageHeader", position + Vector(-0.6f, 0.486f, 0.0f), nullptr, 1.2f,
		0.03f, 2.0f, IDS_TITLE, 1, 0, true);

	const unsigned int base = locationController.get_current_room()->base;
	MirrorDatabase<MissionVendorProperties>* list = locationController.get_missions(base);
	if (list->count() == 0)
	{
		// Only why there are none.
		noMissions = true;
		unsigned int ids = 0;
		if (Player_GetShipArch() == 0)
		{
			ids = IDS_EMPTY_NO_SHIP;
		}
		else
		{
			switch (missionVendorWhyEmpty)
			{
			case 1:
				ids = IDS_EMPTY_REASON1;
				break;
			case 2:
				ids = IDS_EMPTY_REASON2;
				break;
			case 3:
				ids = IDS_EMPTY_REASON3;
				break;
			case 0:
			case 4:
				ids = IDS_EMPTY;
				break;
			}
		}
		create_text("MissionVendorNoMissions", "SubHeader", Vector(-0.54f, -0.01f, position.z), nullptr, 1.055f,
			0.03f, 2.0f, ids, 1, 0, true);
		add_cancel(0);
		return WinControl::setup(parent, param);
	}

	create_static("MissionVendorHeadlinesFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db",
		position + Vector(-0.215f, 0.217f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0,
		false, zero);
	create_static("MissionVendorStoryFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db",
		position + Vector(-0.006f, -0.149f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0,
		false, zero);
	create_static("MissionVendorVideoFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db",
		position + Vector(0.364f, 0.288f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0,
		false, zero);
	materials = LoadMaterialLibrary("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db");
	create_static("MissionVendorVideoScreen", "Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db",
		position + Vector(0.364f, 0.288f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0,
		false, zero);
	create_text("MissionVendorAcceptText", "ButtonText", position + Vector(0.237f, 0.105f, 0.0f), nullptr, 0.277f,
		0.03f, 2.0f, IDS_ACCEPT, 1, 0, true);
	acceptButton = create_button("MissionVendorAcceptButton", "ui_execute_transaction",
		position + Vector(0.37f, 0.078f, 0.0f), Vector(0.133f, 0.026f, 0.0f), false, false, IDS_ACCEPT_TIP, 0, 0);

	// The rows, from the top.
	const Vector top = position + Vector(-0.39f, 0.36f, 0.0f);
	for (int i = 0; i < ROW_COUNT; i++)
	{
		const Vector row = top - Vector(0.0f, i * 0.0615f, 0.0f);
		sprintf(name, "MissionVendorSummaryIcon%d", i);
		rowIcons[i] = create_static(name, "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
			row + Vector(-0.125f, 0.0f, 0.0f), nullptr, zero, false, false, false, true, false, false, true, 0, 0,
			false, zero);
		sprintf(name, "MissionVendorIconFrame%d", i);
		rowIconFrames[i] = create_button(name, "ui_select_item", row + Vector(-0.125f, 0.0f, 0.0f),
			Vector(0.03f, 0.03f, 0.0f), false, false, IDS_ROW_TIP, 0, 0);
		sprintf(name, "MissionVendorSummaryBox%d", i);
		rowBoxes[i] = create_button(name, nullptr, row + Vector(0.185f, 0.0f, 0.0f), Vector(0.245f, 0.031f, 0.0f),
			false, false, IDS_ROW_TIP, 0, 0);
		sprintf(name, "MissionVendorSummaryDest%d", i);
		rowDests[i] = create_text(name, "NewsMission", row + Vector(0.19500001f, 0.017f, 0.0f), nullptr, 0.49f, 0.03f,
			1.5f, 0, 0, 0, false);
		sprintf(name, "MissionVendorSummaryTitle%d", i);
		rowTitles[i] = create_text(name, "NewsMission", row + Vector(0.19500001f, -0.009f, 0.0f), nullptr, 0.49f, 0.03f,
			1.5f, 0, 0, 0, false);
		sprintf(name, "MissionVendorSummaryReward%d", i);
		rowRewards[i] = create_text(name, "NewsMission", row + Vector(0.293f, 0.004f, 0.0f), nullptr, 0.27f, 0.03f,
			1.5f, 0, 2, 0, false);
	}

	scroll = create_scroll("MissionVendorSummaryScroll", position + Vector(0.09f, 0.39699998f, 0.0f), 0.019f, 0.317f, 0,
		5, 5, false);

	// The mission chosen.
	reject = create_text("MissionVendorMissionReject", "Normal", position + Vector(-0.493f, 0.0085f, 0.0f), nullptr,
		0.7f, 0.03f, 1.8f, IDS_NO_MISSION_CHOSEN, 0, 0, true);
	missionDest = create_text("MissionVendorMissionDest", "NewsMission", position + Vector(-0.494f, 0.022f, 0.0f),
		nullptr, 0.7f, 0.03f, 1.5f, 0, 0, 0, true);
	missionTitle = create_text("MissionVendorMissionTitle", "NewsMission", position + Vector(-0.494f, -0.006f, 0.0f),
		nullptr, 0.7f, 0.03f, 1.5f, 0, 0, 0, true);
	missionReward = create_text("MissionVendorMissionReward", "NewsMission", position + Vector(0.348f, 0.009f, 0.0f),
		nullptr, 0.2f, 0.03f, 1.5f, 0, 2, 0, true);
	missionText = create_rich_text("MissionVendorMissionFullText", 1.08f, 0.27f,
		position + Vector(-0.556f, -0.051f, 0.0f), true);
	icon = create_static("MissionVendorIcon", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
		Vector(-0.535f, -0.111f, position.z), nullptr, Vector(0.03f, 0.03f, 0.0f), false, false, false, true, false,
		false, true, 0, 0, false, zero);
	zOrder = ORDER_CONTROLS;

	icons.assign(std::begin(MISSION_ICONS), std::end(MISSION_ICONS));

	build_list();
	select_mission();
	add_cancel(0);
	return WinControl::setup(parent, param);
}

int NN_MissionVendor::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_VENDOR_CLOSE:
		Win3D_Destroy(this);
		return 0;

	case SCROLL_CHANGED:
		if (arg1 == reinterpret_cast<MsgArg>(scroll) && static_cast<int>(arg2) != firstRow)
		{
			firstRow = static_cast<int>(arg2);
			refresh();
		}
		return 0;

	case WIN_MOUSE_ENTER:
	case WIN_MOUSE_LEAVE:
		// The row's icon frame and box light up together.
		for (int i = 0; i < ROW_COUNT; i++)
		{
			if (message == WIN_MOUSE_ENTER)
				hoverRow = firstRow + i;
			else if (hoverRow == firstRow + i)
				hoverRow = -1;
			if (arg1 == reinterpret_cast<MsgArg>(rowIconFrames[i])
				|| arg1 == reinterpret_cast<MsgArg>(rowBoxes[i]))
			{
				if (arg1 != reinterpret_cast<MsgArg>(rowIconFrames[i]))
					rowIconFrames[i]->handle_message(message, 0, 0);
				if (arg1 != reinterpret_cast<MsgArg>(rowBoxes[i]))
					rowBoxes[i]->handle_message(message, 0, 0);
				return 0;
			}
		}
		return 0;

	case WIN_CLICKED:
		if (arg1 == reinterpret_cast<MsgArg>(closeButton))
		{
			if (callback != nullptr)
				callback(user, 0);
			close();
			return 0;
		}
		if (arg1 == reinterpret_cast<MsgArg>(acceptButton))
		{
			if (selected >= 0)
			{
				if (callback != nullptr)
					callback(user, 1);
				const MissionVendorProperties& mission = missions[selected];
				g_pServer->MissionResponse(mission.offerID, mission.responseType, true, clientID);
			}
			return 0;
		}

		// A row: its mission shown.
		selectedRow = -1;
		for (int i = 0; i < ROW_COUNT; i++)
		{
			if (arg1 == reinterpret_cast<MsgArg>(rowIconFrames[i])
				|| arg1 == reinterpret_cast<MsgArg>(rowBoxes[i]))
			{
				selectedRow = i;
				break;
			}
		}
		selected = firstRow + selectedRow;
		select_mission();
		return 0;
	}
	return 0;
}

void NN_MissionVendor::close()
{
	NavBar_ResumePendingEntry(false);
	Win3D_Destroy(this);
}

void NN_MissionVendor::build_list()
{
	MirrorDatabase<MissionVendorProperties>* list = locationController.get_missions(locationController.base);
	const int count = list->count();
	missions = new MissionVendorProperties[count];
	missionCount = count;
	for (int i = 0; i < count; i++)
		missions[i] = *list->at(i);
	firstRow = 0;
	unknown374 = 0;
	selected = 0;
	scroll->handle_message(SCROLL_SET_RANGE, 0, missionCount - 1);
}

void NN_MissionVendor::refresh()
{
	wchar_t buffer[1024];
	int row = 0;

	// The missions from the scroll position.
	for (int index = firstRow; index < missionCount; index++)
	{
		const MissionVendorProperties& mission = missions[index];
		rowIcons[row]->handle_message(WIN_DISABLE, 0, 0);
		rowIconFrames[row]->handle_message(WIN_DISABLE, 0, 0);
		rowBoxes[row]->handle_message(WIN_DISABLE, 0, 0);
		rowDests[row]->handle_message(WIN_DISABLE, 0, 0);
		rowTitles[row]->handle_message(WIN_DISABLE, 0, 0);
		rowRewards[row]->handle_message(WIN_DISABLE, 0, 0);
		rowIcons[row]->handle_message(WIN_HIDE, 0, 0);
		rowIconFrames[row]->handle_message(WIN_HIDE, 0, 0);
		rowBoxes[row]->handle_message(WIN_HIDE, 0, 0);
		rowDests[row]->handle_message(WIN_HIDE, 0, 0);
		rowTitles[row]->handle_message(WIN_HIDE, 0, 0);
		rowRewards[row]->handle_message(WIN_HIDE, 0, 0);

		const char* iconName = icons[0];
		unsigned int tip = 0;
		if (static_cast<unsigned int>(mission.type) < icons.size())
		{
			iconName = icons[mission.type];
			tip = MISSION_TIPS[mission.type];
		}
		rowIcons[row]->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(iconName), 0);
		rowIconFrames[row]->handle_message(WIN_SET_TOOLTIP, tip, 0);
		rowBoxes[row]->handle_message(WIN_SET_TOOLTIP, tip, 0);

		mission.text0.sprintf(reinterpret_cast<unsigned short*>(buffer), 1024);
		rowDests[row]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
		mission.text1.sprintf(reinterpret_cast<unsigned short*>(buffer), 1024);
		rowTitles[row]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
		FormatReward(mission, buffer, 1024);
		rowRewards[row]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);

		const unsigned int shown = index == selected ? 1 : 0;
		rowIconFrames[row]->handle_message(WIN_SET_SELECTED, shown, 0);
		rowBoxes[row]->handle_message(WIN_SET_SELECTED, shown, 0);

		if (++row >= ROW_COUNT)
			break;
	}

	// The rows left: empty and hidden.
	for (; row < ROW_COUNT; row++)
	{
		rowIcons[row]->handle_message(WIN_DISABLE, 1, 0);
		rowIconFrames[row]->handle_message(WIN_DISABLE, 1, 0);
		rowBoxes[row]->handle_message(WIN_DISABLE, 1, 0);
		rowDests[row]->handle_message(WIN_DISABLE, 1, 0);
		rowTitles[row]->handle_message(WIN_DISABLE, 1, 0);
		rowRewards[row]->handle_message(WIN_DISABLE, 1, 0);
		rowIcons[row]->handle_message(WIN_HIDE, 1, 0);
		rowIconFrames[row]->handle_message(WIN_HIDE, 1, 0);
		rowBoxes[row]->handle_message(WIN_HIDE, 1, 0);
		rowDests[row]->handle_message(WIN_HIDE, 1, 0);
		rowTitles[row]->handle_message(WIN_HIDE, 1, 0);
		rowRewards[row]->handle_message(WIN_HIDE, 1, 0);
		rowIcons[row]->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(icons[0]), 0);
		rowBoxes[row]->handle_message(TEXT_SET_IDS, 0, 0);
		rowDests[row]->handle_message(TEXT_SET_IDS, 0, 0);
		rowTitles[row]->handle_message(TEXT_SET_IDS, 0, 0);
		rowRewards[row]->handle_message(TEXT_SET_IDS, 0, 0);
	}
}

void NN_MissionVendor::show_mission()
{
	wchar_t buffer[1024];

	if (selected == -1)
	{
		// No mission: the server's answer.
		reject->handle_message(TEXT_SET_IDS, IDS_NO_MISSION_CHOSEN, 0);
		missionDest->handle_message(TEXT_SET_IDS, 0, 0);
		missionTitle->handle_message(TEXT_SET_IDS, 0, 0);
		missionReward->handle_message(TEXT_SET_IDS, 0, 0);
		text.sprintf(reinterpret_cast<unsigned short*>(buffer), 1024);
		ShowText(missionText, buffer);
		return;
	}

	const MissionVendorProperties& mission = missions[selected];
	mission.text0.sprintf(reinterpret_cast<unsigned short*>(buffer), 1024);
	missionDest->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
	mission.text1.sprintf(reinterpret_cast<unsigned short*>(buffer), 1024);
	missionTitle->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
	FormatReward(mission, buffer, 1024);
	missionReward->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(buffer), 0);
	reject->handle_message(TEXT_SET_IDS, 0, 0);
	mission.text2.sprintf(reinterpret_cast<unsigned short*>(buffer), 1024);
	ShowText(missionText, buffer);
	show_video();
}

void NN_MissionVendor::show_video()
{
	if (selected < 0)
	{
		icon->handle_message(WIN_HIDE, 1, 0);
		return;
	}

	const MissionVendorProperties& mission = missions[selected];
	const char* texture = mission.get_icon_texture();
	release_video();
	videoName = texture;
	if (!video.set_material("MV_vidmaterial"))
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Cannot find material %s in vendor\n", __FILE__,
			__LINE__, "MV_vidmaterial");
	video.swap(videoName.c_str(), "Interface\\NeuroNet\\MissionVendor\\MissionVendor.txm");

	const char* iconName = icons[0];
	unsigned int tip = 0;
	if (static_cast<unsigned int>(mission.type) < icons.size())
	{
		iconName = icons[mission.type];
		tip = MISSION_TIPS[mission.type];
	}
	icon->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(iconName), 0);
	icon->handle_message(WIN_SET_TOOLTIP, tip, 0);
	icon->handle_message(WIN_HIDE, 0, 0);
}

void NN_MissionVendor::select_mission()
{
	refresh();
	show_mission();
	if (selected != -1)
	{
		const MissionVendorProperties& mission = missions[selected];
		KnowledgeMap_LearnText(mission.text0);
		KnowledgeMap_LearnText(mission.text1);
		KnowledgeMap_LearnText(mission.text2);
	}
}

void NN_MissionVendor::draw()
{
	if (!noMissions)
	{
		// The row under the mouse and the row of the mission shown over the
		// other controls (when in view).
		const int shown = selected - firstRow;
		const int hover = hoverRow - firstRow;
		for (Win3D* window = child; window != nullptr; window = window->next)
		{
			window->zOrder = ORDER_CONTROLS;
			if (hover >= 0 && hover < ROW_COUNT)
			{
				const WinControl* control = window->as_control();
				if (control == rowIconFrames[hover] || control == rowBoxes[hover])
					window->zOrder = ORDER_HOVER;
			}
			if (selectedRow >= 0 && shown >= 0 && shown < ROW_COUNT)
			{
				const WinControl* control = window->as_control();
				if (control == rowIconFrames[shown] || control == rowBoxes[shown])
					window->zOrder = ORDER_SELECTED;
			}
		}
		WireControls_ShareSides(rowIconFrames, ROW_COUNT);
		WireControls_ShareSides(rowBoxes, ROW_COUNT);
		background->zOrder = ORDER_BACKGROUND;
		missionText->zOrder = ORDER_TEXT;
	}
	WinControl::draw();
}

void NN_MissionVendor::update()
{
	WinControl::update();
	if (closing)
	{
		closing = false;
		close();
	}
}

void MissionVendor_Acceptance(const MissionVendorAcceptance& acceptance)
{
	NN_MissionVendor* vendor = static_cast<NN_MissionVendor*>(Win3D_FindByType("NN_MissionVendor"));
	if (vendor == nullptr)
		return;
	if (acceptance.accepted)
	{
		vendor->closing = true;
		return;
	}
	// Not accepted: the server's text in the mission's place.
	vendor->selected = -1;
	vendor->text.destroy();
	vendor->text = acceptance.text;
	vendor->select_mission();
}

bool NN_MissionVendor::handle(int event)
{
	if (event == USER_STACKABLE_CANCEL)
	{
		if (callback != nullptr)
			callback(user, 0);
		close();
		return true;
	}
	return false;
}
