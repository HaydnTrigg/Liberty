#include <stdio.h>
#include <string.h>

#include <algorithm>

#include <Common/INI_Reader.h>
#include <Common/TString.h>

#include "ContentInternal.h"
#include "Vignette/Vignette.h"

/*
 * VignetteNodes.cpp
 *
 * Reading the vignette tree's nodes: the node's own keys, its data (weight,
 * texts, difficulty, groups, comm sequences, zone types) and their records;
 * the path through the tree a random mission saves.
 */

namespace
{
	// Every reputation group of the game, enumerated the first time it is
	// asked for.
	class RepGroups : public pub::Reputation::Enumerator
	{
	public:
		bool process(unsigned int group) override
		{
			groups.insert(group);
			return true;
		}

		VectorSet<unsigned int> groups;
	};

	const VectorSet<unsigned int>& GetAllRepGroups()
	{
		static RepGroups all;
		static bool enumerated = false;
		if (!enumerated)
		{
			pub::Reputation::EnumerateGroups(all);
			enumerated = true;
		}
		return all.groups;
	}

	// "offer_group" / "hostile_group": "all" or the groups' nicknames.
	void ReadVignetteGroups(INI_Reader& ini, VectorSet<unsigned int>& groups)
	{
		if (_stricmp(ini.get_value_string(0), "all") == 0)
		{
			groups = GetAllRepGroups();
			return;
		}

		for (unsigned int i = 0; !ini.is_value_empty(i); i++)
		{
			unsigned int group;
			pub::Reputation::GetReputationGroup(group, ini.get_value_string(i));
			groups.insert(group);
		}
	}

	// The names of the objective texts.
	const NamedValue OBJECTIVE_NAMES[] =
	{
		{ "guide_to_main_battle", OBJECTIVE_GUIDE_TO_MAIN_BATTLE },
		{ "guide_to_pre_battle", OBJECTIVE_GUIDE_TO_PRE_BATTLE },
		{ "guide_to_main_from_pre", OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE },
		{ "kill_big_solar", OBJECTIVE_KILL_BIG_SOLAR },
		{ "kill_other_solars", OBJECTIVE_KILL_OTHER_SOLARS },
		{ "pb_kill_ships", OBJECTIVE_PB_KILL_SHIPS },
		{ "pb_kill_big_ships", OBJECTIVE_PB_KILL_BIG_SHIPS },
		{ "pb_dont_kill_ships", OBJECTIVE_PB_DONT_KILL_SHIPS },
		{ "mb_kill_ships", OBJECTIVE_MB_KILL_SHIPS },
		{ "mb_kill_big_ships", OBJECTIVE_MB_KILL_BIG_SHIPS },
		{ "mb_dont_kill_ships", OBJECTIVE_MB_DONT_KILL_SHIPS },
		{ "return_to_battle", OBJECTIVE_RETURN_TO_BATTLE },
		{ "destroy_loot", OBJECTIVE_DESTROY_LOOT },
		{ "tractor_loot", OBJECTIVE_TRACTOR_LOOT },
		{ "return_loot", OBJECTIVE_RETURN_LOOT },
		{ "jettison_loot", OBJECTIVE_JETTISON_LOOT },
	};
}

// ---- Ranges -----------------------------------------------------------------

bool VignetteRange::overlaps(const VignetteRange& other) const
{
	return contains(other.low) || contains(other.high) || other.contains(low);
}

void VignetteRange::read(INI_Reader& ini)
{
	low = ini.get_value_float(0);
	high = ini.get_value_float(1);
}

void VignetteRangeList::add(const VignetteRange& range)
{
	if (std::find(ranges.begin(), ranges.end(), range) == ranges.end())
	{
		ranges.push_back(range);
	}
}

void VignetteRangeList::shift(const VignetteRange& range)
{
	if (ranges.empty())
	{
		add(range);
		return;
	}

	for (VignetteRange& it : ranges)
	{
		it += range;
	}
}

// ---- Texts ------------------------------------------------------------------

void VignetteCommLine::read(INI_Reader& ini)
{
	FindNamedValue(g_comm_events, 17, ini.get_value_string(0), event);
	FindNamedValue(g_comm_receivers, 12, ini.get_value_string(1), receiver);
	unknown08 = ini.get_value_float(2);
	min_delay = ini.get_value_float(3);
	max_delay = ini.get_value_float(4);

	// The global success and failure lines come within 5 s.
	if ((event == COMM_GLOBAL_SUCCESS || event == COMM_GLOBAL_FAIL_COMBAT_RANGE ||
		event == COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT || event == COMM_GLOBAL_FAIL_OTHER) && max_delay > 5.0f)
	{
		max_delay = 5.0f;
		min_delay = (std::min)(min_delay, 5.0f);
	}

	// Then pairs of a speaker (the base if its name is not known) and a voice
	// line.
	unsigned int i = 5;
	while (!ini.is_value_empty(i))
	{
		lines.push_back(SceneString(COMM_BASE));
		SceneString& line = lines.back();
		FindNamedValue(g_comm_receivers, 12, ini.get_value_string(i++), line.id);
		line.text = ini.get_value_string(i++);
	}
}

