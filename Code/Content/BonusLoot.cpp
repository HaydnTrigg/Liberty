#include <string.h>

#include <map>
#include <utility>
#include <vector>

#include <Common/INI_Reader.h>
#include <Common/weighted_vector.h>
#include <Server/pub.h>

#include "EncounterClasses.h"

/*
 * BonusLoot.cpp
 *
 * The bonus loot of the random missions (RandomMissions\RMLootInfo.ini,
 * read by the vignettes): the chance that a vignette drops some ([Global]
 * BonusLootDropChance) and per reputation group the [RMBonusLoot] entries
 * with their difficulty range and weight. A vignette picks one entry by
 * weight among those of its enemy group and of every group ("faction =
 * all").
 */

namespace
{
	// The group of the entries for every group.
	const unsigned int ANY_GROUP = static_cast<unsigned int>(-1);

	// The [RMBonusLoot] entries by group, each with its weight.
	typedef std::vector<std::pair<BonusLoot, float>> BonusLootList;
	std::map<unsigned int, BonusLootList> s_bonus_loot;

	// [Global] BonusLootDropChance, 0 .. 1.
	float s_bonus_loot_chance = 0.0f;

	// One [RMBonusLoot] block: its entry goes to each of its groups.
	void ReadBonusLootBlock(INI_Reader& ini)
	{
		std::pair<BonusLoot, float> loot(BonusLoot(), 0.0f);
		VectorSet<unsigned int> groups;

		while (ini.read_value())
		{
			if (ini.is_value("archetype"))
			{
				pub::GetEquipmentID(loot.first.archetype, ini.get_value_string(0));
			}
			else if (ini.is_value("num_to_drop"))
			{
				loot.first.min_count = ini.get_value_int(0);
				loot.first.max_count = ini.is_value_empty(1) ? loot.first.min_count : ini.get_value_int(1);
			}
			else if (ini.is_value("faction"))
			{
				if (_stricmp(ini.get_value_string(0), "all") == 0)
				{
					groups.insert(ANY_GROUP);
				}
				else
				{
					for (unsigned int i = 0; !ini.is_value_empty(i); i++)
					{
						unsigned int group;
						pub::Reputation::GetReputationGroup(group, ini.get_value_string(i));
						groups.insert(group);
					}
				}
			}
			else if (ini.is_value("difficulty_range"))
			{
				loot.first.min_difficulty = ini.get_value_float(0);
				loot.first.max_difficulty = ini.get_value_float(1);
			}
			else if (ini.is_value("weight"))
			{
				loot.second = static_cast<float>(ini.get_value_int(0));
			}
		}

		for (unsigned int group : groups)
		{
			s_bonus_loot[group].push_back(loot);
		}
	}

	// The entries of a list whose difficulty range has the difficulty.
	void AddBonusLootChoices(weighted_vector<const BonusLoot*>& choices, const BonusLootList& loots, float difficulty)
	{
		for (const std::pair<BonusLoot, float>& loot : loots)
		{
			if (loot.first.min_difficulty <= difficulty && difficulty <= loot.first.max_difficulty)
			{
				choices.push_back(std::pair<const BonusLoot*, float>(&loot.first, loot.second));
			}
		}
	}
}

const BonusLoot* PickBonusLoot(unsigned int group, float difficulty)
{
	weighted_vector<const BonusLoot*> choices;

	std::map<unsigned int, BonusLootList>::const_iterator any = s_bonus_loot.find(ANY_GROUP);
	std::map<unsigned int, BonusLootList>::const_iterator own = s_bonus_loot.find(group);
	if (any != s_bonus_loot.end())
	{
		AddBonusLootChoices(choices, any->second, difficulty);
	}
	if (own != s_bonus_loot.end())
	{
		AddBonusLootChoices(choices, own->second, difficulty);
	}

	// No choice, or all the weights 0: Pick returns the end.
	weighted_vector<const BonusLoot*>::iterator choice = choices.Pick();
	return choice != choices.end() ? choice->first : nullptr;
}

float GetBonusLootChance()
{
	return s_bonus_loot_chance;
}

void ReadBonusLoot(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (ini.is_header("Global"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("BonusLootDropChance"))
				{
					// Clamped to 0 .. 1 (not a number: 0).
					const float chance = ini.get_value_float(0);
					if (chance > 0.0f && !(chance < 1.0f))
					{
						s_bonus_loot_chance = 1.0f;
					}
					else if (!(chance > 0.0f))
					{
						s_bonus_loot_chance = 0.0f;
					}
					else
					{
						s_bonus_loot_chance = chance;
					}
				}
			}
		}
		else if (ini.is_header("RMBonusLoot"))
		{
			ReadBonusLootBlock(ini);
		}
	}
}
