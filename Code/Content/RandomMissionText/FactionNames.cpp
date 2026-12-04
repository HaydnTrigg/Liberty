#include <stdint.h>
#include <string.h>

#include <list>
#include <utility>

#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ContentInternal.h"

/*
 * FactionNames.cpp
 *
 * The names a faction gives its NPCs: first and last names (by gender),
 * formation designations with a number 0 - 19, and the names of large
 * ships, all string resource ids from the faction's [FactionProps] section.
 * The pickers prefer a name that is not in use; a name given out is counted
 * as used until it is released, at once or 30 s later (SpaceSupport hands
 * the timer to ReleaseNames).
 */

namespace
{
	typedef std::pair<unsigned int, unsigned int> NamePair;

	// The timers that give released names back, one per kind of name; the
	// timer's data is the faction's group.
	const unsigned int s_name_timer = NextTimerId();
	const unsigned int s_large_ship_timer = NextTimerId();
	const unsigned int s_formation_timer = NextTimerId();

	// How long a released name stays in use.
	const float RELEASE_DELAY = 30.0f;

	// The numbers of a formation designation: 0 .. FORMATION_NUMBERS - 1.
	const int FORMATION_NUMBERS = 20;

	// Searches the candidates start, start + 1 ... (modulo 'count', from a
	// random start) for one that 'is_free' accepts; true if one did.
	template <class IsFree>
	bool SearchFree(int count, IsFree is_free)
	{
		const int start = RandomIndex(count);
		for (int tried = 0; tried < count; tried++)
		{
			if (is_free((start + tried) % count))
			{
				return true;
			}
		}
		return false;
	}

	void StartReleaseTimer(unsigned int timer_id, unsigned int group)
	{
		pub::Controller::TimerExpired timer(timer_id);
		timer.data = reinterpret_cast<const void*>(static_cast<uintptr_t>(group));
		pub::SetTimer(g_space_support_id, timer, RELEASE_DELAY);
	}
}

FactionNames::FactionNames() : large_ship_desig(0), short_name(0), middle_rank(0), high_rank(0)
{
	memset(rank_desigs, 0, sizeof(rank_desigs));
	memset(texts, 0, sizeof(texts));
}

FactionNames::~FactionNames()
{
}

// The name values of a [FactionProps] section; true for a name range.
bool FactionNames::read(INI_Reader& ini)
{
	// "first, last" of a name range (just "first": one name).
	const auto add_range = [&ini](NameRange& range)
	{
		const unsigned int first = ini.get_value_int(0);
		const int last = ini.is_value_empty(1) ? static_cast<int>(first) : ini.get_value_int(1);
		range.add(first, last);
	};

	if (ini.is_value("affiliation"))
	{
		pub::Reputation::GetReputationGroup(group, ini.get_value_string());
		pub::Reputation::GetShortGroupName(group, short_name);
	}
	else if (ini.is_value("firstname"))
	{
		// not used
	}
	else if (ini.is_value("firstname_male"))
	{
		add_range(male_names);
		return true;
	}
	else if (ini.is_value("firstname_female"))
	{
		add_range(female_names);
		return true;
	}
	else if (ini.is_value("lastname"))
	{
		add_range(last_names);
		return true;
	}
	else if (ini.is_value("formation_desig"))
	{
		add_range(formation_desigs);
		return true;
	}
	else if (ini.is_value("large_ship_names"))
	{
		add_range(large_ship_names);
		return true;
	}
	else if (ini.is_value("large_ship_desig"))
	{
		large_ship_desig = ini.get_value_int(0);
	}
	else if (ini.is_value("rank_desig"))
	{
		// "rank_desig = low, middle, high, first middle rank, first high rank"
		for (int i = 0; i < 3; i++)
		{
			rank_desigs[i] = ini.get_value_int(i);
		}
		middle_rank = ini.get_value_int(3);
		high_rank = ini.get_value_int(4);
	}

	return false;
}

unsigned int FactionNames::get_large_ship_desig() const
{
	return large_ship_desig;
}

unsigned int FactionNames::get_short_name() const
{
	return short_name;
}

unsigned int FactionNames::get_text(int index) const
{
	return texts[index];
}

unsigned int FactionNames::get_rank_desig(const int& rank) const
{
	if (rank < middle_rank)
	{
		return rank_desigs[0];
	}
	if (rank < high_rank)
	{
		return rank_desigs[1];
	}
	return rank_desigs[2];
}

