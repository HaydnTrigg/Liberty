using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Content;

public class SolarFormation
{
    public SolarFormation()
    {
        Type = -1;
    }

    public IdString Nickname = new();
    public int Type;
    public List<SolarFormationEntry> Entries = new();

    public void GetOptionalKinds(VectorSet<uint> kinds)
    {
        foreach (SolarFormationEntry entry in Entries)
        {
            if (!entry.Required)
            {
                kinds.AddUnique(entry.Kind);
            }
        }
    }

    public void GetRequiredKinds(VectorSet<uint> kinds)
    {
        foreach (SolarFormationEntry entry in Entries)
        {
            if (entry.Required)
            {
                kinds.AddUnique(entry.Kind);
            }
        }
    }

    public int GetCount()
    {
        return Entries.Count;
    }

    public SolarFormationEntry? GetEntry(uint index)
    {
        return index < (uint)Entries.Count ? Entries[(int)index] : null;
    }

    public static SortedDictionary<uint, SolarFormation> GetAll()
    {
        return ContentModule.Current._solarFormations;
    }

    public static void ReadAll(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("SolarFormation"))
            {
                continue;
            }

            SolarFormation formation = new();
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    formation.Nickname = ini.GetValueString();
                }
                else if (ini.IsValue("type"))
                {
                    NamedValue.Find(s_formationTypes, 4, ini.GetValueString(), ref formation.Type);
                }
                else if (ini.IsValue("pos"))
                {
                    bool required = false;
                    if (string.Equals(ini.GetValueString(0), "mandatory", StringComparison.OrdinalIgnoreCase))
                    {
                        required = true;
                    }

                    uint kind = 0;
                    NamedValue.Find(SolarKinds, 4, ini.GetValueString(1), ref kind);

                    Transform transform = Transform.Identity;
                    float z = ini.GetValueFloat(4);
                    float y = ini.GetValueFloat(3);
                    float x = ini.GetValueFloat(2);
                    transform.Translation = new Vector(x, y, z);
                    if (!ini.IsValueEmpty(5))
                    {
                        float rotationZ = ini.GetValueFloat(8);
                        float rotationY = ini.GetValueFloat(7);
                        float rotationX = ini.GetValueFloat(6);
                        float rotationW = ini.GetValueFloat(5);
                        Quaternion rotation = new(rotationW, rotationX, rotationY, rotationZ);
                        rotation.Normalize();
                        transform.Orientation = new Matrix3(rotation);
                    }

                    formation.Entries.Add(new SolarFormationEntry(required, transform, kind));
                }
            }

            ContentModule.Current._solarFormations.TryAdd(formation.Nickname.GetId(), formation);
        }
    }

    private static readonly ImmutableArray<NamedValue> s_formationTypes =
    [
        new NamedValue { Name = "big_solar_formation", Value = 0 },
        new NamedValue { Name = "battle_background_formation", Value = 1 },
        new NamedValue { Name = "defensive_outpost_formation", Value = 2 },
        new NamedValue { Name = "loot_group_formation", Value = 3 },
    ];

    public static readonly ImmutableArray<NamedValue> SolarKinds =
    [
        new NamedValue { Name = "big_solar", Value = 0 },
        new NamedValue { Name = "defensive_solar", Value = 1 },
        new NamedValue { Name = "killable_neutral", Value = 2 },
        new NamedValue { Name = "background_solar", Value = 3 },
    ];
}
