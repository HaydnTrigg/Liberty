using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Common;

namespace Liberty.Game.Content;

public class SolarFormation
{
    public SolarFormation()
    {
        Type = SolarFormationType.None;
    }

    public IdString Nickname = new();
    public SolarFormationType Type;
    public List<SolarFormationEntry> Entries = new();

    public void GetOptionalKinds(VectorSet<SolarKind> kinds)
    {
        foreach (SolarFormationEntry entry in Entries)
        {
            if (!entry.Required)
            {
                kinds.AddUnique(entry.Kind);
            }
        }
    }

    public void GetRequiredKinds(VectorSet<SolarKind> kinds)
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
                    Archetype.FindName(s_formationTypes.AsSpan(), ini.GetValueString(), ref formation.Type);
                }
                else if (ini.IsValue("pos"))
                {
                    bool required = false;
                    if (string.Equals(ini.GetValueString(0), "mandatory", StringComparison.OrdinalIgnoreCase))
                    {
                        required = true;
                    }

                    SolarKind kind = SolarKind.Big;
                    Archetype.FindName(SolarKinds.AsSpan(), ini.GetValueString(1), ref kind);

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

    private static readonly ImmutableArray<Archetype.NameValue<SolarFormationType>> s_formationTypes =
    [
        new() { Name = "big_solar_formation", Value = SolarFormationType.BigSolar },
        new() { Name = "battle_background_formation", Value = SolarFormationType.BattleBackground },
        new() { Name = "defensive_outpost_formation", Value = SolarFormationType.DefensiveOutpost },
        new() { Name = "loot_group_formation", Value = SolarFormationType.LootGroup },
    ];

    internal static readonly ImmutableArray<Archetype.NameValue<SolarKind>> SolarKinds =
    [
        new() { Name = "big_solar", Value = SolarKind.Big },
        new() { Name = "defensive_solar", Value = SolarKind.Defensive },
        new() { Name = "killable_neutral", Value = SolarKind.KillableNeutral },
        new() { Name = "background_solar", Value = SolarKind.Background },
    ];
}