// A first name of the gender and a last name that are not in use together
// (only the ones asked for: a missing one is 1); true if the pair was free.
// When every pair is in use, random names.
bool FactionNames::pick_name(unsigned int* first, unsigned int* last, int gender, bool use)
{
	const NameRange& firsts = gender == 1 ? male_names : female_names;
	const int first_count = firsts.count;
	const int last_count = last_names.count;
	const unsigned int pairs = first_count * last_count;
	unsigned int first_name = 0;
	unsigned int last_name = 0;
	bool found;

	const auto is_free = [this](unsigned int first_id, unsigned int last_id)
	{
		return !names_used.contains(CountedKey<NamePair>(NamePair(first_id, last_id)));
	};

	if (names_used.size() < pairs)
	{
		if (first != nullptr && last != nullptr)
		{
			// The first names from a random start, for each the last names
			// from a random start, until a pair is free.
			const int start = RandomIndex(first_count);
			int i = 0;
			for (; i < first_count; i++)
			{
				first_name = firsts.get((start + i) % first_count);
				if (SearchFree(last_count, [&](int index)
				{
					last_name = last_names.get(index);
					return is_free(first_name, last_name);
				}))
				{
					break;
				}
			}
			found = i < first_count;
		}
		else if (last != nullptr)
		{
			first_name = 1;
			found = SearchFree(last_count, [&](int index)
			{
				last_name = last_names.get(index);
				return is_free(first_name, last_name);
			});
		}
		else
		{
			last_name = 1;
			found = SearchFree(first_count, [&](int index)
			{
				first_name = firsts.get(index);
				return is_free(first_name, last_name);
			});
		}
	}
	else
	{
		first_name = first != nullptr ? firsts.get(RandomIndex(first_count)) : 1;
		last_name = last != nullptr ? last_names.get(RandomIndex(last_count)) : 1;
		found = false;
	}

	if (use)
	{
		names_used.use(NamePair(first_name, last_name));
	}

	if (first != nullptr)
	{
		*first = first_name;
	}
	if (last != nullptr)
	{
		*last = last_name;
	}
	return found;
}

// A formation designation and a number that are not in use together; true
// if the pair was free. When every pair is in use, random ones.
bool FactionNames::pick_formation(unsigned int& designation, int& number, bool use)
{
	const int count = formation_desigs.count;
	const unsigned int pairs = FORMATION_NUMBERS * count;

	if (formations_used.size() < pairs)
	{
		// The designations from a random start, for each the numbers from a
		// random start, until a pair is free.
		const int start = RandomIndex(count);
		int i = 0;
		for (; i < count; i++)
		{
			designation = formation_desigs.get((start + i) % count);
			if (SearchFree(FORMATION_NUMBERS, [&](int index)
			{
				number = index;
				return !formations_used.contains(CountedKey<NamePair>(NamePair(designation, number)));
			}))
			{
				break;
			}
		}

		if (use)
		{
			formations_used.use(NamePair(designation, number));
		}
		return i < count;
	}

	designation = formation_desigs.get(RandomIndex(count));
	number = RandomIndex(FORMATION_NUMBERS);
	if (use)
	{
		use_formation(designation, number);
	}
	return false;
}

// A large ship name that is not in use (any one if all are: false).
bool FactionNames::pick_large_ship_name(unsigned int& name, bool use)
{
	const int count = large_ship_names.count;

	if (large_ships_used.size() < static_cast<unsigned int>(count))
	{
		// The names from a random start until one is free.
		int i = RandomIndex(count);
		unsigned int pick;
		do
		{
			pick = large_ship_names.get(i % count);
			i++;
		} while (large_ships_used.contains(CountedKey<unsigned int>(pick)));

		if (use)
		{
			large_ships_used.use(pick);
		}
		name = pick;
		return true;
	}

	const unsigned int pick = large_ship_names.get(RandomIndex(count));
	if (use)
	{
		large_ships_used.use(pick);
	}
	name = pick;
	return false;
}

// A formation an NPC brings along is in use.
void FactionNames::use_formation(unsigned int designation, int number)
{
	formations_used.use(NamePair(designation, number));
}

void FactionNames::release_name(int first, int last, bool now)
{
	if (now)
	{
		names_used.release(NamePair(first, last), nullptr);
	}
	else
	{
		names_released.push_back(std::pair<int, int>(first, last));
		StartReleaseTimer(s_name_timer, group);
	}
}

void FactionNames::release_large_ship_name(unsigned int name, bool now)
{
	if (now)
	{
		large_ships_used.release(name, nullptr);
	}
	else
	{
		large_ships_released.push_back(name);
		StartReleaseTimer(s_large_ship_timer, group);
	}
}

void FactionNames::release_formation(int designation, int number, bool now)
{
	if (now)
	{
		formations_used.release(NamePair(designation, number), nullptr);
	}
	else
	{
		formations_released.push_back(std::pair<int, int>(designation, number));
		StartReleaseTimer(s_formation_timer, group);
	}
}

// The release timer of a kind of name ran out: the faction's oldest released
// name of that kind is free again.
void ReleaseNames(const pub::Controller::TimerExpired& timer)
{
	const unsigned int group = static_cast<unsigned int>(reinterpret_cast<uintptr_t>(timer.data));

	if (timer.id == s_name_timer)
	{
		FactionNames* names = FindFactionNames(group);
		const std::pair<int, int> name = names->names_released.front();
		names->release_name(name.first, name.second, true);
		names->names_released.pop_front();
	}
	else if (timer.id == s_large_ship_timer)
	{
		FactionNames* names = FindFactionNames(group);
		const unsigned int name = names->large_ships_released.front();
		names->release_large_ship_name(name, true);
		names->large_ships_released.pop_front();
	}
	else if (timer.id == s_formation_timer)
	{
		FactionNames* names = FindFactionNames(group);
		const std::pair<int, int> formation = names->formations_released.front();
		names->release_formation(formation.first, formation.second, true);
		names->formations_released.pop_front();
	}
}
