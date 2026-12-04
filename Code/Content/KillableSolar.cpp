#include <map>
#include <vector>

#include <Common/INI_Reader.h>

#include "ContentInternal.h"

/*
 * KillableSolar.cpp
 *
 * What a random mission's vignette can make the player destroy or carry:
 * the [KillableSolar] sections of RandomMissions\KillableSolars.ini and the
 * [critical_loot] sections of RandomMissions\VignetteCriticalLoot.ini. The
 * vignette tree's loader reads both files; its nodes pick from them.
 */

namespace
{
	// The killable solars by nickname id, the critical loot records.
	std::map<unsigned int, KillableSolar> killable_solars;
	std::vector<VignetteCriticalLoot> critical_loots;

	// The zone property bits of the "only_allowed_in_zone_type" names ("all"
	// adds none: any zone).
	const NamedValue ZONE_TYPE_NAMES[] =
	{
		{ "rock", 0x40 },
		{ "debris", 0x80 },
		{ "ice", 0x100 },
		{ "lava", 0x200 },
		{ "crystal", 0x800 },
	};

	// The reputation groups of a "faction" value ("all", or a list of
	// groups).
	void ReadFactions(INI_Reader& ini, bool& all_factions, VectorSet<unsigned int>& factions)
	{
		if (_stricmp(ini.get_value_string(), "all") == 0)
		{
			all_factions = true;
			return;
		}

		all_factions = false;
		for (unsigned int i = 0; !ini.is_value_empty(i); i++)
		{
			unsigned int group;
			pub::Reputation::GetReputationGroup(group, ini.get_value_string(i));
			factions.insert(group);
		}
	}
}

// A section is kept when it has a nickname, a solar type, factions, an
// archetype and a loadout, 0 < min <= max hit points and 0 <= min <= max <= 100
// difficulty; the hit points are cut to the archetype's.
void ReadKillableSolars(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("KillableSolar"))
		{
			continue;
		}

		KillableSolar solar;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				solar.nickname = ini.get_value_string();
			}
			else if (ini.is_value("solar_type"))
			{
				FindNamedValue(g_solar_kinds, 4, ini.get_value_string(), solar.kind);
			}
			else if (ini.is_value("string_id"))
			{
				solar.string_id = ini.get_value_int(0);
			}
			else if (ini.is_value("faction"))
			{
				ReadFactions(ini, solar.all_factions, solar.factions);
			}
			else if (ini.is_value("archetype"))
			{
				solar.archetype = pub::GetNicknameId(ini.get_value_string());
			}
			else if (ini.is_value("loadout"))
			{
				pub::GetLoadoutID(solar.loadout, ini.get_value_string());
			}
			else if (ini.is_value("hitpoints"))
			{
				solar.min_hit_points = static_cast<float>(ini.get_value_int(0));
				if (ini.is_value_empty(1))
				{
					solar.max_hit_points = solar.min_hit_points;
				}
				else
				{
					solar.max_hit_points = static_cast<float>(ini.get_value_int(1));
				}
			}
			else if (ini.is_value("difficulty"))
			{
				solar.min_difficulty = ini.get_value_float(0);
				solar.max_difficulty = ini.get_value_float(1);
			}
			else if (ini.is_value("only_allowed_in_zone_type"))
			{
				solar.zone_types = 0;
				for (unsigned int i = 0; !ini.is_value_empty(i); i++)
				{
					unsigned long bit = 0;
					FindNamedValue(ZONE_TYPE_NAMES, _countof(ZONE_TYPE_NAMES), ini.get_value_string(i), bit);
					solar.zone_types |= bit;
				}
			}
			else if (ini.is_value("pilot_choices"))
			{
				solar.pilot_choices = ini.get_value_int(0);
			}
		}

		if (!solar.nickname.IsEmpty() && solar.kind != -1 && (solar.all_factions || !solar.factions.empty()) &&
			solar.archetype != 0 && solar.loadout != 0 && solar.min_hit_points > 0.0f &&
			solar.max_hit_points >= solar.min_hit_points && solar.min_difficulty >= DIFFICULTY_MIN &&
			solar.min_difficulty <= solar.max_difficulty && solar.max_difficulty <= DIFFICULTY_MAX)
		{
			int hit_points;
			pub::GetMaxHitPoints(solar.archetype, hit_points);
			if (solar.max_hit_points > static_cast<float>(hit_points))
			{
				solar.min_hit_points = static_cast<float>(hit_points);
				solar.max_hit_points = solar.min_hit_points;
			}

			killable_solars.insert(std::map<unsigned int, KillableSolar>::value_type(solar.nickname.get_id(), solar));
		}
	}
}

// A random killable solar of a faction and a kind for a difficulty whose zone
// types are all among the zone properties (null if none fits). Every fitting
// solar is equally likely.
const KillableSolar* PickKillableSolar(unsigned int faction, int kind, unsigned long properties, float difficulty)
{
	std::vector<const KillableSolar*> solars;
	for (const std::pair<const unsigned int, KillableSolar>& entry : killable_solars)
	{
		const KillableSolar& solar = entry.second;
		if ((solar.all_factions || solar.factions.contains(faction)) && solar.kind == kind &&
			solar.min_difficulty <= difficulty && difficulty <= solar.max_difficulty &&
			(properties | solar.zone_types) == properties)
		{
			solars.push_back(&solar);
		}
	}

	return !solars.empty() ? *RandomElement(solars) : nullptr;
}

// Every section adds a record.
void ReadVignetteCriticalLoot(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("critical_loot"))
		{
			continue;
		}

		critical_loots.push_back(VignetteCriticalLoot());
		VignetteCriticalLoot& loot = critical_loots.back();

		while (ini.read_value())
		{
			if (ini.is_value("faction"))
			{
				ReadFactions(ini, loot.all_factions, loot.factions);
			}
			else if (ini.is_value("archetype"))
			{
				pub::GetEquipmentID(loot.archetype, ini.get_value_string(0));
			}
			else if (ini.is_value("name"))
			{
				loot.name = ini.get_value_int(0);
			}
			else if (ini.is_value("why_desired"))
			{
				loot.why_desired = ini.get_value_int(0);
				loot.why_desired2 = ini.get_value_int(1);
			}
			else if (ini.is_value("type"))
			{
				for (unsigned int i = 0; !ini.is_value_empty(i); i++)
				{
					const char* type = ini.get_value_string(i);
					if (_stricmp(type, "destroy") == 0)
					{
						loot.types.insert(1);
					}
					else if (_stricmp(type, "tractor") == 0)
					{
						loot.types.insert(2);
					}
					else if (_stricmp(type, "return") == 0)
					{
						loot.types.insert(3);
					}
				}
			}
		}
	}
}

// A random critical loot record of a faction for a vignette type (1 destroy,
// 2 tractor, 3 return; null if there is none).
const VignetteCriticalLoot* FindCriticalLoot(unsigned int faction, unsigned int type)
{
	std::vector<const VignetteCriticalLoot*> found;
	for (const VignetteCriticalLoot& loot : critical_loots)
	{
		if ((loot.all_factions || loot.factions.contains(faction)) && loot.types.contains(type))
		{
			found.push_back(&loot);
		}
	}

	return !found.empty() ? *RandomElement(found) : nullptr;
}
