
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.Difficulty_cpp;

public readonly record struct RankDifficulty(int state, float difficulty);

public static partial class Globals
{
    public static void LoadRankDiffs(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("RankDiffDB"))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("rank_diff"))
                {
                    int state = 0;
                    FindNamedValue(g_story_state_names, 43, ini.get_value_string(0), ref state);
                    ContentModule.Current.s_rank_difficulties.Add(new RankDifficulty(state, ClampDifficulty(ini.get_value_float(1))));
                }
            }
        }

        ContentModule.Current.s_rank_difficulties.SortAsVisualCpp((a, b) => a.state < b.state);
    }

    public static void ClearRankDiffs()
    {
        ContentModule.Current.s_rank_difficulties.Clear();
    }

    public static float GetMissionDifficulty(MPlayer? player, float low, float high)
    {
        if (!Pub.SinglePlayer())
        {
            float difficulty = high;
            if (GameRandom.Next(3) != 0)
            {
                difficulty = (float)(global::System.Math.Pow(DIFFICULTY_STEP, 2.0 * GameRandom.Next(3) + 2.0) * high);
            }
            difficulty = ClampDifficulty(difficulty);
            return (float)(difficulty - RandomCurve() * (difficulty - low));
        }

        double spread = global::System.Math.Pow(DIFFICULTY_STEP, (double)DIFFICULTY_RANGE);
        float difficulty2 = FindRankDifficulty(player!.story_state);
        float lowest = ClampDifficulty((float)(difficulty2 / spread));
        float highest = ClampDifficulty((float)(difficulty2 * spread));

        if (highest <= low)
        {
            return NO_DIFFICULTY;
        }

        if (highest >= high)
        {
            float bottom = (float)(high / spread);
            if (low > bottom)
            {
                bottom = low;
            }
            return (float)(high - RandomCurve() * (high - bottom));
        }

        if (lowest < low)
        {
            lowest = low;
        }
        return (float)(highest - RandomCurve() * (highest - lowest));
    }

    public static int CompareMissionDifficulty(MPlayer? player, float difficulty)
    {
        float own = FindRankDifficulty(player!.story_state);

        if (own / DIFFICULTY_FACTOR > difficulty)
        {
            return -1;
        }
        return difficulty > DIFFICULTY_FACTOR * own ? 1 : 0;
    }

    public static List<RankDifficulty> CensusRankDifficulties()
    {
        return new List<RankDifficulty>(ContentModule.Current.s_rank_difficulties);
    }
}

internal static partial class Difficulty_cpp
{
    internal const float DIFFICULTY_STEP = 1.3689f;
    internal const float DIFFICULTY_RANGE = 3.0f;
    internal const float DIFFICULTY_FACTOR = 1.1844499111175537f;

    internal static double RandomCurve()
    {
        return global::System.Math.Cos(GameRandom.NextSingle() * (MathConstants.Pi / 2.0));
    }

    internal static float FindRankDifficulty(int state)
    {
        List<RankDifficulty> rank_difficulties = ContentModule.Current.s_rank_difficulties;
        if (rank_difficulties.Count == 0)
        {
            return DIFFICULTY_MIN;
        }

        RankDifficulty last = rank_difficulties[0];
        foreach (RankDifficulty entry in rank_difficulties)
        {
            if (entry.state == state)
            {
                return entry.difficulty;
            }
            if (entry.state >= state)
            {
                return last.difficulty;
            }
            last = entry;
        }

        return last.difficulty;
    }
}

public sealed partial class ContentModule
{
    internal readonly List<RankDifficulty> s_rank_difficulties = new();
}
