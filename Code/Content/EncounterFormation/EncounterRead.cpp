#include <stdlib.h>
#include <string.h>

#include <Common/INI_Reader.h>
#include <Common/TString.h>

#include "ContentInternal.h"
#include "SpaceClasses.h"

/*
 * EncounterRead.cpp
 *
 * Reading an encounter file: its [EncounterFormation] sections (the ships of
 * a formation, how they feel about the other formations, how they arrive)
 * and its [Creation] sections (the permutations: which formations spawn
 * together, with a weight). SystemInfo reads one for each
 * [EncounterParameters] of a system file; the zones copy it (ZonePopulation).
 */

Encounter::Encounter()
	: system(0), zone(0), period(0.0f), last_time(-1.0f), difficulty(-1)
{
}

Encounter::Encounter(INI_Reader& ini, const ID_String& nickname, const unsigned int& system)
	: nickname(nickname), system(system), zone(0), period(0.0f), last_time(-1.0f), difficulty(-1)
{
	permutation = permutations.end();
	read(ini);
}

// Every class line gets the class "diff<n>" of the encounter's level plus the
// line's own difficulty (at least 1).
void Encounter::set_difficulty(int level)
{
	if (difficulty != -1)
	{
		return;
	}

	difficulty = level;
	for (EncounterFormation& formation : formations)
	{
		for (FormationShip& ship : formation.ships)
		{
			if (!ship.classes.empty())
			{
				TString<10> name;
				const int ship_difficulty = ship.difficulty + difficulty;
				name.format("diff%d", ship_difficulty < 1 ? 1 : ship_difficulty);
				ship.classes.insert(CreateID(name));
			}
		}
	}
}

// The sections of the encounter file; true if the first formation has ships.
// Without a [Creation] section the one permutation is all formations, weight
// 1.
bool Encounter::read(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (ini.is_header("EncounterFormation"))
		{
			formations.push_back(EncounterFormation(ini));
		}
		else if (ini.is_header("Creation"))
		{
			read_creation(ini);
		}
	}

	const bool ok = !formations.empty() && !formations[0].ships.empty();

	if (permutations.empty())
	{
		EncounterPermutation all;
		for (unsigned int i = 0; i < formations.size(); i++)
		{
			EncounterFormationRef entry;
			entry.formation = i;
			entry.forced = false;
			all.push_back(entry);
		}
		permutations.push_back(std::pair<EncounterPermutation, float>(all, 1.0f));
	}

	return ok;
}

// The "permutation" values of a [Creation] section: the formations ("0+1+2*":
// indices; a '*' marks the one before it as forced), the weight and the
// period of the encounter (the third value, optional).
void Encounter::read_creation(INI_Reader& ini)
{
	EncounterPermutation list;
	EncounterFormationRef entry;

	while (ini.read_value())
	{
		list.clear();
		if (!ini.is_value("permutation"))
		{
			continue;
		}

		const char* text = ini.get_value_string(0);
		const int length = static_cast<int>(strlen(text));
		int i = 0;

		while (i < length && text[i] == ' ')
		{
			i++;
		}
		entry.forced = false;
		entry.formation = static_cast<int>(ParseNumber(text + i));
		list.push_back(entry);
		while (i < length && text[i] >= '0' && text[i] <= '9')
		{
			i++;
		}
		while (i < length)
		{
			while (i < length && (text[i] == ' ' || text[i] == '+'))
			{
				i++;
			}
			if (i == length)
			{
				break;
			}
			if (text[i] == '*')
			{
				list.back().forced = true;
				i++;
				continue;
			}
			entry.formation = static_cast<int>(ParseNumber(text + i));
			entry.forced = false;
			list.push_back(entry);
			while (i < length && text[i] >= '0' && text[i] <= '9')
			{
				i++;
			}
		}

		const float weight = static_cast<float>(ini.get_value_int(1));
		permutations.push_back(std::pair<EncounterPermutation, float>(list, weight));
		if (!ini.is_value_empty(2))
		{
			period = static_cast<float>(ini.get_value_int(2));
		}
	}
}

EncounterFormation::EncounterFormation(INI_Reader& ini)
	: feeling_type(0), reroll(2), feeling(7), unknown0C(-1), target(-1), faction(static_cast<unsigned int>(-1)),
	behavior(0), creation_distance(1500.0), times_to_create(-1), allow_simultaneous(true), created(0), longevity(24)
{
	arrival.assign(9, true);
	read(ini);
}

// "group_reroll_frequency" and "feeling_to_formation" (the other feeling
// keys lead here but change nothing).
void EncounterFormation::read_feeling(INI_Reader& ini)
{
	target = -1;
	if (ini.is_value("group_reroll_frequency"))
	{
		const char* value = ini.get_value_string(0);
		if (value == nullptr)
		{
			reroll = 2;
		}
		else if (strcmp(value, "synch") == 0)
		{
			reroll = 1;
		}
		else if (strcmp(value, "every") == 0)
		{
			reroll = 2;
		}
		else if (strcmp(value, "once") == 0)
		{
			reroll = 0;
		}
	}
	else if (ini.is_value("feeling_to_formation"))
	{
		feeling_type = 1;

		const char* value = ini.get_value_string(0);
		if (strcmp(value, "friendly") == 0)
		{
			feeling = 1;
		}
		else if (strcmp(value, "hostile") == 0)
		{
			feeling = 4;
		}
		else if (strcmp(value, "same") == 0)
		{
			feeling = 8;
		}
		else if (strcmp(value, "any") == 0)
		{
			feeling = 7;
		}
		reroll = 2;
		target = ini.get_value_int(1);
	}
}

