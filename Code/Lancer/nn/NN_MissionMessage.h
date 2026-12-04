#pragma once

#ifndef LANCER_NN_NN_MISSIONMESSAGE_H
#define LANCER_NN_NN_MISSIONMESSAGE_H

#include <Common/FmtStr.h>

/*
 * nn/NN_MissionMessage.h
 *
 * The neural net's mission message window: a frame with a title, a text and
 * buttons. The server's pop-up dialog opens it (the game paused in space,
 * the button chosen sent back with IServer::PopUpDialog), and so does a scan
 * that found the player's cargo of a good (the scanning ship's pilot as the
 * title, buttons to drop the cargo or cancel; closed after 20 s or when the
 * ship is gone).
 */

// The server's pop-up dialog (IClient's POP_UP_DIALOG): the title, the text and
// the buttons (1 yes, 2 no, 4 later, 8 ok).
void MissionMessage_ShowPopUp(const FmtStr& title, const FmtStr& text, unsigned int buttons);

// A ship's scan found the player's cargo of a good (SCANNOTIFY).
void MissionMessage_ScanNotify(unsigned int object, unsigned int good);

// The window closed (the neural net's end).
void MissionMessage_Close();

#endif // LANCER_NN_NN_MISSIONMESSAGE_H
