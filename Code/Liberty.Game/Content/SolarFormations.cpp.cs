
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using static Liberty.Game.Content.SolarFormations_cpp;

public partial class SolarFormation
{
    public void get_optional_kinds(VectorSet<uint> kinds)
    {
        foreach (SolarFormationEntry entry in entries)
        {
            if (!entry.required)
            {
                kinds.AddUnique(entry.kind);
            }
        }
    }

    public void get_required_kinds(VectorSet<uint> kinds)
    {
        foreach (SolarFormationEntry entry in entries)
        {
            if (entry.required)
            {
                kinds.AddUnique(entry.kind);
            }
        }
    }

    public int get_count()
    {
        return entries.Count;
    }

    public SolarFormationEntry? get_entry(uint index)
    {
        return index < (uint)entries.Count ? entries[(int)index] : null;
    }
}

public static partial class Globals
{
    public static SortedDictionary<uint, SolarFormation> GetSolarFormations()
    {
        return ContentModule.Current.solar_formations;
    }

    public static void ReadSolarFormations(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("SolarFormation"))
            {
                continue;
            }

            SolarFormation formation = new();
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    formation.nickname = ini.get_value_string();
                }
                else if (ini.is_value("type"))
                {
                    FindNamedValue(FORMATION_TYPES, 4, ini.get_value_string(), ref formation.type);
                }
                else if (ini.is_value("pos"))
                {
                    bool required = false;
                    if (string.Equals(ini.get_value_string(0), "mandatory", StringComparison.OrdinalIgnoreCase))
                    {
                        required = true;
                    }

                    uint kind = 0;
                    FindNamedValue(g_solar_kinds, 4, ini.get_value_string(1), ref kind);

                    Transform xform = Transform.Identity;
                    float z = ini.get_value_float(4);
                    float y = ini.get_value_float(3);
                    float x = ini.get_value_float(2);
                    xform.Translation = new Vector(x, y, z);
                    if (!ini.is_value_empty(5))
                    {
                        float qz = ini.get_value_float(8);
                        float qy = ini.get_value_float(7);
                        float qx = ini.get_value_float(6);
                        float qw = ini.get_value_float(5);
                        Quaternion rotation = new(qw, qx, qy, qz);
                        rotation.Normalize();
                        xform.Orientation = new Matrix3(rotation);
                    }

                    formation.entries.Add(new SolarFormationEntry(required, xform, kind));
                }
            }

            ContentModule.Current.solar_formations.TryAdd(formation.nickname.get_id(), formation);
        }
    }
}

internal static partial class SolarFormations_cpp
{
    internal static readonly ImmutableArray<NamedValue> FORMATION_TYPES =
    [
        new NamedValue { name = "big_solar_formation", value = 0 },
        new NamedValue { name = "battle_background_formation", value = 1 },
        new NamedValue { name = "defensive_outpost_formation", value = 2 },
        new NamedValue { name = "loot_group_formation", value = 3 },
    ];
}

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, SolarFormation> solar_formations = new();
}
