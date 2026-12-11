
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.VignetteTables_cpp;

public static partial class Globals
{
    public static int GetMissionReward(float difficulty)
    {
        SortedList<float, int> money = ContentModule.Current.difficulty_money;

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
        int high_money = money.Values[index];
        float low = money.Keys[index - 1];
        int low_money = money.Values[index - 1];
        return (int)RoundPrice((uint)FloatToInt((difficulty - low) / (high - low) * (high_money - low_money) + low_money));
    }

    public static void LoadRankDifficulties(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("RankAndFormationSizeToDifficulty"))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("NPCRank"))
                {
                    int rank = ini.get_value_int(0);
                    if (!ContentModule.Current.rank_difficulty.TryGetValue(rank, out List<float>? difficulties))
                    {
                        difficulties = new List<float>();
                        ContentModule.Current.rank_difficulty.Add(rank, difficulties);
                    }
                    for (uint i = 1; !ini.is_value_empty(i); i++)
                    {
                        difficulties.Add(ini.get_value_float(i));
                    }
                }
            }
        }
    }

    public static void PickShipChoice(VignetteShipChoice choice, float difficulty, uint faction)
    {
        VectorSet<uint> classes = new();
        classes.AddUnique(SHIPCLASS_CLASS_FIGHTER);

        List<NpcShipArch?> archs = new();
        GetNpcShipArchs(faction, classes, archs);

        global::System.Span<bool> ranks = stackalloc bool[MAX_RANK + 1];
        foreach (NpcShipArch? arch in archs)
        {
            if (arch!.level > 0 && arch.level <= MAX_RANK)
            {
                ranks[arch.level] = true;
            }
        }

        global::System.Span<int> sizes = stackalloc int[MAX_RANK + 1];
        for (int rank = 1; rank <= MAX_RANK; rank++)
        {
            sizes[rank] = -1;
            if (!ranks[rank])
            {
                continue;
            }

            if (!ContentModule.Current.rank_difficulty.TryGetValue(rank, out List<float>? difficulties))
            {
                continue;
            }
            for (uint i = 0; i < (uint)difficulties.Count; i++)
            {
                if (difficulties[(int)i] > difficulty)
                {
                    if (i != 0)
                    {
                        float below = difficulty - difficulties[(int)i - 1];
                        float above = difficulties[(int)i] - difficulty;
                        sizes[rank] = (int)(above < below ? i + 1 : i);
                    }
                    break;
                }
            }
        }

        weighted_vector<VignetteShipChoice> choices = [];
        for (int rank = 1; rank <= MAX_RANK; rank++)
        {
            int size = sizes[rank];
            if (size >= 1)
            {
                VignetteShipChoice ships = new(rank, size);
                float weight = Pub.SinglePlayer() ? SP_SIZE_WEIGHTS[size] : MP_SIZE_WEIGHTS[size];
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
            choice.count = 0;
        }
    }

    public static SolarFormation? PickSolarFormation(VectorSet<uint> kinds)
    {
        SolarFormation?[] formations = new SolarFormation?[64];
        int count = 0;

        foreach (SolarFormation formation in GetSolarFormations().Values)
        {
            VectorSet<uint> required = new();
            VectorSet<uint> optional = new();
            formation.get_required_kinds(required);
            formation.get_optional_kinds(optional);

            bool fits = true;
            foreach (uint kind in required)
            {
                if (!kinds.Contains(kind))
                {
                    fits = false;
                    break;
                }
            }
            foreach (uint kind in kinds)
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
                if (count == 64)
                {
                    break;
                }
            }
        }

        if (count > 0)
        {
            return formations[RandomIndex(count)];
        }
        return null;
    }

    public static uint GetVignetteZone(SystemInfo? system, in Vector position)
    {
        global::System.Span<uint> zones = stackalloc uint[20];
        uint count = 0;
        Pub.System.InZones(system!.get_id(), position, 1.0f, zones, 20, ref count);

        uint zone = 0;
        float radius = -1.0f;
        for (uint i = 0; i < count; i++)
        {
            uint name = 0;
            if (Pub.Zone.GetName(zones[(int)i], ref name) && name != 0)
            {
                float zone_radius = Pub.Zone.GetRadius(zones[(int)i]);
                if (zone_radius < radius || radius == -1.0f)
                {
                    zone = zones[(int)i];
                    radius = zone_radius;
                }
            }
        }

        if (zone == 0)
        {
            float scale = 0.0f;
            Pub.GetNavMapScale(system.get_id(), ref scale);

            float size = 133333.0f / scale;
            zone = (uint)(DoubleToInt(global::System.Math.Floor((position.X + size) / (size * 0.25f))) * 8 +
                DoubleToInt(global::System.Math.Floor((position.Z + size) / (size * 0.25f))) + 1);
        }

        return zone;
    }
}

internal static partial class VignetteTables_cpp
{
    internal static global::System.ReadOnlySpan<float> SP_SIZE_WEIGHTS => [0.0f, 0.0f, 3.0f, 9.0f, 6.0f, 2.0f, 1.0f, 1.0f, 1.0f];
    internal static global::System.ReadOnlySpan<float> MP_SIZE_WEIGHTS => [0.0f, 0.0f, 2.0f, 3.0f, 9.0f, 6.0f, 4.0f, 2.0f, 1.0f];
    internal const int MAX_RANK = 25;
}
