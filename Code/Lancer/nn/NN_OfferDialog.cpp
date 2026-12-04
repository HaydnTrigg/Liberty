#include <wchar.h>

#include <Common/FmtStr.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <x86math/3dMath.h>

#include "cmn/ResourceString.h"
#include "Interface/ButtonControl.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/TextControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "nn/KnowledgeMap.h"
#include "nn/NN_OfferDialog.h"
#include "nn/NeuroNet.h"

/*
 * nn/NN_OfferDialog.cpp
 *
 * The neural net's offer dialog (gf/ScriptSequence opens it for a mission
 * offer and for an offer's information): a frame with a title by the mode,
 * the offer's text, accept / decline buttons or a close button. A button
 * (or the escape key) calls the opener's callback with 0 (accepted) or 1
 * (declined / closed). With accept_only the decline and close buttons are
 * hidden, the escape key does nothing and the accept button moves to the
 * middle.
 */

namespace
{
	WINFACTORY<NN_OfferDialog> factory("NN_OfferDialog");

	// The callback's results.
	const int OFFER_ACCEPTED = 0;
	const int OFFER_DECLINED = 1;
}

NN_OfferDialog::NN_OfferDialog()
{
	neuroNetDialogOpen = true;
	acceptOnly = false;
}

NN_OfferDialog::~NN_OfferDialog()
{
	neuroNetDialogOpen = false;
}

bool NN_OfferDialog::setup(Win3D* owner, MsgArg param)
{
	const Vector zero(0.0f, 0.0f, 0.0f);
	create_static("OfferDialogBackground", "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", zero, nullptr, zero,
		false, false, false, true, false, false, true, 0, 0, false, zero);
	title = create_text("OfferDialogTitle", "PageHeader", Vector(-0.418f, 0.253f, 0.0f), nullptr, 0.839f, 0.06f, 1.2f,
		0x3E8, 1, 0, true);
	body = create_rich_text("OfferDialogOfferText", 0.785f, 0.34f, Vector(-0.4f, 0.181f, 0.0f), true);
	acceptButton = create_button("OfferDialogAcceptButton", "ui_select_item", Vector(-0.142f, -0.21f, 0.0f),
		Vector(0.09f, 0.026f, 0.0f), false, false, 0x332, 0, 0);
	closeButton = create_button_control("OfferDialogCloseButton", "Interface\\TextOffer\\x.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.397f, 0.231f, 0.0f), nullptr, Vector(0.018f, 0.018f, 0.0f), false, false,
		false, false, IDS_CLOSE, 0, 0);
	declineButton = create_button("OfferDialogDeclineButton", "ui_select_item", Vector(0.13f, -0.21f, 0.0f),
		Vector(0.09f, 0.026f, 0.0f), false, false, 0x333, 0, 0);
	acceptText = create_text("OfferDialogAcceptText", "ButtonText", Vector(-0.23f, -0.188f, 0.0f), nullptr, 0.172f,
		0.06f, 1.5f, 0x4AD, 1, 0, true);
	declineText = create_text("OfferDialogDeclineText", "ButtonText", Vector(0.041f, -0.188f, 0.0f), nullptr, 0.177f,
		0.06f, 1.5f, 0x548, 1, 0, true);
	close2Button = create_button("OfferDialogClose2Button", "ui_select_item", Vector(0.0f, -0.21f, 0.0f),
		Vector(0.09f, 0.026f, 0.0f), false, false, 0x334, 0, 0);
	closeText = create_text("OfferDialogCloseText", "ButtonText", Vector(-0.09f, -0.19f, 0.0f), nullptr, 0.179f, 0.06f,
		1.5f, 0x3A1, 1, 0, true);
	move_to(Vector(0.0f, 0.0f, -1.288f));
	add(USER_CANCEL);
	return WinControl::setup(owner, param);
}

int NN_OfferDialog::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message == WIN_CLICKED)
	{
		if (arg1 == reinterpret_cast<MsgArg>(closeButton) ||
			arg1 == reinterpret_cast<MsgArg>(declineButton) ||
			arg1 == reinterpret_cast<MsgArg>(close2Button))
		{
			if (callback != nullptr)
				callback(user, OFFER_DECLINED);
			return 1;
		}
		if (arg1 == reinterpret_cast<MsgArg>(acceptButton))
		{
			if (callback != nullptr)
				callback(user, OFFER_ACCEPTED);
			return 1;
		}
	}
	return 0;
}

bool NN_OfferDialog::handle(int event)
{
	if (event == USER_CANCEL && !acceptOnly)
	{
		if (callback != nullptr)
			callback(user, OFFER_DECLINED);
		return true;
	}
	return false;
}

void NN_OfferDialog::open(int mode, const FmtStr& text, bool accept_only, void (*callback)(void* user, int result),
	void* user)
{
	if (mode != 1)
		KnowledgeMap_LearnText(text);
	this->callback = callback;
	this->user = user;

	text.sprintf(neuroNetText, neuroNetBufferSize);
	const wchar_t* chars = NeuroNet_Text();
	RenderDisplayList list;
	list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	RichText_Read(chars, wcslen(chars), list, false);
	body->set_scroll(0, 0);
	body->clear();
	body->append(list);

	static const unsigned int TITLES[] = { 0x546, 0x650, 0x547, 0x651, 0x651 };
	title->handle_message(TEXT_SET_IDS, TITLES[mode], 0);

	if (mode == 0 || mode == 3 || mode == 1)
	{
		close2Button->hide();
		closeText->hide();
		acceptButton->show();
		acceptText->show();
		declineButton->show();
		declineText->show();
	}
	else if (mode == 2 || mode == 4)
	{
		acceptButton->hide();
		acceptText->hide();
		declineButton->hide();
		declineText->hide();
		close2Button->show();
		closeText->show();
	}

	if (accept_only)
	{
		declineButton->hide();
		declineText->hide();
		closeButton->hide();
		acceptOnly = true;

		// The accept button to the middle, its text moved with it.
		Vector offset;
		acceptButton->handle_message(WIN_GET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
		Vector middle(0.0f, -0.21f, 0.0f);
		acceptButton->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&middle), 0);
		Vector moved = middle - offset;

		Vector textOffset;
		acceptText->handle_message(WIN_GET_OFFSET, reinterpret_cast<MsgArg>(&textOffset), 0);
		textOffset += moved;
		acceptText->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&textOffset), 0);
	}
}
