#include <stdlib.h>

#include <map>

#include "Archetype.h"
#include "Common.h"
#include "CommonInternal.h"
#include "EquipDesc.h"
#include "INI_Reader.h"
#include "Loadout.h"

/*
 * Loadout.cpp
 *
 * The [Loadout] blocks of the loadout files:
 *
 *	nickname = name			the loadout's id is CreateID(name)
 *	equip = archetype, hardpoint, status
 *	cargo = archetype, count, hardpoint, status, temporary
 *
 * An archetype given as a number is its id.
 */

namespace
{
	// The loadouts by id.
	std::map<unsigned int, Loadout::Map> Loadouts;

	// The archetype of an equip / cargo line: its id, or the id of its
	// nickname.
	unsigned int ReadArchetype(INI_Reader& ini)
	{
		const unsigned int archID = LegacyAtoi(ini.get_value_string(0));
		if (archID != 0)
		{
			return archID;
		}
		return Archetype::GetEquipmentID(ID_String(ini.get_value_string(0)));
	}
}

// Null for an id without a loadout.
const Loadout::Map* Loadout::Get(unsigned int id)
{
	const auto it = Loadouts.find(id);
	if (it != Loadouts.end())
	{
		return &it->second;
	}
	return nullptr;
}

unsigned int Loadout::GetID(const char* nickname)
{
	return CreateID(nickname);
}

// Reads the [Loadout] blocks of a file; returns how many loadouts are new. A
// loadout that is there already (another file defines it again) is emptied
// and read again. A second nickname in a block is ignored, and so is the
// archetype line.
int Loadout::Load(const char* file, bool)
{
	const size_t count = Loadouts.size();

	INI_Reader ini;
	if (ini.open(file, false))
	{
		while (ini.read_header())
		{
			if (!ini.is_header("Loadout"))
			{
				continue;
			}

			// An equip or cargo line before the nickname has no loadout to go
			// to and is skipped.
			Map* loadout = nullptr;
			while (ini.read_value())
			{
				if (loadout == nullptr && (ini.is_value("equip") || ini.is_value("cargo")))
				{
					COMMON_WARNING("%s: [Loadout] %s line before the nickname ignored", file, ini.get_name_ptr());
				}
				else if (ini.is_value("nickname"))
				{
					if (loadout == nullptr)
					{
						const unsigned int id = ID_String(ini.get_value_string()).id;
						const auto result = Loadouts.try_emplace(id);
						loadout = &result.first->second;
						loadout->nickname.id = id;
						if (!result.second)
						{
							loadout->equipment.equip.clear();
							loadout->maker.Reset();
						}
					}
				}
				else if (ini.is_value("equip"))
				{
					loadout->equipment.equip.push_back(EquipDesc());
					ReadEquipLine(ini, loadout->equipment.equip.back());
					loadout->equipment.equip.back().set_id(loadout->maker.CreateEquipID());
				}
				else if (ini.is_value("cargo"))
				{
					EquipDesc cargo;
					ReadCargoLine(ini, cargo);

					// Cargo in the bay of a combinable archetype goes onto the
					// loadout's cargo of the same kind; a new item gets an id.
					const bool combine = arch_is_combinable(cargo.archID) && cargo.is_internal();
					if (loadout->equipment.add_equipment_item(cargo, combine) == 0)
					{
						loadout->equipment.equip.back().set_id(loadout->maker.CreateEquipID());
					}
				}
			}
		}
	}
	else
	{
		COMMON_ERROR("unable to open Loadout file %s", file);
	}

	return static_cast<int>(Loadouts.size() - count);
}

void Loadout::Free()
{
	Loadouts.clear();
}

// equip = archetype, hardpoint (none: internal equipment), status. Mounted,
// one unit.
bool Loadout::ReadEquipLine(INI_Reader& ini, EquipDesc& item)
{
	item.set_equipped(true);
	item.set_count(1);
	item.set_arch_id(ReadArchetype(ini));

	if (!ini.is_value_empty(1))
	{
		item.set_hardpoint(CacheString(ini.get_value_string(1)));
	}
	else
	{
		item.make_internal();
	}

	if (!ini.is_value_empty(2))
	{
		item.set_status(ini.get_value_float(2));
	}
	return true;
}

// cargo = archetype, count, hardpoint (none: in the cargo bay), status,
// temporary. Not mounted. A number in the hardpoint's place ends the line
// there: the hardpoint, status and temporary flag keep their defaults.
bool Loadout::ReadCargoLine(INI_Reader& ini, EquipDesc& item)
{
	item.set_equipped(false);
	item.set_arch_id(ReadArchetype(ini));

	if (!ini.is_value_empty(1))
	{
		item.set_count(ini.get_value_int(1));
	}

	if (!ini.is_value_empty(2))
	{
		if (atof(ini.get_value_string(2)) != 0.0)
		{
			return true;
		}
		item.set_hardpoint(CacheString(ini.get_value_string(2)));
	}
	else
	{
		item.make_internal();
	}

	if (!ini.is_value_empty(3))
	{
		item.set_status(ini.get_value_float(3));
	}
	if (!ini.is_value_empty(4))
	{
		item.set_temporary(ini.get_value_bool(4));
	}
	return true;
}