void VignetteOfferText::read(INI_Reader& ini)
{
	const char* mode = ini.get_value_string(0);
	if (_stricmp(mode, "append") == 0)
	{
		append_mode = true;
	}
	else if (_stricmp(mode, "replace") == 0)
	{
		append_mode = false;
	}

	// A number starts a text (its string id, then its parameters); a word
	// sets the number of the text before it.
	bool new_line = true;
	VignetteOfferLine* line = nullptr;
	unsigned int i = 1;
	while (!ini.is_value_empty(i))
	{
		if (new_line)
		{
			new_line = false;
			lines.push_back(VignetteOfferLine());
			line = &lines.back();
		}

		const char* value = ini.get_value_string(i);
		if (LegacyAtoi(value) != 0)
		{
			line->strid = ini.get_value_int(i++);

			int param = 0;
			while (!ini.is_value_empty(i) && FindNamedValue(g_text_params, 15, ini.get_value_string(i), param))
			{
				line->params.push_back(param);
				i++;
			}
			new_line = true;
		}
		else
		{
			if (_stricmp(value, "singular") == 0)
			{
				line->number = 1;
			}
			else if (_stricmp(value, "plural") == 0)
			{
				line->number = 2;
			}
			i++;
		}
	}
}

bool VignetteOfferText::is_empty() const
{
	return lines.empty();
}

void VignetteOfferText::append(bool offer_singular, bool hostile_singular, FmtStr& text,
	IEncounterTextParams& params) const
{
	for (const VignetteOfferLine& line : lines)
	{
		// A singular / plural text fits when it names a group of that number.
		bool fits = false;
		switch (line.number)
		{
		case 1:
			fits = (line.has_param(1) && offer_singular) || (line.has_param(2) && hostile_singular);
			break;
		case 2:
			fits = (line.has_param(1) && !offer_singular) || (line.has_param(2) && !hostile_singular);
			break;
		case 3:
			fits = true;
			break;
		}
		if (!fits)
		{
			continue;
		}

		FmtStr part;
		part.begin_mad_lib(line.strid);
		for (int param : line.params)
		{
			params.append_param(param, &part);
		}
		part.end_mad_lib();
		text.append_fmt_str(part);
	}
}

void VignetteObjectiveTexts::read(INI_Reader& ini, unsigned int first)
{
	// An unknown name gives type 0 (the shipped code leaves it unset).
	int type = 0;
	FindNamedValue(OBJECTIVE_NAMES, sizeof(OBJECTIVE_NAMES) / sizeof(OBJECTIVE_NAMES[0]),
		ini.get_value_string(first++), type);

	// A second text of a type replaces the first.
	EncounterText& text = (*this)[type];
	text.params.clear();
	text.read(ini, first);
}

// ---- Nodes ------------------------------------------------------------------

bool VignetteNodeData::read_value(INI_Reader& ini)
{
	if (ini.is_value("weight"))
	{
		weight = ini.get_value_float(0);
	}
	else if (ini.is_value("offer_text"))
	{
		offer_texts.push_back(VignetteOfferText());
		offer_texts.back().read(ini);
	}
	else if (ini.is_value("objective_text"))
	{
		objective_texts.read(ini, 0);
	}
	else if (ini.is_value("failure_text"))
	{
		failure_text.read(ini, 0);
	}
	else if (ini.is_value("reward_text"))
	{
		reward_text.read(ini, 0);
	}
	else if (ini.is_value("difficulty"))
	{
		difficulty.read(ini);
	}
	else if (ini.is_value("offer_group"))
	{
		ReadVignetteGroups(ini, offer_groups);
	}
	else if (ini.is_value("hostile_group"))
	{
		ReadVignetteGroups(ini, hostile_groups);
	}
	else if (ini.is_value("comm_sequence"))
	{
		comm_sequence.push_back(VignetteCommLine());
		comm_sequence.back().read(ini);
	}
	else if (ini.is_value("allowable_zone_types"))
	{
		zone_types = 0;
		for (unsigned int i = 0; !ini.is_value_empty(i); i++)
		{
			const char* type = ini.get_value_string(i);
			if (_stricmp(type, "open") == 0)
			{
				zone_types |= 1;
			}
			else if (_stricmp(type, "field") == 0)
			{
				zone_types |= 2;
			}
			else if (_stricmp(type, "exclusion") == 0)
			{
				zone_types |= 4;
			}
		}
	}
	else
	{
		return false;
	}
	return true;
}

bool VignetteNode::read_value(INI_Reader& ini)
{
	if (ini.is_value("node_id"))
	{
		id = ini.get_value_int(0);
	}
	else if (ini.is_value("child_node"))
	{
		children.push_back(ini.get_value_int(0));
	}
	else if (ini.is_value("implemented"))
	{
		implemented = ini.get_value_bool(0);
	}
	else if (ini.is_value("nickname") || ini.is_value("documentation"))
	{
		// As shipped: a "documentation" line replaces the nickname.
		nickname = ini.get_value_string();
	}
	else
	{
		return false;
	}
	return true;
}

void VignetteNode::read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (!read_value(ini))
		{
			data.read_value(ini);
		}
	}

	if (data.weight == 0.0f)
	{
		data.weight = 1.0f;
	}
}

// ---- Paths ------------------------------------------------------------------

// "tree_path = TFTF": a T for each step to a first child.
void VignetteTreePath::save(FILE* file)
{
	fputs("tree_path = ", file);
	for (const_iterator it = begin(); it != end(); ++it)
	{
		fputc(*it ? 'T' : 'F', file);
	}
	fputc('\n', file);
}

void VignetteTreePath::read_value(INI_Reader& ini)
{
	if (!ini.is_value("tree_path"))
	{
		return;
	}

	clear();

	const TString<1024> path(ini.get_value_string(0));
	for (unsigned int i = 0; i < path.len; i++)
	{
		push_back(path.get_char(i) == 'T');
	}
}
