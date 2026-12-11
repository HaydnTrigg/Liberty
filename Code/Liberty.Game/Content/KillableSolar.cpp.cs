
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
                    solar.zone_types = ZoneProperties.NONE;
                    for (uint i = 0; !ini.is_value_empty(i); i++)
                    {
                        uint bit = 0;
                        FindNamedValue(ZONE_TYPE_NAMES, (uint)ZONE_TYPE_NAMES.Length, ini.get_value_string(i), ref bit);
                        solar.zone_types |= (ZoneProperties)bit;
                    }
                }
                else if (ini.is_value("pilot_choices"))
                {
                    solar.pilot_choices = ini.get_value_int(0);
                }
            }

            if (!solar.nickname.IsEmpty() && solar.kind != -1 && (solar.all_factions || solar.factions.Count != 0) &&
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

                ContentModule.Current.killable_solars.TryAdd(solar.nickname.get_id(), solar);
            }
        }
    }

    public static KillableSolar? PickKillableSolar(uint faction, int kind, ZoneProperties properties, float difficulty)
    {
        List<KillableSolar> solars = new();
        foreach (KillableSolar solar in ContentModule.Current.killable_solars.Values)
        {
            if ((solar.all_factions || solar.factions.Contains(faction)) && solar.kind == kind &&
                solar.min_difficulty <= difficulty && difficulty <= solar.max_difficulty &&
                (properties | solar.zone_types) == properties)
            {
                solars.Add(solar);
            }
        }

        return solars.Count != 0 ? solars[RandomElementIndex(solars)] : null;
    }

    public static void ReadVignetteCriticalLoot(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("critical_loot"))
            {
                continue;
            }

            VignetteCriticalLoot loot = new();
            ContentModule.Current.critical_loots.Add(loot);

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
                else if (ini.is_value("type"))
                {
                    for (uint i = 0; !ini.is_value_empty(i); i++)
                    {
                        string? type = ini.get_value_string(i);
                        if (string.Equals(type, "destroy", StringComparison.OrdinalIgnoreCase))
                        {
                            loot.types.AddUnique(1);
                        }
                        else if (string.Equals(type, "tractor", StringComparison.OrdinalIgnoreCase))
                        {
                            loot.types.AddUnique(2);
                        }
                        else if (string.Equals(type, "return", StringComparison.OrdinalIgnoreCase))
                        {
                            loot.types.AddUnique(3);
                        }
                    }
                }
            }
        }
    }

    public static VignetteCriticalLoot? FindCriticalLoot(uint faction, uint type)
    {
        List<VignetteCriticalLoot> found = new();
        foreach (VignetteCriticalLoot loot in ContentModule.Current.critical_loots)
        {
            if ((loot.all_factions || loot.factions.Contains(faction)) && loot.types.Contains(type))
            {
                found.Add(loot);
            }
        }

        return found.Count != 0 ? found[RandomElementIndex(found)] : null;
    }

    public static SortedDictionary<uint, KillableSolar> CensusKillableSolars()
    {
        return ContentModule.Current.killable_solars;
    }

    public static List<VignetteCriticalLoot> CensusCriticalLoot()
    {
        return ContentModule.Current.critical_loots;
    }
}

internal static partial class KillableSolar_cpp
{
    internal static readonly ImmutableArray<NamedValue> ZONE_TYPE_NAMES =
    [
        new NamedValue { name = "rock", value = (int)ZoneProperties.ROCK },
        new NamedValue { name = "debris", value = (int)ZoneProperties.DEBRIS },
        new NamedValue { name = "ice", value = (int)ZoneProperties.ICE },
        new NamedValue { name = "lava", value = (int)ZoneProperties.LAVA },
        new NamedValue { name = "crystal", value = (int)ZoneProperties.CRYSTAL },
    ];

    internal static void ReadFactions(INI_Reader ini, ref bool all_factions, VectorSet<uint> factions)
    {
        if (string.Equals(ini.get_value_string(), "all", StringComparison.OrdinalIgnoreCase))
        {
            all_factions = true;
            return;
        }

        all_factions = false;
        for (uint i = 0; !ini.is_value_empty(i); i++)
        {
            uint group = 0;
            Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(i));
            factions.AddUnique(group);
        }
    }
}

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, KillableSolar> killable_solars = new();
    internal readonly List<VignetteCriticalLoot> critical_loots = new();
}
