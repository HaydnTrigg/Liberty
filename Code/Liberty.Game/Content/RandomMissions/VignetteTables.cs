using System.Collections.Generic;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.RandomMissions;

public static class VignetteTables
{
    public static int GetMissionReward(float difficulty)
    {
        SortedList<float, int> money = ContentModule.Current._difficultyMoney;

        int index = 0;
        while (index < money.Count && !(money.Keys[index] > difficulty))
        {
            ++index;
        }

        if (index == money.Count || index == 0)
        {
            return 0;
        }

        float high = money.Keys[index];
        int highMoney = money.Values[index];
        float low = money.Keys[index - 1];
        int lowMoney = money.Values[index - 1];
        return (int)TraderCargo.RoundPrice((uint)FloatToInt((difficulty - low) / (high - low) * (highMoney - lowMoney) + lowMoney));
    }

    public static void LoadRankDifficulties(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("RankAndFormationSizeToDifficulty"))
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue("NPCRank"))
                {
                    int rank = ini.GetValueInt(0);
                    if (!ContentModule.Current._rankDifficulty.TryGetValue(rank, out List<float>? difficulties))
                    {
                        difficulties = new List<float>();
                        ContentModule.Current._rankDifficulty.Add(rank, difficulties);
                    }
                    for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex); valueIndex++)
                    {
                        difficulties.Add(ini.GetValueFloat(valueIndex));
                    }
                }
            }
        }
    }

    public static void PickShipChoice(VignetteShipChoice choice, float difficulty, ReputationGroupId faction)
    {
        VectorSet<uint> classes = new();
        classes.AddUnique(ShipClasses.ClassFighter);

        List<NpcShipArchetype> archetypes = new();
        Factions.FindNpcShipArchetypes(faction, classes, archetypes);

        global::System.Span<bool> ranks = stackalloc bool[MaxRank + 1];
        foreach (NpcShipArchetype? archetype in archetypes)
        {
            if (archetype.Level > 0 && archetype.Level <= MaxRank)
            {
                ranks[archetype.Level] = true;
            }
        }

        global::System.Span<int> sizes = stackalloc int[MaxRank + 1];
        for (int rank = 1; rank <= MaxRank; rank++)
        {
            sizes[rank] = -1;
            if (!ranks[rank])
            {
                continue;
            }

            if (!ContentModule.Current._rankDifficulty.TryGetValue(rank, out List<float>? difficulties))
            {
                continue;
            }
            for (uint difficultyIndex = 0; difficultyIndex < (uint)difficulties.Count; difficultyIndex++)
            {
                if (difficulties[(int)difficultyIndex] > difficulty)
                {
                    if (difficultyIndex != 0)
                    {
                        float below = difficulty - difficulties[(int)difficultyIndex - 1];
                        float above = difficulties[(int)difficultyIndex] - difficulty;
                        sizes[rank] = (int)(above < below ? difficultyIndex + 1 : difficultyIndex);
                    }
                    break;
                }
            }
        }

        WeightedVector<VignetteShipChoice> choices = [];
        for (int rank = 1; rank <= MaxRank; rank++)
        {
            int size = sizes[rank];
            if (size >= 1)
            {
                VignetteShipChoice ships = new(rank, size);
                float weight = GameApi.SinglePlayer() ? SinglePlayerSizeWeights[size] : MultiplayerSizeWeights[size];
                choices.Add((ships, weight));
            }
        }

        int picked = choices.Pick();
        if (picked != -1)
        {
            choice.CopyFrom(choices[picked].value);
        }
        else
        {
            choice.Count = 0;
        }
    }

    public static SolarFormation? PickSolarFormation(VectorSet<SolarKind> kinds)
    {
        const int MaxCandidates = 64;
        SolarFormation?[] formations = new SolarFormation?[MaxCandidates];
        int count = 0;

        foreach (SolarFormation formation in SolarFormation.GetAll().Values)
        {
            VectorSet<SolarKind> required = new();
            VectorSet<SolarKind> optional = new();
            formation.GetRequiredKinds(required);
            formation.GetOptionalKinds(optional);

            bool fits = true;
            foreach (SolarKind kind in required)
            {
                if (!kinds.Contains(kind))
                {
                    fits = false;
                    break;
                }
            }
            foreach (SolarKind kind in kinds)
            {
                if (!fits)
                {
                    break;
                }
                if (!required.Contains(kind) && !optional.Contains(kind))
                {
                    fits = false;
                }
            }

            if (fits)
            {
                formations[count++] = formation;
                if (count == MaxCandidates)
                {
                    break;
                }
            }
        }

        if (count > 0)
        {
            return formations[GameRandom.Index(count)];
        }
        return null;
    }

    public static uint GetVignetteZone(SystemInfo system, in Vector position)
    {
        const int MaxZones = 20;
        global::System.Span<uint> zones = stackalloc uint[MaxZones];
        uint count = 0;
        StarSystems.InZones(system.GetId(), position, 1.0f, zones, MaxZones, ref count);

        uint zone = 0;
        float radius = -1.0f;
        for (uint zoneIndex = 0; zoneIndex < count; zoneIndex++)
        {
            StringId name = StringId.None;
            if (Zones.GetName(zones[(int)zoneIndex], ref name) && name != StringId.None)
            {
                float zoneRadius = Zones.GetRadius(zones[(int)zoneIndex]);
                if (zoneRadius < radius || radius == -1.0f)
                {
                    zone = zones[(int)zoneIndex];
                    radius = zoneRadius;
                }
            }
        }

        if (zone == 0)
        {
            float scale = 0.0f;
            GameApi.GetNavMapScale(system.GetId(), ref scale);

            float halfWidth = 133333.0f / scale;
            zone = (uint)(DoubleToInt(global::System.Math.Floor((position.X + halfWidth) / (halfWidth * 0.25f))) * 8 +
                DoubleToInt(global::System.Math.Floor((position.Z + halfWidth) / (halfWidth * 0.25f))) + 1);
        }

        return zone;
    }

    internal static global::System.ReadOnlySpan<float> SinglePlayerSizeWeights => [0.0f, 0.0f, 3.0f, 9.0f, 6.0f, 2.0f, 1.0f, 1.0f, 1.0f];

    internal static global::System.ReadOnlySpan<float> MultiplayerSizeWeights => [0.0f, 0.0f, 2.0f, 3.0f, 9.0f, 6.0f, 4.0f, 2.0f, 1.0f];

    internal const int MaxRank = 25;
}
