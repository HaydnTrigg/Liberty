#include <algorithm>

#include "PlayerClasses.h"

/*
 * Stats.cpp
 *
 * What a player achieved: his statistics (MPlayerStats, the lines of his
 * save game section; ReturnPlayerStats sends them to the client) and his
 * rank, which follows his worth (cash and assets) along the toughness scale
 * of missions\ptough.ini ([PlayerToughnessScale]).
 */

namespace
{
	// A point of the toughness scale: the worth from which on a player has
	// the rank.
	typedef std::pair<unsigned int, int> ToughnessPoint;

	// The points, the worth rising.
	std::vector<ToughnessPoint> s_toughness_scale;

	// The highest rank of the scale's points read from the file.
	const int MAX_RANK = 40;

	// Multiplayer continues the scale up to this worth.
	const int MAX_WORTH = 999999999;

	// "No next rank" for SetMoneyNeededToNextRank.
	const int NO_NEXT_RANK = 0x7FFFFFFF;

	// The money a player needs for the next rank: to the worth of the
	// scale's point of his rank + 1 if the story gave him a higher rank
	// than his worth, else to 'next_worth' (the first point above his
	// worth); at least 1. NO_NEXT_RANK if there is none.
	int GetMoneyNeeded(unsigned int worth, float& next_worth, unsigned int rank, int player_rank)
	{
		if (rank < static_cast<unsigned int>(player_rank))
		{
			next_worth = 0.0f;
			for (const ToughnessPoint& point : s_toughness_scale)
			{
				if (point.second == player_rank + 1)
				{
					next_worth = static_cast<float>(point.first);
					break;
				}
			}
		}

		if (next_worth == 0.0f)
		{
			return NO_NEXT_RANK;
		}
		return static_cast<int>((std::max)(1.0f, next_worth - static_cast<float>(worth)));
	}
}

// ---- MPlayerStats ---------------------------------------------------------

void MPlayerStats::visit_system(unsigned int system)
{
	unsigned int fp7 = 0;
	pub::GetSystemID(fp7, "FP7_system");
	if (system != fp7)
	{
		systems_visited.insert(system);
	}
}

// The statistics' lines of the player's save game section.
void MPlayerStats::save(FILE* file)
{
	for (const std::pair<const unsigned int, int>& kill : ship_types_killed)
	{
		fprintf(file, "ship_type_killed = %u, %d\n", kill.first, kill.second);
	}
	for (const std::pair<const unsigned char, int>& completed : rm_completed)
	{
		fprintf(file, "rm_completed = %u, %d\n", completed.first, completed.second);
	}
	for (const std::pair<const unsigned char, int>& aborted : rm_aborted)
	{
		fprintf(file, "rm_aborted = %u, %d\n", aborted.first, aborted.second);
	}
	for (const std::pair<const unsigned char, int>& failed : rm_failed)
	{
		fprintf(file, "rm_failed = %u, %d\n", failed.first, failed.second);
	}

	fprintf(file, "total_cash_earned = %f\n", total_cash_earned);
	fprintf(file, "total_time_played = %f\n", total_time_played);

	for (unsigned int system : systems_visited)
	{
		fprintf(file, "sys_visited = %u\n", system);
	}
	for (unsigned int base : bases_visited)
	{
		fprintf(file, "base_visited = %u\n", base);
	}
	for (unsigned int hole : holes_visited)
	{
		fprintf(file, "holes_visited = %u\n", hole);
	}
}

// One value of the player's save game section. (A count already in a map
// is kept.)
void MPlayerStats::read_value(INI_Reader& ini)
{
	if (ini.is_value("ship_type_killed"))
	{
		ship_types_killed.insert(std::make_pair(static_cast<unsigned int>(ini.get_value_int(0)), ini.get_value_int(1)));
	}
	else if (ini.is_value("rm_completed"))
	{
		rm_completed.insert(std::make_pair(static_cast<unsigned char>(ini.get_value_int(0)), ini.get_value_int(1)));
	}
	else if (ini.is_value("rm_aborted"))
	{
		rm_aborted.insert(std::make_pair(static_cast<unsigned char>(ini.get_value_int(0)), ini.get_value_int(1)));
	}
	else if (ini.is_value("rm_failed"))
	{
		rm_failed.insert(std::make_pair(static_cast<unsigned char>(ini.get_value_int(0)), ini.get_value_int(1)));
	}
	else if (ini.is_value("total_cash_earned"))
	{
		total_cash_earned = ini.get_value_float(0);
	}
	else if (ini.is_value("total_time_played"))
	{
		total_time_played = ini.get_value_float(0);
	}
	else if (ini.is_value("sys_visited"))
	{
		systems_visited.insert(ini.get_value_int(0));
	}
	else if (ini.is_value("base_visited"))
	{
		bases_visited.insert(ini.get_value_int(0));
	}
	else if (ini.is_value("holes_visited"))
	{
		holes_visited.insert(ini.get_value_int(0));
	}
}

// ---- The statistics of MPlayer --------------------------------------------

