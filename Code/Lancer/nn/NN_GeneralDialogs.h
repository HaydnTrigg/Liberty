#pragma once

#ifndef LANCER_NN_NN_GENERALDIALOGS_H
#define LANCER_NN_NN_GENERALDIALOGS_H

#include <string>

/*
 * nn/NN_GeneralDialogs.h
 *
 * The neural net's general dialogs: the network operation dialog (while the
 * client waits for the server's answer), the blocking dialog (the same in
 * single player), the error dialog and the prompt (a text to enter, a yes /
 * no question, a choice of two). The functions that wait for a dialog run a
 * loop of their own until it closes: the window messages pumped, the windows
 * updated and drawn, online the server updated, offline the local server
 * given its run permission each frame.
 */

class RenderDisplayList;
struct Win3D;

// The network operation dialog opened (unless it is open) with the text of
// the string resource; closed (the pause resumed, its callback told); open.
void NN_GeneralDialogs_OpenNetworkOperation(unsigned int ids);
void NN_GeneralDialogs_CloseNetworkOperation();
bool NN_GeneralDialogs_IsNetworkOperationOpen();

// The blocking dialog opened (unless it is open); closed (the pause resumed,
// the mouse left alone while a letterbox is on).
void NN_GeneralDialogs_OpenBlocking();
void NN_GeneralDialogs_CloseBlocking();

// The error dialog with the text of the string resource opened under the
// parent unless one is open; not waited for.
void NN_GeneralDialogs_OpenError(unsigned int ids, Win3D* parent);
// The open error dialog (nullptr: none).
Win3D* NN_GeneralDialogs_GetError();
// The same, waited for until it closes.
void NN_GeneralDialogs_ShowError(unsigned int ids, bool online, Win3D* parent);
// A fatal error: the message in the error dialog (true at once when one is
// open), only it drawn until it closes.
bool NN_GeneralDialogs_ShowFatalError(const char* message);

// A text asked for under the string resource's text (the server's
// password): true when it was confirmed - the text entered is then in
// *text. okTip: the OK button's tool tip (0: the default one).
bool NN_GeneralDialogs_PromptText(unsigned int ids, std::wstring* text, bool online, unsigned int okTip);
// A question (the string resource's text in the style): true for yes. The
// buttons' tool tips (0: none).
bool NN_GeneralDialogs_PromptYesNo(unsigned int ids, unsigned int style, bool online, int yesTip, int noTip);
// A choice between two texts under a third: true when one was chosen,
// *choice says which (0, 1).
bool NN_GeneralDialogs_PromptChoice(RenderDisplayList* text, unsigned int style, RenderDisplayList* choice1,
	RenderDisplayList* choice2, int* choice, bool online);

#endif // LANCER_NN_NN_GENERALDIALOGS_H
