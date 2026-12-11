
namespace Liberty.Game.Content;
using static Liberty.Game.Content.RepGroupIni_cpp;

public partial class KnowRecord
{
    public bool is_available(MPlayer? player, float reputation)
    {
        return reputation >= REP_LEVELS[(int)level] && !player!.knows(knowledge);
    }

    public bool read(INI_Reader ini)
    {
        text = ini.get_value_int(0);
        knowledge = (uint)ini.get_value_int(1);
        cost = (uint)ini.get_value_int(2);
        level = (uint)ini.get_value_int(3);
        return level < 4;
    }
}

public partial class RumorRecord
{
    public bool read(INI_Reader ini)
    {
        if (!FindNamedValue(g_story_state_names, 43, ini.get_value_string(0), ref min_rank) ||
            !FindNamedValue(g_story_state_names, 43, ini.get_value_string(1), ref max_rank))
        {
            return false;
        }
        level = ini.get_value_int(2);
        if (level < 0 || level > 3)
        {
            return false;
        }

        uint count = 0;
        for (uint i = 3; count < (uint)texts.Length && !ini.is_value_empty(i); i++)
        {
            texts[count++] = (uint)ini.get_value_int(i);
        }
        return true;
    }

    public uint get_weight(MPlayer? player, float reputation)
    {
        int state = player!.story_state;
        if (state < min_rank || state > max_rank || reputation < REP_LEVELS[level] || player.get_known(texts[0]) != 0)
        {
            return 0;
        }

        if (min_rank > 0 && max_rank < STORY_STATE_END)
        {
            return 64;
        }
        return (uint)((level + 1) * 5);
    }
}

public partial class BribeRecord
{
    public bool is_available(MPlayer? player)
    {
        float reputation = 0.0f;
        int rep = player!.get_rep();
        Pub.Reputation.GetReputation(rep, faction, ref reputation);
        return reputation < REP_FRIENDLY;
    }

    public bool read(INI_Reader ini)
    {
        if (!Pub.Reputation.GetReputationGroup(ref faction, ini.get_value_string(0)))
        {
            return false;
        }

        cost = (uint)ini.get_value_int(1);
        if (cost == 0)
        {
            return false;
        }

        text = ini.get_value_int(2);
        return true;
    }
}

internal static partial class RepGroupIni_cpp
{
    internal static global::System.ReadOnlySpan<float> REP_LEVELS => [0.0f, 0.2f, 0.4f, 0.6f];
}
