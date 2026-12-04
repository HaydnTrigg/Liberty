#include <map>

#include "Common.h"
#include "CommonInternal.h"
#include "ID_String.h"
#include "INI_Reader.h"
#include "WeaponModDB.h"

/*
 * WeaponModDB.cpp
 *
 * The [WeaponType] blocks of weaponmoddb.ini: per weapon type (nickname) the
 * damage modifiers against shield types ("shield_mod = shield type,
 * modifier"). shield_mod lines before the first nickname are ignored; a type
 * or shield type listed again keeps its first entry.
 */

namespace
{
	using ShieldModMap = std::map<unsigned int, float>;		// shield type -> modifier

	std::map<unsigned int, ShieldModMap> weapon_mods;			// weapon type -> its modifiers
}

int WeaponModDB_load(const char* file_name)
{
	INI_Reader ini;
	if (!ini.open(file_name, false))
	{
		COMMON_ERROR("Failed to open WeaponMod file %s.", file_name);
		return 0;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("WeaponType"))
		{
			continue;
		}
		ShieldModMap* mods = nullptr;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				mods = &weapon_mods[CreateID(ini.get_value_string())];
			}
			else if (ini.is_value("shield_mod") && mods != nullptr)
			{
				const unsigned int shield = CreateID(ini.get_value_string(0));
				mods->try_emplace(shield, ini.get_value_float(1));
			}
		}
	}
	return 0;
}

void WeaponModDB_destroy()
{
	weapon_mods.clear();
}

float WeaponModDB_get_modifier(const ID_String& weapon_type, const ID_String& shield_type)
{
	const auto weapon = weapon_mods.find(weapon_type.id);
	if (weapon != weapon_mods.end())
	{
		const auto shield = weapon->second.find(shield_type.id);
		if (shield != weapon->second.end())
		{
			return shield->second;
		}
	}
	return 1.0f;
}
