
namespace Liberty.Game.Content;
using static Liberty.Game.Content.KillableSolar_cpp;

public static partial class Globals
{
    public static void ReadKillableSolars(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("KillableSolar"))
            {
                continue;
            }

            KillableSolar solar = new();
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    solar.nickname = ini.get_value_string();
                }
                else if (ini.is_value("solar_type"))
                {
                    FindNamedValue(g_solar_kinds, 4, ini.get_value_string(), ref solar.kind);
                }
                else if (ini.is_value("string_id"))
                {
                    solar.string_id = ini.get_value_int(0);
                }
                else if (ini.is_value("faction"))
                {
                    ReadFactions(ini, ref solar.all_factions, solar.factions);
                }
                else if (ini.is_value("archetype"))
                {
                    solar.archetype = Pub.GetNicknameId(ini.get_value_string());
                }
                else if (ini.is_value("loadout"))
                {
                    Pub.GetLoadoutID(ref solar.loadout, ini.get_value_string());
                }
                else if (ini.is_value("hitpoints"))
                {
                    solar.min_hit_points = (float)ini.get_value_int(0);
                    if (ini.is_value_empty(1))
                    {
                        solar.max_hit_points = solar.min_hit_points;
                    }
                    else
                    {
                        solar.max_hit_points = (float)ini.get_value_int(1);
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
                    for (uint i = 0; !ini.is_value_empty(i); i++)
                    {
                        uint bit = 0;
                        FindNamedValue(ZONE_TYPE_NAMES, (uint)ZONE_TYPE_NAMES.Length, ini.get_value_string(i), ref bit);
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
                int hit_points = 0;
                Pub.GetMaxHitPoints(solar.archetype, ref hit_points);
                if (solar.max_hit_points > (float)hit_points)
                {
                    solar.min_hit_points = (float)hit_points;
                    solar.max_hit_points = solar.min_hit_points;
                }

                killable_solars.insert(new StdPair<uint, KillableSolar>(solar.nickname.get_id(), solar));
            }
        }
    }

    public static KillableSolar? PickKillableSolar(uint faction, int kind, uint properties, float difficulty)
    {
        StdVector<KillableSolar?> solars = new();
        foreach (ref StdPair<uint, KillableSolar> entry in killable_solars)
        {
            KillableSolar solar = entry.second;
            if ((solar.all_factions || solar.factions.contains(faction)) && solar.kind == kind &&
                solar.min_difficulty <= difficulty && difficulty <= solar.max_difficulty &&
                (properties | solar.zone_types) == properties)
            {
                solars.push_back(solar);
            }
        }

        return !solars.empty() ? RandomElement(ref solars).Value : null;
    }

    public static void ReadVignetteCriticalLoot(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("critical_loot"))
            {
                continue;
            }

            critical_loots.push_back(new VignetteCriticalLoot());
            VignetteCriticalLoot loot = critical_loots.back();

            while (ini.read_value())
            {
                if (ini.is_value("faction"))
                {
                    ReadFactions(ini, ref loot.all_factions, loot.factions);
                }
                else if (ini.is_value("archetype"))
                {
                    Pub.GetEquipmentID(ref loot.archetype, ini.get_value_string(0));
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
                    for (uint i = 0; !ini.is_value_empty(i); i++)
                    {
                        string? type = ini.get_value_string(i);
                        if (CRuntime.StrICmp(type, "destroy") == 0)
                        {
                            loot.types.insert(1);
                        }
                        else if (CRuntime.StrICmp(type, "tractor") == 0)
                        {
                            loot.types.insert(2);
                        }
                        else if (CRuntime.StrICmp(type, "return") == 0)
                        {
                            loot.types.insert(3);
                        }
                    }
                }
            }
        }
    }

    public static VignetteCriticalLoot? FindCriticalLoot(uint faction, uint type)
    {
        StdVector<VignetteCriticalLoot?> found = new();
        foreach (VignetteCriticalLoot loot in critical_loots)
        {
            if ((loot.all_factions || loot.factions.contains(faction)) && loot.types.contains(type))
            {
                found.push_back(loot);
            }
        }

        return !found.empty() ? RandomElement(ref found).Value : null;
    }

    public static StdMap<uint, KillableSolar> CensusKillableSolars()
    {
        return killable_solars;
    }

    public static StdVector<VignetteCriticalLoot> CensusCriticalLoot()
    {
        return critical_loots;
    }
}

internal static partial class KillableSolar_cpp
{
    internal static StdMap<uint, KillableSolar> killable_solars = new(() => new KillableSolar());
    internal static StdVector<VignetteCriticalLoot> critical_loots = new(() => new VignetteCriticalLoot());
    internal static readonly NamedValue[] ZONE_TYPE_NAMES =
    [
        new NamedValue { name = "rock", value = 0x40 },
        new NamedValue { name = "debris", value = 0x80 },
        new NamedValue { name = "ice", value = 0x100 },
        new NamedValue { name = "lava", value = 0x200 },
        new NamedValue { name = "crystal", value = 0x800 },
    ];

    internal static void ReadFactions(INI_Reader ini, ref bool all_factions, VectorSet<uint> factions)
    {
        if (CRuntime.StrICmp(ini.get_value_string(), "all") == 0)
        {
            all_factions = true;
            return;
        }

        all_factions = false;
        for (uint i = 0; !ini.is_value_empty(i); i++)
        {
            uint group = 0;
            Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(i));
            factions.insert(group);
        }
    }
}