void MPlayer::add_ship_kill(unsigned int type)
{
	stats.ship_types_killed[type]++;
}

// The time played; the flags timer (NO_TIME: off) runs down with it and
// clears flag 4 when it runs out.
void MPlayer::add_time(float time)
{
	stats.total_time_played += time;
	if (flags_timer != NO_TIME)
	{
		flags_timer -= time;
		if (flags_timer <= 0.0f)
		{
			flags_timer = NO_TIME;
			flags &= ~4u;
		}
	}
}

void MPlayer::add_rm_completed(unsigned char type)
{
	stats.rm_completed[type]++;
}

void MPlayer::add_rm_aborted(unsigned char type)
{
	stats.rm_aborted[type]++;
}

void MPlayer::add_rm_failed(unsigned char type)
{
	stats.rm_failed[type]++;
}

int MPlayer::get_rm_completed(unsigned char type)
{
	std::map<unsigned char, int>::const_iterator it = stats.rm_completed.find(type);
	return it != stats.rm_completed.end() ? it->second : 0;
}

int MPlayer::get_rm_aborted(unsigned char type)
{
	std::map<unsigned char, int>::const_iterator it = stats.rm_aborted.find(type);
	return it != stats.rm_aborted.end() ? it->second : 0;
}

int MPlayer::get_rm_failed(unsigned char type)
{
	std::map<unsigned char, int>::const_iterator it = stats.rm_failed.find(type);
	return it != stats.rm_failed.end() ? it->second : 0;
}

int MPlayer::get_bases_visited() const
{
	return static_cast<int>(stats.bases_visited.size());
}

int MPlayer::get_holes_visited() const
{
	return static_cast<int>(stats.holes_visited.size());
}

int MPlayer::get_systems_visited() const
{
	return static_cast<int>(stats.systems_visited.size());
}

int MPlayer::get_cash_earned() const
{
	return LegacyFtol(stats.total_cash_earned);
}

int MPlayer::get_time_played() const
{
	return LegacyFtol(stats.total_time_played);
}

int MPlayer::get_ship_kill_types() const
{
	return static_cast<int>(stats.ship_types_killed.size());
}

// The ship kills by type: get_ship_kill_types entries.
void MPlayer::get_ship_kills(ShipTypeKills* kills) const
{
	for (const std::pair<const unsigned int, int>& kill : stats.ship_types_killed)
	{
		kills->type = kill.first;
		kills->count = kill.second;
		kills++;
	}
}

// ---- Rank -----------------------------------------------------------------

// The player's rank from his worth by the toughness scale: his reputation's
// rank, and once the story is over (STORY_STATE_END) Server.dll's rank, which only
// rises, and the money he needs for the next one.
void MPlayer::update_rank()
{
	const unsigned int worth = static_cast<unsigned int>(LegacyFtol(get_worth()));

	float next_worth = 0.0f;
	std::vector<ToughnessPoint>::const_iterator last = s_toughness_scale.begin();
	std::vector<ToughnessPoint>::const_iterator it = last;
	for (; it != s_toughness_scale.end(); ++it)
	{
		if (it->first > worth)
		{
			next_worth = static_cast<float>(it->first);
			break;
		}
		last = it;
	}

	// The rank of the last point the worth reached (0 below the first).
	const unsigned int rank = last == it ? 0 : last->second;
	pub::Reputation::SetRank(get_rep(), static_cast<float>(rank));

	if (story_state == STORY_STATE_END)
	{
		int player_rank = 0;
		pub::Player::GetRank(client, player_rank);
		pub::Player::SetMoneyNeededToNextRank(client, GetMoneyNeeded(worth, next_worth, rank, player_rank));
		if (rank > static_cast<unsigned int>(player_rank))
		{
			pub::Player::SetRank(client, rank);
		}
	}
}

// The [PlayerToughnessScale] section ("ptough_graph_pt = worth, rank": the
// worth rising, the rank 1 - 40); multiplayer continues the scale beyond the
// last point, each point an eighth above the one before, up to 999999999.
void ReadToughnessScale(INI_Reader& ini)
{
	int worth = 0;
	while (ini.read_header())
	{
		if (!ini.is_header("PlayerToughnessScale"))
		{
			continue;
		}

		s_toughness_scale.reserve(MAX_RANK + 1);
		while (ini.read_value())
		{
			if (ini.is_value("ptough_graph_pt"))
			{
				ToughnessPoint point(ini.get_value_int(0), ini.get_value_int(1));
				if (point.first < static_cast<unsigned int>(worth))
				{
					point.first = worth;
				}
				worth = point.first;
				point.second = (std::max)(1, (std::min)(MAX_RANK, point.second));
				s_toughness_scale.push_back(point);
			}
		}
		break;
	}

	if (!pub::SinglePlayer())
	{
		// (Grows by at least 1: the shipped game never ended for a scale that
		// ends below a worth of 8.)
		while (worth < MAX_WORTH)
		{
			worth += (std::max)(1, worth / 8);
			s_toughness_scale.push_back(ToughnessPoint(worth, static_cast<int>(s_toughness_scale.size())));
		}
	}
}
