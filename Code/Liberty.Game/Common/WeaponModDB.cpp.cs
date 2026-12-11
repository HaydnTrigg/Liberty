using System.Collections.Generic;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.WeaponModDB_cpp;

public static partial class Globals
{
    public static void WeaponModDB_load(string? file_name)
    {
        INI_Reader ini = new INI_Reader();
        if (!ini.open(file_name))
        {
            COMMON_ERROR("Common/WeaponModDB.cpp", 31, $"Failed to open WeaponMod file {file_name}.");
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("WeaponType"))
            {
                continue;
            }
            SortedDictionary<uint, float>? mods = null;
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    uint weapon = CreateID(ini.get_value_string());
                    if (!weapon_mods.TryGetValue(weapon, out mods))
                    {
                        mods = [];
                        weapon_mods.Add(weapon, mods);
                    }
                }
                else if (ini.is_value("shield_mod") && mods != null)
                {
                    uint shield = CreateID(ini.get_value_string(0));
                    mods.TryAdd(shield, ini.get_value_float(1));
                }
            }
        }
    }

    public static void WeaponModDB_destroy()
    {
        weapon_mods.Clear();
    }

    public static float WeaponModDB_get_modifier(in ID_String weapon_type, in ID_String shield_type)
    {
        if (weapon_mods.TryGetValue(weapon_type.id, out SortedDictionary<uint, float>? mods) && mods.TryGetValue(shield_type.id, out float modifier))
        {
            return modifier;
        }
        return 1.0f;
    }

    public static SortedDictionary<uint, SortedDictionary<uint, float>> CensusWeaponMods()
    {
        return weapon_mods;
    }
}

internal static partial class WeaponModDB_cpp
{
    internal static SortedDictionary<uint, SortedDictionary<uint, float>> weapon_mods = [];
}
