
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Difficulty_cpp;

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
                    RankDifficulty entry = new();
                    entry.state = 0;
                    FindNamedValue(g_story_state_names, 43, ini.get_value_string(0), ref entry.state);
                    entry.difficulty = ClampDifficulty(ini.get_value_float(1));
                    s_rank_difficulties.push_back(entry);
                }
            }
        }

        Std.sort(s_rank_difficulties.begin(), s_rank_difficulties.end(),
            (RankDifficulty a, RankDifficulty b) => a.state < b.state);
    }

    public static void ClearRankDiffs()
    {
        s_rank_difficulties.clear();
    }

    public static float GetMissionDifficulty(MPlayer? player, float low, float high)
    {
        if (!Pub.SinglePlayer())
        {
            float difficulty = high;
            if (CRuntime.rand() % 3 != 0)
            {
                difficulty = (float)(global::System.Math.Pow(DIFFICULTY_STEP, 2.0 * (CRuntime.rand() % 3) + 2.0) * high);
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

    public static StdVector<StdPair<int, float>> CensusRankDifficulties()
    {
        StdVector<StdPair<int, float>> table = new();
        foreach (RankDifficulty entry in s_rank_difficulties)
        {
            table.push_back(new StdPair<int, float>(entry.state, entry.difficulty));
        }
        return table;
    }
}

internal static partial class Difficulty_cpp
{
    public partial class RankDifficulty : IClone<RankDifficulty>
    {
        public int state;
        public float difficulty;

        public RankDifficulty Clone()
        {
            RankDifficulty copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(RankDifficulty other)
        {
            state = other.state;
            difficulty = other.difficulty;
        }
    }

    internal static StdVector<RankDifficulty> s_rank_difficulties = new(() => new RankDifficulty());
    internal const float DIFFICULTY_STEP = 1.3689f;
    internal const float DIFFICULTY_RANGE = 3.0f;
    internal const float DIFFICULTY_FACTOR = 1.1844499111175537f;

    internal static double RandomCurve()
    {
        return global::System.Math.Cos(CRuntime.rand() / 32768.0f * (MathConstants.Pi / 2.0));
    }

    internal static float FindRankDifficulty(int state)
    {
        if (s_rank_difficulties.empty())
        {
            return DIFFICULTY_MIN;
        }

        StdVector<RankDifficulty>.Iterator it = s_rank_difficulties.begin();
        StdVector<RankDifficulty>.Iterator last = it;

        for (; it != s_rank_difficulties.end(); ++it)
        {
            if (it.Value.state == state)
            {
                return it.Value.difficulty;
            }
            if (it.Value.state >= state)
            {
                return last.Value.difficulty;
            }
            last = it;
        }

        return last.Value.difficulty;
    }
}
