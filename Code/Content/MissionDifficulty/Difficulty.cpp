#include <math.h>
#include <stdlib.h>

#include <algorithm>
#include <vector>

#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "MissionDifficulty/MissionDifficulty.h"
#include "PlayerClasses.h"

/*
 * Difficulty.cpp
 *
 * The difficulty of the random missions. missions\RankDiff.ini gives each
 * story state of the single player game a difficulty ([RankDiffDB]
 * "rank_diff = <story state>, <difficulty>"); a mission vendor offers the
 * player missions around the difficulty of his story state, a multiplayer
 * vendor missions at the top of its range. The story states' names live here
 * as well (g_story_state_names): the rank table is read by them.
 */

// The names of the story states (the numbers skip 6; the last entry is
// empty).
NamedValue g_story_state_names[43] =
{
	{ "base_0_rank", 0 },
	{ "mission_01a_loaded", 1 },
	{ "mission_01a_accepted", 2 },
	{ "mission_01b_loaded", 3 },
	{ "mission_01b_accepted", 4 },
	{ "freetime_01_02", 5 },
	{ "mission_02_loaded", 7 },
	{ "mission_02_accepted", 8 },
	{ "freetime_02_03", 9 },
	{ "mission_03_loaded", 10 },
	{ "mission_03_accepted", 11 },
	{ "freetime_03_04", 12 },
	{ "mission_04_loaded", 13 },
	{ "mission_04_accepted", 14 },
	{ "freetime_04_05", 15 },
	{ "mission_05_loaded", 16 },
	{ "mission_05_accepted", 17 },
	{ "freetime_05_06", 18 },
	{ "mission_06_loaded", 19 },
	{ "mission_06_accepted", 20 },
	{ "freetime_06_07", 21 },
	{ "mission_07_loaded", 22 },
	{ "mission_07_accepted", 23 },
	{ "freetime_07_08", 24 },
	{ "mission_08_loaded", 25 },
	{ "mission_08_accepted", 26 },
	{ "freetime_08_09", 27 },
	{ "mission_09_loaded", 28 },
	{ "mission_09_accepted", 29 },
	{ "freetime_09_10", 30 },
	{ "mission_10_loaded", 31 },
	{ "mission_10_accepted", 32 },
	{ "freetime_10_11", 33 },
	{ "mission_11_loaded", 34 },
	{ "mission_11_accepted", 35 },
	{ "freetime_11_12", 36 },
	{ "mission_12_loaded", 37 },
	{ "mission_12_accepted", 38 },
	{ "freetime_12_13", 39 },
	{ "mission_13_loaded", 40 },
	{ "mission_13_accepted", 41 },
	{ "mission_end", STORY_STATE_END },
	{ nullptr, 0 },
};

namespace
{
	// A [RankDiffDB] entry.
	struct RankDifficulty
	{
		int state;							// g_story_state_names
		float difficulty;
	};

	// The rank table, sorted by the state.
	std::vector<RankDifficulty> s_rank_difficulties;

	// A single player mission's difficulty lies within DIFFICULTY_STEP ^
	// DIFFICULTY_RANGE of the player's either way.
	const float DIFFICULTY_STEP = 1.3689f;
	const float DIFFICULTY_RANGE = 3.0f;

	// The factor of the range around a player's difficulty that is "right"
	// for him (CompareMissionDifficulty).
	const float DIFFICULTY_FACTOR = (DIFFICULTY_STEP - 1.0f) * 0.5f + 1.0f;

	// A random value of [0, 1], weighted towards 1.
	double RandomCurve()
	{
		return cos(rand() / 32768.0f * (PI / 2.0));
	}

	// The difficulty of a story state: its entry, else the last entry below
	// it - the first one if there is none; DIFFICULTY_MIN for an empty table.
	float FindRankDifficulty(int state)
	{
		if (s_rank_difficulties.empty())
		{
			return DIFFICULTY_MIN;
		}

		std::vector<RankDifficulty>::const_iterator it = s_rank_difficulties.begin();
		std::vector<RankDifficulty>::const_iterator last = it;

		for (; it != s_rank_difficulties.end(); ++it)
		{
			if (it->state == state)
			{
				return it->difficulty;
			}
			if (it->state >= state)
			{
				return last->difficulty;
			}
			last = it;
		}

		return last->difficulty;
	}
}

void LoadRankDiffs(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("RankDiffDB"))
		{
			continue;
		}

		while (ini.read_value())
		{
			if (ini.is_value("rank_diff"))
			{
				// An unknown state name leaves the state at 0. (The shipped
				// reader stored an uninitialised value then.)
				RankDifficulty entry;
				entry.state = 0;
				FindNamedValue(g_story_state_names, 43, ini.get_value_string(0), entry.state);
				entry.difficulty = ClampDifficulty(ini.get_value_float(1));
				s_rank_difficulties.push_back(entry);
			}
		}
	}

	std::sort(s_rank_difficulties.begin(), s_rank_difficulties.end(),
		[](const RankDifficulty& a, const RankDifficulty& b) { return a.state < b.state; });
}

void ClearRankDiffs()
{
	s_rank_difficulties.clear();
}

// Multiplayer: 'high', two in three times raised by an even power of the step
// (clamped), then lowered towards 'low' by a random amount. Single player:
// within the range around the player's story state, NO_DIFFICULTY if all of
// that range is below 'low'.
float GetMissionDifficulty(MPlayer* player, float low, float high)
{
	if (!pub::SinglePlayer())
	{
		float difficulty = high;
		if (rand() % 3 != 0)
		{
			difficulty = static_cast<float>(pow(DIFFICULTY_STEP, 2.0 * (rand() % 3) + 2.0) * high);
		}
		difficulty = ClampDifficulty(difficulty);
		return static_cast<float>(difficulty - RandomCurve() * (difficulty - low));
	}

	const double spread = pow(DIFFICULTY_STEP, static_cast<double>(DIFFICULTY_RANGE));
	const float difficulty = FindRankDifficulty(player->story_state);
	float lowest = ClampDifficulty(static_cast<float>(difficulty / spread));
	const float highest = ClampDifficulty(static_cast<float>(difficulty * spread));

	if (highest <= low)
	{
		return NO_DIFFICULTY;
	}

	if (highest >= high)
	{
		float bottom = static_cast<float>(high / spread);
		if (low > bottom)
		{
			bottom = low;
		}
		return static_cast<float>(high - RandomCurve() * (high - bottom));
	}

	if (lowest < low)
	{
		lowest = low;
	}
	return static_cast<float>(highest - RandomCurve() * (highest - lowest));
}

int CompareMissionDifficulty(MPlayer* player, float difficulty)
{
	const float own = FindRankDifficulty(player->story_state);

	if (own / DIFFICULTY_FACTOR > difficulty)
	{
		return -1;
	}
	return difficulty > DIFFICULTY_FACTOR * own ? 1 : 0;
}
