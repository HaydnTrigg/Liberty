#include <stdlib.h>
#include <string.h>

#include <map>
#include <vector>

#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <Server/pub.h>

#include "ContentInternal.h"

/*
 * FactionProps.cpp
 *
 * The faction tables of missions\faction_prop.ini: per reputation group its
 * [FactionProps] section (FactionProps: its NPC ships, costumes, voices,
 * formations, cargo scans, legality) and the names its NPCs are given
 * (FactionNames, FactionNames.cpp), plus the market goods of
 * equipment\commodities_per_faction.ini. ContentData loads them once.
 */

namespace
{
	// The [FactionProps] records and the names of the factions by reputation
	// group.
	std::map<unsigned int, FactionProps> s_faction_props;
	std::map<unsigned int, FactionNames> s_faction_names;

	// Every reputation group the server knows (LoadFactionProps).
	VectorSet<unsigned int> s_faction_groups;

	// The text ids FactionNames::texts gets from "Legality": the lawful and
	// the unlawful faction's text, and the one both have.
	const unsigned int TEXT_LAWFUL = 16500;
	const unsigned int TEXT_UNLAWFUL = 16501;
	const unsigned int TEXT_LEGALITY = 16502;

	// Collects every reputation group into s_faction_groups.
	struct GroupCollector : public pub::Reputation::Enumerator
	{
		bool process(unsigned int group) override
		{
			s_faction_groups.insert(group);
			return true;
		}
	};
}

// ---- NameRange ----------------------------------------------------------

// 0 for an index past the ids (none for an empty range).
unsigned int NameRange::get(unsigned int index) const
{
	if (index >= static_cast<unsigned int>(count))
	{
		return 0;
	}

	std::vector<std::pair<unsigned int, int>>::const_iterator it = ranges.begin();
	unsigned int size = it->second - it->first + 1;

	while (size <= index)
	{
		++it;
		index -= size;
		size = it->second - it->first + 1;
	}

	return it->first + index;
}

bool NameRange::empty() const
{
	return count == 0;
}

// ---- FactionProps -------------------------------------------------------

FactionProps::FactionProps() : jump_preference(0), legality(0), singular(true), mc_costume(0)
{
}

bool FactionProps::get_formation(const unsigned int& id, unsigned int& formation) const
{
	std::map<unsigned int, unsigned int>::const_iterator it = formations.find(id);
	if (it == formations.end())
	{
		return false;
	}

	formation = it->second;
	return true;
}

bool FactionProps::pick_costume(int gender, Costume& costume) const
{
	std::vector<unsigned int> matches;
	matches.reserve(costumes.size());
	for (unsigned int i = 0; i < costumes.size(); i++)
	{
		int costume_gender;
		pub::GF::GetCostumeSkeletonGender(costumes[i], costume_gender);
		if (gender == costume_gender)
		{
			matches.push_back(i);
		}
	}

	if (matches.empty())
	{
		return false;
	}

	costume = costumes[matches[RandomIndex(static_cast<int>(matches.size()))]];
	return true;
}

bool FactionProps::pick_voice(unsigned int flags, unsigned int& voice) const
{
	// Random voices until one has all the flags; each is tried once.
	std::vector<unsigned int> candidates(voices);
	while (!candidates.empty())
	{
		std::vector<unsigned int>::iterator it = RandomElement(candidates);
		const VoiceInfo* info = FindVoiceInfo(*it);
		if (info != nullptr && info->has(flags))
		{
			voice = *it;
			return true;
		}

		candidates.erase(it);
	}

	return false;
}

bool FactionProps::pick_gender(int& gender) const
{
	// Male (1) as often as the faction has male voices (flag 1), else female.
	unsigned int males = 0;
	for (unsigned int voice : voices)
	{
		const VoiceInfo* info = FindVoiceInfo(voice);
		if (info != nullptr && info->has(1))
		{
			males++;
		}
	}

	if (voices.empty())
	{
		return false;
	}

	gender = static_cast<unsigned int>(RandomIndex(static_cast<int>(voices.size()))) < males ? 1 : 2;
	return true;
}

// ---- The tables ---------------------------------------------------------

