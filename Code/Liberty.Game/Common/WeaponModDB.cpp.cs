
namespace Liberty.Game.Common;
using static Liberty.Game.Common.WeaponModDB_cpp;

public static partial class Globals
{
    public static int WeaponModDB_load(string? file_name)
    {
        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file_name, false))
        {
            COMMON_ERROR("Common/WeaponModDB.cpp", 31, "Failed to open WeaponMod file %s.", file_name);
            return 0;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("WeaponType"))
            {
                continue;
            }
            StdMap<uint, float>? mods = null;
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    mods = weapon_mods[CreateID(ini.get_value_string())];
                }
                else if (ini.is_value("shield_mod") && mods != null)
                {
                    uint shield = CreateID(ini.get_value_string(0));
                    mods.try_emplace(shield, ini.get_value_float(1));
                }
            }
        }
        return 0;
    }

    public static void WeaponModDB_destroy()
    {
        weapon_mods.clear();
    }

    public static float WeaponModDB_get_modifier(in ID_String weapon_type, in ID_String shield_type)
    {
        StdMap<uint, StdMap<uint, float>>.Iterator weapon = weapon_mods.find(weapon_type.id);
        if (weapon != weapon_mods.end())
        {
            StdMap<uint, float>.Iterator shield = weapon.Value.second.find(shield_type.id);
            if (shield != weapon.Value.second.end())
            {
                return shield.Value.second;
            }
        }
        return 1.0f;
    }

    public static StdMap<uint, StdMap<uint, float>> CensusWeaponMods()
    {
        return weapon_mods;
    }
}

internal static partial class WeaponModDB_cpp
{
    internal static StdMap<uint, StdMap<uint, float>> weapon_mods = new(() => new StdMap<uint, float>());
}
