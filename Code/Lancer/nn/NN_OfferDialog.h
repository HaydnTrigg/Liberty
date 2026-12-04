#pragma once

#ifndef LANCER_NN_NN_OFFERDIALOG_H
#define LANCER_NN_NN_OFFERDIALOG_H

#include "Interface/Event.h"
#include "Interface/WinControl.h"

/*
 * nn/NN_OfferDialog.h
 *
 * The offer dialog of the script sequences (a mission offered in a bar, a
 * group mission, a notice): a text with accept / decline buttons or a single
 * close button, by mode. The callback gets 0 when the offer was accepted,
 * 1 when it was declined or closed. It is one of the neural net's dialogs
 * (neuroNetDialogOpen is set while it exists).
 */

struct FmtStr;
class RichTextWin;
struct ButtonControl;
struct TextControl;
struct WireButtonControl;

class NN_OfferDialog : public WinControl, public Event::Handler
{
public:
	NN_OfferDialog();
	~NN_OfferDialog() override;

	// The set-up: the frame, the title, the text, the buttons and their
	// texts; the escape key's event handled.
	bool setup(Win3D* owner, MsgArg param) override;
	// A button pressed: the callback told.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The escape key: declined (unless accept only).
	bool handle(int event) override;

	// The dialog filled: the text (learnt by the knowledge map, except in mode
	// 1), the title and the buttons of the mode (0, 1, 3: accept / decline; 2,
	// 4: close); the callback.
	void open(int mode, const FmtStr& text, bool accept_only, void (*callback)(void* user, int result), void* user);

	void (*callback)(void* user, int result);	// 0: accepted, 1: declined or closed
	void* user;
	bool acceptOnly;						// the escape key ignored
	WireButtonControl* acceptButton;
	TextControl* acceptText;
	ButtonControl* closeButton;				// the X
	TextControl* title;
	RichTextWin* body;						// the offer's text
	unsigned int unknown350;
	WireButtonControl* declineButton;
	TextControl* declineText;
	WireButtonControl* close2Button;		// modes 2, 4: the only button
	TextControl* closeText;
};

#endif // LANCER_NN_NN_OFFERDIALOG_H