// The values of an [EncounterFormation] section; true if it has ships.
bool EncounterFormation::read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("ship_by_class"))
		{
			FormationShip ship;
			ship.lowest = ini.get_value_int(0);
			ship.highest = ini.get_value_int(1);
			ship.classes.insert(CreateID(ini.get_value_string(2)));
			if (!ini.is_value_empty(3))
			{
				ship.difficulty = ini.get_value_int(3);
			}
			ships.push_back(ship);
		}
		else if (ini.is_value("ship_by_npc_arch"))
		{
			FormationShip ship;
			ship.lowest = ini.get_value_int(0);
			ship.highest = ini.get_value_int(1);
			ship.npc_ship_arch = ini.get_value_string(2);
			ships.push_back(ship);
		}
		else if (ini.is_value("make_class"))
		{
			if (!ships.empty())
			{
				FormationShip& ship = ships.back();
				for (unsigned int i = 0; !ini.is_value_empty(i); i++)
				{
					ship.make_class.insert(CreateID(ini.get_value_string(i)));
				}
			}
		}
		else if (ini.is_value("pilot"))
		{
			// Read by the NPC ship archetypes, not here.
		}
		else if (ini.is_value("pilot_job"))
		{
			if (!ships.empty())
			{
				ships.back().pilot = ini.get_value_string();
			}
		}
		else if (ini.is_value("formation"))
		{
			if (formation.IsEmpty() && formation_by_class.IsEmpty())
			{
				formation = ini.get_value_string();
			}
		}
		else if (ini.is_value("formation_by_class"))
		{
			if (formation_by_class.IsEmpty() && formation.IsEmpty())
			{
				formation_by_class = ini.get_value_string();
			}
		}
		else if (ini.is_value("behavior"))
		{
			behavior = GetMetaBehaviorType(ini.get_value_string());
		}
		else if (ini.is_value("arrival"))
		{
			read_arrival(ini);
		}
		else if (ini.is_value("longevity"))
		{
			longevity = ini.get_value_int(0);
		}
		else if (ini.is_value("allow_simultaneous_creation"))
		{
			const char* value = ini.get_value_string();
			if (strcmp(value, "yes") == 0 || strcmp(value, "true") == 0)
			{
				allow_simultaneous = true;
			}
			else if (strcmp(value, "no") == 0 || strcmp(value, "false") == 0)
			{
				allow_simultaneous = false;
			}
		}
		else if (ini.is_value("zone_creation_distance"))
		{
			creation_distance = ini.get_value_int(0);
		}
		else if (ini.is_value("times_to_create"))
		{
			if (strcmp(ini.get_value_string(), "infinite") == 0)
			{
				times_to_create = -1;
			}
			else
			{
				times_to_create = ini.get_value_int(0);
			}
		}
		else if ((ini.is_value("feeling_to_local") || ini.is_value("feeling_to_group") ||
			ini.is_value("feeling_to_formation") || ini.is_value("explicit_group")) && feeling_type == 0)
		{
			read_feeling(ini);
		}
	}

	return !ships.empty();
}

// "arrival": the ways the formation may arrive ("all", "tradelane",
// "object_all", "object_docking_ring", "object_capital", "object_jump_gate",
// "object_station", "cruise", "buzz"; a '-' in front excludes one).
void EncounterFormation::read_arrival(INI_Reader& ini)
{
	arrival.assign(9, false);

	for (unsigned int i = 0; !ini.is_value_empty(i); i++)
	{
		const char* value = ini.get_value_string(i);
		const bool on = *value != '-';
		char name[50];

		TStringCopy(name, sizeof(name), on ? value : value + 1);
		if (_stricmp(name, "all") == 0)
		{
			for (int method = 1; method <= 8; method++)
			{
				arrival[method] = on;
			}
		}
		else if (_stricmp(name, "tradelane") == 0)
		{
			arrival[1] = on;
		}
		else if (_stricmp(name, "object_all") == 0)
		{
			arrival[3] = on;
			arrival[4] = on;
			arrival[5] = on;
			arrival[6] = on;
		}
		else if (_stricmp(name, "object_docking_ring") == 0)
		{
			arrival[3] = on;
		}
		else if (_stricmp(name, "object_capital") == 0)
		{
			arrival[6] = on;
		}
		else if (_stricmp(name, "object_jump_gate") == 0)
		{
			arrival[4] = on;
		}
		else if (_stricmp(name, "object_station") == 0)
		{
			arrival[5] = on;
		}
		else if (_stricmp(name, "cruise") == 0)
		{
			arrival[7] = on;
		}
		else if (_stricmp(name, "buzz") == 0)
		{
			arrival[8] = on;
		}
	}
}
