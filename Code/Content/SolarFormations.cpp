#include <Common/INI_Reader.h>
#include <x86math/Quaternion.h>

#include "EncounterClasses.h"

/*
 * SolarFormations.cpp
 *
 * The solar formations of the random missions (the [SolarFormation] blocks of
 * RandomMissions\SolarFormations.ini): where the solars of a vignette stand
 * relative to each other and of which kind each is. The vignette tree's
 * loader reads them; a vignette picks a formation by the kinds of its solars.
 */

// The kinds of solar ("pos" lines; KillableSolar's "solar_type" too).
NamedValue g_solar_kinds[4] =
{
	{ "big_solar", 0 },
	{ "defensive_solar", 1 },
	{ "killable_neutral", 2 },
	{ "background_solar", 3 },
};

namespace
{
	// The [SolarFormation] "type" names.
	const NamedValue FORMATION_TYPES[4] =
	{
		{ "big_solar_formation", 0 },
		{ "battle_background_formation", 1 },
		{ "defensive_outpost_formation", 2 },
		{ "loot_group_formation", 3 },
	};

	SolarFormationMap solar_formations;
}

SolarFormationMap& GetSolarFormations()
{
	return solar_formations;
}

void ReadSolarFormations(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("SolarFormation"))
		{
			continue;
		}

		SolarFormation formation;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				formation.nickname = ini.get_value_string();
			}
			else if (ini.is_value("type"))
			{
				FindNamedValue(FORMATION_TYPES, 4, ini.get_value_string(), formation.type);
			}
			else if (ini.is_value("pos"))
			{
				// "pos = mandatory | optional, kind, x, y, z [, w, x, y, z]". (The
				// shipped code left 'required' and 'kind' uninitialised for an
				// unknown name; they start as optional and 0 here.)
				bool required = false;
				if (_stricmp(ini.get_value_string(0), "mandatory") == 0)
				{
					required = true;
				}

				unsigned int kind = 0;
				FindNamedValue(g_solar_kinds, 4, ini.get_value_string(1), kind);

				Transform xform;
				xform.translation = Vector(ini.get_value_float(2), ini.get_value_float(3), ini.get_value_float(4));
				if (!ini.is_value_empty(5))
				{
					Quaternion rotation(ini.get_value_float(5), ini.get_value_float(6), ini.get_value_float(7),
						ini.get_value_float(8));
					rotation.normalize();
					xform.set_orientation(rotation);
				}

				formation.entries.push_back(SolarFormationEntry(required, xform, kind));
			}
		}

		solar_formations.insert(SolarFormationMap::value_type(formation.nickname.get_id(), formation));
	}
}

void SolarFormation::get_optional_kinds(VectorSet<unsigned int>& kinds) const
{
	for (const SolarFormationEntry& entry : entries)
	{
		if (!entry.required)
		{
			kinds.insert(entry.kind);
		}
	}
}

void SolarFormation::get_required_kinds(VectorSet<unsigned int>& kinds) const
{
	for (const SolarFormationEntry& entry : entries)
	{
		if (entry.required)
		{
			kinds.insert(entry.kind);
		}
	}
}

int SolarFormation::get_count() const
{
	return static_cast<int>(entries.size());
}

const SolarFormationEntry* SolarFormation::get_entry(unsigned int index) const
{
	return index < entries.size() ? &entries[index] : nullptr;
}
