#include <Common/INI_Reader.h>

#include "SpaceClasses.h"

/*
 * ZonePopulation.cpp
 *
 * What a zone of a system spawns (ZonePopulation, NpcClasses.h): the zone's
 * population keys ("encounter" with its "faction" lines,
 * "density_restriction", "population_additive", "tradelane_attack",
 * "max_battle_size", "relief_time"), the spawn of its encounters for SpacePop
 * and the density check that decides whether a zone spawns.
 */

// The ranges of the density check: the near range in single player and in
// multiplayer, the view range; and the distance at which a ship counts as
// arrived at its dock.
float g_density_range = 3750.0f;
float g_density_range_mp = 850.0f + 850.0f + 7500.0f;
float g_density_range2 = 3750.0f;
float g_dock_arrival_range = 2700.0f;

ZonePopulation::ZonePopulation() : density(0), repop_time(10.0f), active(false), populated(false), tradelane_attack(0.0f),
	unknown1C(3.0f), unknown30(-1.0f), population_additive(true), max_battle_size(0), relief_time(15.0f), system(nullptr)
{
}

bool ZonePopulation::read(INI_Reader& ini, SystemInfo* system, SystemZone* zone)
{
	this->system = system;

	if (ini.is_value("encounter"))
	{
		const unsigned int id = CreateID(ini.get_value_string(0));
		const int difficulty = static_cast<int>(ini.get_value_float(1));
		const float weight = ini.get_value_float(2);

		Encounter encounter;
		system->get_zone_encounter(id, encounter);
		encounter.zone = zone->zone;
		encounter.set_difficulty(difficulty);

		if (encounter.factions.size() == 0)
		{
			// The zone's own factions: the "faction" lines right behind.
			weighted_vector<unsigned int> factions;
			INI_Reader::State state;
			for (;;)
			{
				ini.get_state(state);
				if (!ini.read_value())
				{
					break;
				}
				if (!ini.is_value("faction"))
				{
					ini.set_state(state);
					break;
				}

				unsigned int group;
				pub::Reputation::GetReputationGroup(group, ini.get_value_string(0));
				factions.push_back(std::pair<unsigned int, float>(group, ini.get_value_float(1)));
			}
			encounter.factions = factions;
		}

		encounters.push_back(std::pair<Encounter, float>(encounter, weight));
	}
	else if (ini.is_value("density_restriction"))
	{
		EncounterDensity restriction;
		restriction.most = ini.get_value_int(0);
		restriction.ship_class = ini.get_value_string(1);
		density_restrictions.push_back(restriction);
	}
	else if (ini.is_value("population_additive"))
	{
		population_additive = ini.get_value_bool(0);
	}
	else if (ini.is_value("tradelane_attack"))
	{
		// A percentage.
		tradelane_attack = static_cast<float>(ini.get_value_float(0) * 0.01);
	}
	else if (ini.is_value("max_battle_size"))
	{
		max_battle_size = ini.get_value_int(0);
	}
	else if (ini.is_value("relief_time"))
	{
		relief_time = ini.get_value_float(0);
		if (relief_time < 0.0f)
		{
			relief_time = 0.0f;
		}
	}
	else
	{
		return false;
	}

	populated = true;
	return true;
}

int ZonePopulation::spawn(SpawnLocation& spawn, const float& time, const float& scale, const unsigned int& density)
{
	// The encounters that are still running spawn their forced formations.
	int spawned = 0;
	weighted_vector<Encounter>::iterator it = encounters.begin();
	while (it != encounters.end())
	{
		if (it->first.update(time))
		{
			bool forced = true;
			spawned += it->first.spawn(spawn, forced, density_restrictions);
			++it;
		}
		else
		{
			it = encounters.erase(it);
			if (encounters.size() == 0)
			{
				active = false;
			}
		}
	}

	// Then, if the density allows, the first encounter picked by weight that
	// spawns anything.
	int picked = 0;
	if (check_spawn(spawn.transform, scale, density))
	{
		weighted_vector<int> choices;
		choices.reserve(encounters.size());
		int index = 0;
		for (it = encounters.begin(); it != encounters.end(); ++it, ++index)
		{
			choices.push_back(std::pair<int, float>(index, it->second));
		}

		weighted_vector<int>::iterator choice;
		while ((choice = choices.Pick()) != choices.end() && picked == 0)
		{
			bool forced = false;
			picked = encounters[choice->first].first.spawn(spawn, forced, density_restrictions);
			choices.erase(choice);
		}
	}

	return picked + spawned;
}

bool ZonePopulation::check_spawn(const Transform& position, const float& scale, const unsigned int& density)
{
	g_spawn_chance = -0.01f;

	const unsigned int most = density == static_cast<unsigned int>(-1) ? this->density : density;
	const int count = CountShipsInView(system, position, pub::SinglePlayer() ? g_density_range : g_density_range_mp,
		g_density_range2, nullptr);
	if (static_cast<unsigned int>(count) >= most)
	{
		return false;
	}

	// The fewer ships there are, and the shorter the repop time, the likelier
	// a spawn.
	float chance = (static_cast<float>(most) * scale - static_cast<float>(count)) * 0.33333334f /
		(repop_time / scale * 0.33333334f);
	chance = chance > 0.0f ? chance : 0.0f;
	chance = chance < 1.0f ? chance : 1.0f;

	g_spawn_chance = chance;
	return RandomChance(chance);
}

int ZonePopulation::spawn_ships(SpawnLocation& spawn, const float& time, const unsigned int& most)
{
	int spawned = 0;
	weighted_vector<Encounter>::iterator it = encounters.begin();
	while (it != encounters.end())
	{
		if (it->first.update(time))
		{
			bool forced = true;
			spawned += it->first.spawn(spawn, forced, density_restrictions);
			++it;
		}
		else
		{
			it = encounters.erase(it);
			if (encounters.size() == 0)
			{
				active = false;
			}
		}
	}

	// Encounters picked by weight until 'most' ships are out; one that
	// spawns nothing is not picked again.
	int picked = 0;
	weighted_vector<unsigned int> choices;
	choices.reserve(encounters.size());
	unsigned int index = 0;
	for (it = encounters.begin(); it != encounters.end(); ++it, ++index)
	{
		choices.push_back(std::pair<unsigned int, float>(index, it->second));
	}

	weighted_vector<unsigned int>::iterator choice;
	while ((choice = choices.Pick()) != choices.end() && static_cast<unsigned int>(picked + spawned) < most)
	{
		Encounter& encounter = encounters[choice->first].first;
		encounter.update(time);

		bool forced = false;
		const int ships = encounter.spawn(spawn, forced, density_restrictions);
		if (ships != 0)
		{
			picked += ships;
		}
		else
		{
			choices.erase(choice);
		}
	}

	return picked + spawned;
}

unsigned int ZonePopulation::get_density() const
{
	return density;
}

bool ZonePopulation::update_encounters()
{
	for (weighted_vector<Encounter>::iterator it = encounters.begin(); it != encounters.end(); ++it)
	{
		if (!it->first.update(0.0f))
		{
			active = false;
			return false;
		}
	}

	active = true;
	return true;
}
