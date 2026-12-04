#pragma once

#ifndef LANCER_NN_PLAYERSTATS_H
#define LANCER_NN_PLAYERSTATS_H

#include <Server/FLNetTypes.h>

/*
 * nn/PlayerStats.h
 *
 * The server's REQUEST_PLAYER_STATS answer: IClientImpl passes it to the
 * player information window, which shows the values.
 */

// The stats the server sent - to the player information window if it is
// open; the open dealer takes its reputation from them.
void PlayerInfo_SetStats(const PlayerStats& stats);

#endif // LANCER_NN_PLAYERSTATS_H