void LoadFactionProps(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("FactionProps"))
		{
			continue;
		}

		FactionProps props;
		FactionNames names;
		unsigned int group = static_cast<unsigned int>(-1);

		while (ini.read_value())
		{
			if (ini.is_value("affiliation"))
			{
				pub::Reputation::GetReputationGroup(group, ini.get_value_string());
				names.read(ini);
			}
			else if (ini.is_value("scan_announce"))
			{
				props.scan.announce = ini.get_value_bool(0);
			}
			else if (ini.is_value("formation"))
			{
				const unsigned int id = CreateID(ini.get_value_string(0));
				const unsigned int formation = CreateID(ini.get_value_string(1));
				props.formations.insert(std::make_pair(id, formation));	// the first one of an id counts
			}
			else if (ini.is_value("scan_chance"))
			{
				props.scan.chance = ini.get_value_float(0);
			}
			else if (ini.is_value("npc_ship"))
			{
				props.npc_ships.push_back(CreateID(ini.get_value_string()));
			}
			else if (ini.is_value("scan_for_cargo"))
			{
				ScanCargo cargo;
				unsigned int good;
				pub::GetGoodID(good, ini.get_value_string(0));
				pub::SpaceObj::GetArchetypeID(good, cargo.archetype);

				// Levels other than 0 - 2 count as 0.
				const int level = ini.get_value_int(1);
				if (level >= 0 && level <= 2)
				{
					cargo.level = level;
				}

				props.scan.cargo.insert(cargo);
			}
			else if (props.read_comm_ini_data(ini))
			{
				// the comm values (CommReferrable)
			}
			else if (ini.is_value("mc_costume"))
			{
				pub::GetCostumeID(props.mc_costume, ini.get_value_string(0));
			}
			else if (ini.is_value("space_costume"))
			{
				Costume costume;
				ReadSpaceCostume(costume, ini);
				props.costumes.push_back(costume);
			}
			else if (ini.is_value("voice"))
			{
				unsigned int voice;
				pub::GetVoiceID(voice, ini.get_value_string());
				props.voices.push_back(voice);
			}
			else if (names.read(ini))
			{
				// the name ranges and designations
			}
			else if (ini.is_value("jump_preference"))
			{
				const TString<32> preference = ini.get_value_string(0);
				if (preference == "jumpgate")
				{
					props.jump_preference = 1;
				}
				else
				{
					props.jump_preference = preference == "jumphole" ? 2 : 0;
				}
			}
			else if (ini.is_value("assassinate_target"))
			{
				props.assassinate_targets.push_back(CreateID(ini.get_value_string(0)));
			}
			else if (ini.is_value("Legality"))
			{
				if (_stricmp(ini.get_value_string(0), "lawful") == 0)
				{
					props.legality = 1;
				}
				else if (_stricmp(ini.get_value_string(0), "unlawful") == 0)
				{
					props.legality = 2;
				}
			}
			else if (ini.is_value("nickname_plurality"))
			{
				if (_stricmp(ini.get_value_string(0), "singular") == 0)
				{
					props.singular = true;
				}
				else if (_stricmp(ini.get_value_string(0), "plural") == 0)
				{
					props.singular = false;
				}
			}
		}

		if (props.legality == 1 || props.legality == 2)
		{
			const unsigned int text = props.legality == 1 ? TEXT_LAWFUL : TEXT_UNLAWFUL;
			names.texts[7] = text;
			names.texts[3] = text;
			names.texts[2] = TEXT_LEGALITY;
			names.texts[4] = text;
		}

		// The first section of a group counts; one without "affiliation" none.
		if (group != static_cast<unsigned int>(-1))
		{
			s_faction_names.insert(std::make_pair(group, names));
			s_faction_props.insert(std::make_pair(group, props));
		}
	}

	GroupCollector collector;
	pub::Reputation::EnumerateGroups(collector);
}

void LoadFactionGoods(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("FactionGood"))
		{
			continue;
		}

		FactionProps* props = nullptr;
		unsigned int group = static_cast<unsigned int>(-1);
		while (ini.read_value())
		{
			if (ini.is_value("faction"))
			{
				pub::Reputation::GetReputationGroup(group, ini.get_value_string(0));
				props = FindFactionProps(group);
			}
			else if (ini.is_value("MarketGood") && props != nullptr)
			{
				unsigned int good;
				pub::GetGoodID(good, ini.get_value_string(0));
				props->goods.push_back(good);
			}
		}
	}
}

FactionProps* FindFactionProps(const unsigned int& group)
{
	std::map<unsigned int, FactionProps>::iterator it = s_faction_props.find(group);
	return it != s_faction_props.end() ? &it->second : nullptr;
}

FactionNames* FindFactionNames(const unsigned int& group)
{
	std::map<unsigned int, FactionNames>::iterator it = s_faction_names.find(group);
	return it != s_faction_names.end() ? &it->second : nullptr;
}

// As shipped, only the [FactionProps] records go: the names and the groups
// stay (a second LoadFactionProps keeps the first names of a group).
void ClearFactionProps()
{
	s_faction_props.clear();
}

const VectorSet<unsigned int>& GetFactionGroups()
{
	return s_faction_groups;
}

// ---- IdPair -------------------------------------------------------------

bool IdPair::operator==(const IdPair& other) const
{
	return first == other.first && second == other.second;
}
