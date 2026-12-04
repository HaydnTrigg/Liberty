#include "PlayerClasses.h"

/*
 * Players.cpp
 *
 * The players of the game by client id (GameSupport adds a player when his
 * saved game is loaded and deletes him when he leaves) and the lookups of a
 * player by client, mission and ship.
 */

std::map<unsigned int, MPlayer*> g_players;

MPlayer* FindPlayer(const unsigned int& client)
{
	std::map<unsigned int, MPlayer*>::iterator it = g_players.find(client);
	return it != g_players.end() ? it->second : nullptr;
}

MPlayer* FindPlayerByMission(const unsigned int& mission)
{
	for (const std::pair<const unsigned int, MPlayer*>& player : g_players)
	{
		if (player.second->get_mission() == mission)
		{
			return player.second;
		}
	}
	return nullptr;
}

MPlayer* FindPlayerByShip(const unsigned int& ship)
{
	for (const std::pair<const unsigned int, MPlayer*>& player : g_players)
	{
		if (player.second->ship != nullptr && player.second->ship->get_id() == ship)
		{
			return player.second;
		}
	}
	return nullptr;
}

// The first player: in single player the player.
MPlayer* GetFirstPlayer()
{
	return g_players.empty() ? nullptr : g_players.begin()->second;
}

bool HasPlayersInSystem(unsigned int system)
{
	return !GetSystemInfo(system)->get_players().empty();
}
