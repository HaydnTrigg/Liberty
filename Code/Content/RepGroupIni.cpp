#include <Common/INI_Reader.h>

#include "PlayerClasses.h"

/*
 * RepGroupIni.cpp
 *
 * The records of what a base NPC offers (missions\mBases.ini: "bribe",
 * "know", "rumor"): their readers and the tests of NpcRecord::make_offer
 * whether the player may get one now.
 */

namespace
{
	// The reputation a player needs for a record of each reputation level.
	const float REP_LEVELS[4] = { 0.0f, 0.2f, 0.4f, 0.6f };
}

bool KnowRecord::is_available(MPlayer* player, float reputation) const
{
	return reputation >= REP_LEVELS[level] && !player->knows(knowledge);
}

bool KnowRecord::read(INI_Reader& ini)
{
	text = ini.get_value_int(0);
	knowledge = ini.get_value_int(1);
	cost = ini.get_value_int(2);
	level = ini.get_value_int(3);
	return level < 4;
}

bool RumorRecord::read(INI_Reader& ini)
{
	// An unknown story state name or a level above 3 rejects the line; texts
	// past the eighth are ignored. (As shipped: an unknown name kept an
	// uninitialised / the previous state, the level was not checked and more
	// than eight texts were written past the array.)
	if (!FindNamedValue(g_story_state_names, 43, ini.get_value_string(0), min_rank) ||
		!FindNamedValue(g_story_state_names, 43, ini.get_value_string(1), max_rank))
	{
		return false;
	}
	level = ini.get_value_int(2);
	if (level < 0 || level > 3)
	{
		return false;
	}

	unsigned int count = 0;
	for (unsigned int i = 3; count < _countof(texts) && !ini.is_value_empty(i); i++)
	{
		texts[count++] = ini.get_value_int(i);
	}
	return true;
}

unsigned int RumorRecord::get_weight(MPlayer* player, float reputation) const
{
	const int state = player->story_state;
	if (state < min_rank || state > max_rank || reputation < REP_LEVELS[level] || player->get_known(texts[0]) != 0)
	{
		return 0;
	}

	// A rumor of a part of the story weighs more than one told all the time.
	if (min_rank > 0 && max_rank < STORY_STATE_END)
	{
		return 64;
	}
	return (level + 1) * 5;
}

// Not a friend of the faction yet.
bool BribeRecord::is_available(MPlayer* player) const
{
	float reputation = 0.0f;
	const int rep = player->get_rep();
	pub::Reputation::GetReputation(rep, faction, reputation);
	return reputation < REP_FRIENDLY;
}

bool BribeRecord::read(INI_Reader& ini)
{
	if (pub::Reputation::GetReputationGroup(faction, ini.get_value_string(0)) != 0)
	{
		return false;
	}

	cost = ini.get_value_int(1);
	if (cost == 0)
	{
		return false;
	}

	text = ini.get_value_int(2);
	return true;
}
