using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class KillableSolar
{
    public KillableSolar()
    {
        Kind = SolarKind.None;
        MinDifficulty = -1.0f;
        MaxDifficulty = -1.0f;
        PilotChoices = 1;
    }

    public IdString Nickname = new();

    public SolarKind Kind;

    public int DescriptionIndex;

    public bool AllFactions;

    public VectorSet<ReputationGroupId> Factions = new();

    public ArchetypeId Archetype;

    public uint Loadout;

    public float MinHitPoints;

    public float MaxHitPoints;

    public float MinDifficulty;

    public float MaxDifficulty;

    public ZoneProperties ZoneTypes;

    public int PilotChoices;

    private static readonly IniFields<KillableSolar> s_solarFields = new()
    {
        ["nickname"] = (solar, ini) => solar.Nickname = ini.Value,
        ["solar_type"] = (solar, ini) => Common.Archetype.FindName(SolarFormation.SolarKinds.AsSpan(), ini.Value, ref solar.Kind),
        ["string_id"] = (solar, ini) => solar.DescriptionIndex = ini.GetInt(0),
        ["faction"] = (solar, ini) => ReadFactions(ini, ref solar.AllFactions, solar.Factions),
        ["archetype"] = (solar, ini) => solar.Archetype = ArchetypeId.FromNickname(ini.Value),
        ["loadout"] = (solar, ini) => GameApi.GetLoadoutId(ref solar.Loadout, ini.Value),
        ["hitpoints"] = (solar, ini) =>
        {
            solar.MinHitPoints = (float)ini.GetInt(0);
            if (ini.IsEmpty(1))
            {
                solar.MaxHitPoints = solar.MinHitPoints;
            }
            else
            {
                solar.MaxHitPoints = (float)ini.GetInt(1);
            }
        },
        ["difficulty"] = (solar, ini) =>
        {
            solar.MinDifficulty = ini.GetFloat(0);
            solar.MaxDifficulty = ini.GetFloat(1);
        },
        ["only_allowed_in_zone_type"] = (solar, ini) =>
        {
            solar.ZoneTypes = ZoneProperties.None;
            for (uint valueIndex = 0; !ini.IsEmpty(valueIndex); valueIndex++)
            {
                ZoneProperties zoneType = ZoneProperties.None;
                Common.Archetype.FindName(s_zoneTypeNames.AsSpan(), ini.GetString(valueIndex), ref zoneType);
                solar.ZoneTypes |= zoneType;
            }
        },
        ["pilot_choices"] = (solar, ini) => solar.PilotChoices = ini.GetInt(0),
    };

    public static void ReadAll(IniReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("KillableSolar"))
            {
                continue;
            }

            KillableSolar solar = new();
            while (ini.ReadValue())
            {
                s_solarFields.Read(ini, solar);
            }

            if (!solar.Nickname.IsEmpty() && solar.Kind != SolarKind.None && (solar.AllFactions || solar.Factions.Count != 0) &&
                solar.Archetype != ArchetypeId.None && solar.Loadout != 0 && solar.MinHitPoints > 0.0f &&
                solar.MaxHitPoints >= solar.MinHitPoints && solar.MinDifficulty >= Difficulty.Minimum &&
                solar.MinDifficulty <= solar.MaxDifficulty && solar.MaxDifficulty <= Difficulty.Maximum)
            {
                int hitPoints = 0;
                GameApi.GetMaxHitPoints(solar.Archetype, ref hitPoints);
                if (solar.MaxHitPoints > (float)hitPoints)
                {
                    solar.MinHitPoints = (float)hitPoints;
                    solar.MaxHitPoints = solar.MinHitPoints;
                }

                ContentModule.Current._killableSolars.TryAdd(solar.Nickname.GetId(), solar);
            }
        }
    }

    public static KillableSolar? Pick(ReputationGroupId faction, SolarKind kind, ZoneProperties properties, float difficulty)
    {
        List<KillableSolar> solars = new();
        foreach (KillableSolar solar in ContentModule.Current._killableSolars.Values)
        {
            if ((solar.AllFactions || solar.Factions.Contains(faction)) && solar.Kind == kind &&
                solar.MinDifficulty <= difficulty && difficulty <= solar.MaxDifficulty &&
                (properties | solar.ZoneTypes) == properties)
            {
                solars.Add(solar);
            }
        }

        return solars.Count != 0 ? solars[GameRandom.ElementIndex(solars)] : null;
    }

    public static SortedDictionary<uint, KillableSolar> Census()
    {
        return ContentModule.Current._killableSolars;
    }

    private static readonly ImmutableArray<Common.Archetype.NameValue<ZoneProperties>> s_zoneTypeNames =
    [
        new() { Name = "rock", Value = ZoneProperties.Rock },
        new() { Name = "debris", Value = ZoneProperties.Debris },
        new() { Name = "ice", Value = ZoneProperties.Ice },
        new() { Name = "lava", Value = ZoneProperties.Lava },
        new() { Name = "crystal", Value = ZoneProperties.Crystal },
    ];

    internal static void ReadFactions(IniReader ini, ref bool allFactions, VectorSet<ReputationGroupId> factions)
    {
        if (string.Equals(ini.Value, "all", StringComparison.OrdinalIgnoreCase))
        {
            allFactions = true;
            return;
        }

        allFactions = false;
        for (uint valueIndex = 0; !ini.IsEmpty(valueIndex); valueIndex++)
        {
            ReputationGroupId group = default;
            Reputations.GetReputationGroup(ref group, ini.GetString(valueIndex));
            factions.AddUnique(group);
        }
    }
}
