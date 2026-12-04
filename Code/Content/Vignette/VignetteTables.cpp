#include <math.h>
#include <string.h>

#include <Common/INI_Reader.h>
#include <Common/weighted_vector.h>

#include "ContentInternal.h"
#include "Vignette/Vignette.h"

/*
 * VignetteTables.cpp
 *
 * The generator's tables and what is looked up in them: the reward of a
 * difficulty, the fighters of a faction for a difficulty (rank and number),
 * the solar formation of a battle, the zone of a place for the texts.
 */

namespace
{
	// The weights of the formation sizes 0 - 8 in single player and in
	// multiplayer.
	const float SP_SIZE_WEIGHTS[9] = { 0.0f, 0.0f, 3.0f, 9.0f, 6.0f, 2.0f, 1.0f, 1.0f, 1.0f };
	const float MP_SIZE_WEIGHTS[9] = { 0.0f, 0.0f, 2.0f, 3.0f, 9.0f, 6.0f, 4.0f, 2.0f, 1.0f };

	// The highest NPC rank.
	const int MAX_RANK = 25;
}

// The reward of a difficulty: interpolated between the two entries around
// it, rounded.
int GetMissionReward(float difficulty)
{
	const std::map<float, int>& money = VignetteGenerator::money;

	std::map<float, int>::const_iterator it = money.begin();
	while (it != money.end() && !(it->first > difficulty))
	{
		++it;
	}

	// A difficulty past the last entry (or below the first) has no entries
	// around it: 0. (The shipped code reads the value of the map's head node
	// there; handled in port.)
	if (it == money.end() || it == money.begin())
	{
		return 0;
	}

	const float high = it->first;
	const int high_money = it->second;
	--it;
	const float low = it->first;
	return RoundPrice(static_cast<int>((difficulty - low) / (high - low) * (high_money - it->second) + it->second));
}

// [RankAndFormationSizeToDifficulty] "NPCRank = rank, the difficulty of 1
// ship, of 2 ships ..."
void LoadRankDifficulties(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("RankAndFormationSizeToDifficulty"))
		{
			continue;
		}

		while (ini.read_value())
		{
			if (ini.is_value("NPCRank"))
			{
				std::vector<float>& difficulties = VignetteGenerator::rank_difficulty[ini.get_value_int(0)];
				for (unsigned int i = 1; !ini.is_value_empty(i); i++)
				{
					difficulties.push_back(ini.get_value_float(i));
				}
			}
		}
	}
}

// For every rank the faction has fighters of, the formation size whose
// difficulty is nearest; one of them is picked by the weights of the sizes.
void PickShipChoice(VignetteShipChoice& choice, float difficulty, unsigned int faction)
{
	VectorSet<unsigned int> classes;
	classes.insert(SHIPCLASS_CLASS_FIGHTER);

	std::list<const NpcShipArch*> archs;
	GetNpcShipArchs(faction, classes, archs);

	// (Ranks above MAX_RANK are skipped; the shipped code writes them past
	// the end of its array. Handled in port.)
	bool ranks[MAX_RANK + 1] = {};
	for (const NpcShipArch* arch : archs)
	{
		if (arch->level > 0 && arch->level <= MAX_RANK)
		{
			ranks[arch->level] = true;
		}
	}

	// The size of each rank: the one below the first size harder than the
	// difficulty, or that one if it is nearer (none if the smallest is
	// harder already or no size is).
	int sizes[MAX_RANK + 1];
	for (int rank = 1; rank <= MAX_RANK; rank++)
	{
		sizes[rank] = -1;
		if (!ranks[rank])
		{
			continue;
		}

		const std::vector<float>& difficulties = VignetteGenerator::rank_difficulty[rank];
		for (unsigned int i = 0; i < difficulties.size(); i++)
		{
			if (difficulties[i] > difficulty)
			{
				if (i != 0)
				{
					const float below = difficulty - difficulties[i - 1];
					const float above = difficulties[i] - difficulty;
					sizes[rank] = above < below ? i + 1 : i;
				}
				break;
			}
		}
	}

	weighted_vector<VignetteShipChoice> choices;
	for (int rank = 1; rank <= MAX_RANK; rank++)
	{
		const int size = sizes[rank];
		if (size >= 1)
		{
			const VignetteShipChoice ships(VignetteGenerator::rank_difficulty[rank][size - 1], rank, size);
			const float weight = pub::SinglePlayer() ? SP_SIZE_WEIGHTS[size] : MP_SIZE_WEIGHTS[size];
			choices.push_back(std::pair<VignetteShipChoice, float>(ships, weight));
		}
	}

	const weighted_vector<VignetteShipChoice>::iterator picked = choices.Pick();
	if (picked != choices.end())
	{
		choice = picked->first;
	}
	else
	{
		choice.count = 0;
	}
}

// One of the first 64 formations that fit, at random.
const SolarFormation* PickSolarFormation(const VectorSet<unsigned int>& kinds)
{
	const SolarFormation* formations[64];
	int count = 0;

	for (const std::pair<const unsigned int, SolarFormation>& entry : GetSolarFormations())
	{
		const SolarFormation& formation = entry.second;
		VectorSet<unsigned int> required;
		VectorSet<unsigned int> optional;
		formation.get_required_kinds(required);
		formation.get_optional_kinds(optional);

		bool fits = true;
		for (unsigned int kind : required)
		{
			if (!kinds.contains(kind))
			{
				fits = false;
				break;
			}
		}
		for (unsigned int kind : kinds)
		{
			if (!fits)
			{
				break;
			}
			if (!required.contains(kind) && !optional.contains(kind))
			{
				fits = false;
			}
		}

		if (fits)
		{
			formations[count++] = &formation;
			if (count == 64)
			{
				break;
			}
		}
	}

	if (count > 0)
	{
		return formations[RandomIndex(count)];
	}
	return nullptr;
}

unsigned int GetVignetteZone(SystemInfo* system, const Vector& position)
{
	unsigned int zones[20];
	unsigned int count = 0;
	pub::System::InZones(system->get_id(), position, 1.0f, zones, 20, count);

	// The smallest of the zones with a name.
	unsigned int zone = 0;
	float radius = -1.0f;
	for (unsigned int i = 0; i < count; i++)
	{
		unsigned int name = 0;
		if (pub::Zone::GetName(zones[i], name) == 0 && name != 0)
		{
			const float zone_radius = pub::Zone::GetRadius(zones[i]);
			if (zone_radius < radius || radius == -1.0f)
			{
				zone = zones[i];
				radius = zone_radius;
			}
		}
	}

	if (zone == 0)
	{
		// The sector of the nav map: 8 x 8, numbered from 1 by x, then z.
		float scale;
		pub::GetNavMapScale(system->get_id(), scale);

		const float size = 133333.0f / scale;
		zone = static_cast<int>(floor((position.x + size) / (size * 0.25f))) * 8 +
			static_cast<int>(floor((position.z + size) / (size * 0.25f))) + 1;
	}

	return zone;
}
