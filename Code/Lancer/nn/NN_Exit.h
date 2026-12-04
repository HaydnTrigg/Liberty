#pragma once

#ifndef LANCER_NN_NN_EXIT_H
#define LANCER_NN_NN_EXIT_H

/*
 * nn/NN_Exit.h
 *
 * The exit dialog (whether to quit the game; the game is paused while it is
 * open) and the message space shows when the player's ship is gone.
 */

// The dialog opened unless it is open; quitAtOnce: it quits in its first
// update, without asking.
void NN_Exit_Open(bool quitAtOnce);

// The player's ship is lost: the mission message of IDS_YOU_ARE_DEAD.
void NN_Exit_ShowShipLostMessage();

#endif // LANCER_NN_NN_EXIT_H
