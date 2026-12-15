using System.Collections.Generic;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.RandomMissions;

public static class MissionDifficulty
{
    public const float None = 0.0f;

    public static void LoadRankDifficulties(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("RankDiffDB"))
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue("rank_diff"))
                {
                    StoryState state = StoryState.Base0Rank;
                    StoryStates.Find(ini.GetValueString(0), ref state);
                    ContentModule.Current._rankDifficulties.Add(new RankDifficulty(state, Difficulty.Clamp(ini.GetValueFloat(1))));
                }
            }
        }

        ContentModule.Current._rankDifficulties.SortAsVisualCpp((first, second) => first.StoryState < second.StoryState);
    }

    public static void ClearRankDifficulties()
    {
        ContentModule.Current._rankDifficulties.Clear();
    }

    public static float ForPlayer(ContentPlayer player, float low, float high)
    {
        if (!GameApi.SinglePlayer())
        {
            float difficulty = high;
            if (GameRandom.Next(3) != 0)
            {
                difficulty = (float)(global::System.Math.Pow(DifficultyStep, 2.0 * GameRandom.Next(3) + 2.0) * high);
            }
            difficulty = Difficulty.Clamp(difficulty);
            return (float)(difficulty - RandomCurve() * (difficulty - low));
        }

        double spread = global::System.Math.Pow(DifficultyStep, (double)DifficultyRange);
        float rankDifficulty = FindRankDifficulty(player.StoryState);
        float lowest = Difficulty.Clamp((float)(rankDifficulty / spread));
        float highest = Difficulty.Clamp((float)(rankDifficulty * spread));

        if (highest <= low)
        {
            return None;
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

    public static int CompareToPlayer(ContentPlayer player, float difficulty)
    {
        float own = FindRankDifficulty(player.StoryState);

        if (own / DifficultyFactor > difficulty)
        {
            return -1;
        }
        return difficulty > DifficultyFactor * own ? 1 : 0;
    }

    public static List<RankDifficulty> CensusRankDifficulties()
    {
        return new List<RankDifficulty>(ContentModule.Current._rankDifficulties);
    }

    internal const float DifficultyStep = 1.3689f;

    internal const float DifficultyRange = 3.0f;

    internal const float DifficultyFactor = 1.1844499111175537f;

    internal static double RandomCurve()
    {
        return global::System.Math.Cos(GameRandom.NextSingle() * (MathConstants.Pi / 2.0));
    }

    internal static float FindRankDifficulty(StoryState state)
    {
        List<RankDifficulty> rankDifficulties = ContentModule.Current._rankDifficulties;
        if (rankDifficulties.Count == 0)
        {
            return Difficulty.Minimum;
        }

        RankDifficulty last = rankDifficulties[0];
        foreach (RankDifficulty entry in rankDifficulties)
        {
            if (entry.StoryState == state)
            {
                return entry.Difficulty;
            }
            if (entry.StoryState >= state)
            {
                return last.Difficulty;
            }
            last = entry;
        }

        return last.Difficulty;
    }
}
