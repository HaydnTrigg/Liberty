
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.IO;
using static System.FormattableString;
using static Liberty.Game.Content.Stats_cpp;

public partial class MPlayerStats
{
    public void visit_system(uint system)
    {
        uint fp7 = 0;
        Pub.GetSystemID(ref fp7, "FP7_system");
        if (system != fp7)
        {
            systems_visited.AddUnique(system);
        }
    }

    public void save(TextWriter? file)
    {
        foreach ((uint type, int count) in ship_types_killed)
        {
            file!.WriteLine(Invariant($"ship_type_killed = {type}, {count}"));
        }
        foreach ((byte type, int count) in rm_completed)
        {
            file!.WriteLine(Invariant($"rm_completed = {type}, {count}"));
        }

        file!.WriteLine(Invariant($"total_time_played = {total_time_played:F6}"));

        foreach (uint system in systems_visited)
        {
            file!.WriteLine(Invariant($"sys_visited = {system}"));
        }
        foreach (uint @base in bases_visited)
        {
            file!.WriteLine(Invariant($"base_visited = {@base}"));
        }
        foreach (uint hole in holes_visited)
        {
            file!.WriteLine(Invariant($"holes_visited = {hole}"));
        }
    }

    public void read_value(INI_Reader ini)
    {
        if (ini.is_value("ship_type_killed"))
        {
            int count = ini.get_value_int(1);
            uint type = (uint)ini.get_value_int(0);
            ship_types_killed.TryAdd(type, count);
        }
        else if (ini.is_value("rm_completed"))
        {
            int count = ini.get_value_int(1);
            byte type = (byte)ini.get_value_int(0);
            rm_completed.TryAdd(type, count);
        }
        else if (ini.is_value("total_time_played"))
        {
            total_time_played = ini.get_value_float(0);
        }
        else if (ini.is_value("sys_visited"))
        {
            systems_visited.AddUnique((uint)ini.get_value_int(0));
        }
        else if (ini.is_value("base_visited"))
        {
            bases_visited.AddUnique((uint)ini.get_value_int(0));
        }
        else if (ini.is_value("holes_visited"))
        {
            holes_visited.AddUnique((uint)ini.get_value_int(0));
        }
    }
}

public partial class MPlayer
{
    public void add_ship_kill(uint type)
    {
        stats.ship_types_killed[type] = stats.ship_types_killed.GetValueOrDefault(type) + 1;
    }

    public void add_time(float time)
    {
        stats.total_time_played += time;
        if (flags_timer != NO_TIME)
        {
            flags_timer -= time;
            if (flags_timer <= 0.0f)
            {
                flags_timer = NO_TIME;
                flags &= ~PlayerFlags.ClampAttitudes;
            }
        }
    }

    public void add_rm_completed(byte type)
    {
        stats.rm_completed[type] = stats.rm_completed.GetValueOrDefault(type) + 1;
    }

    public int get_rm_completed(byte type)
    {
        return stats.rm_completed.GetValueOrDefault(type);
    }

    public int get_bases_visited()
    {
        return stats.bases_visited.Count;
    }

    public int get_holes_visited()
    {
        return stats.holes_visited.Count;
    }

    public int get_systems_visited()
    {
        return stats.systems_visited.Count;
    }

    public int get_time_played()
    {
        return (int)stats.total_time_played;
    }

    public int get_ship_kill_types()
    {
        return stats.ship_types_killed.Count;
    }

    public void get_ship_kills(global::System.Span<ShipTypeKills> kills)
    {
        int index = 0;
        foreach ((uint type, int count) in stats.ship_types_killed)
        {
            kills[index].type = type;
            kills[index].count = count;
            index++;
        }
    }

    public void update_rank()
    {
        uint worth = (uint)(long)get_worth();

        float next_worth = 0.0f;
        uint rank = 0;
        foreach (ToughnessPoint point in ContentModule.Current.s_toughness_scale)
        {
            if (point.worth > worth)
            {
                next_worth = (float)point.worth;
                break;
            }
            rank = (uint)point.rank;
        }
        Pub.Reputation.SetRank(get_rep(), (float)rank);

        if (story_state == STORY_STATE_END)
        {
            int player_rank = 0;
            Pub.Player.GetRank(client, ref player_rank);
            Pub.Player.SetMoneyNeededToNextRank(client, GetMoneyNeeded(worth, ref next_worth, rank, player_rank));
            if (rank > (uint)player_rank)
            {
                Pub.Player.SetRank(client, (int)rank);
            }
        }
    }
}

public readonly record struct ToughnessPoint(uint worth, int rank);

public static partial class Globals
{
    public static void ReadToughnessScale(INI_Reader ini)
    {
        List<ToughnessPoint> toughness_scale = ContentModule.Current.s_toughness_scale;
        int worth = 0;
        while (ini.read_header())
        {
            if (!ini.is_header("PlayerToughnessScale"))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("ptough_graph_pt"))
                {
                    int point_rank = ini.get_value_int(1);
                    uint point_worth = (uint)ini.get_value_int(0);
                    if (point_worth < (uint)worth)
                    {
                        point_worth = (uint)worth;
                    }
                    worth = (int)point_worth;
                    int lower = point_rank < MAX_RANK ? point_rank : MAX_RANK;
                    toughness_scale.Add(new ToughnessPoint(point_worth, 1 < lower ? lower : 1));
                }
            }
            break;
        }

        if (!Pub.SinglePlayer())
        {
            while (worth < MAX_WORTH)
            {
                worth += 1 < worth / 8 ? worth / 8 : 1;
                toughness_scale.Add(new ToughnessPoint((uint)worth, toughness_scale.Count));
            }
        }
    }

    public static List<ToughnessPoint> CensusToughnessScale()
    {
        return ContentModule.Current.s_toughness_scale;
    }
}

internal static partial class Stats_cpp
{
    internal const int MAX_RANK = 40;
    internal const int MAX_WORTH = 999999999;
    internal const int NO_NEXT_RANK = 0x7FFFFFFF;

    internal static int GetMoneyNeeded(uint worth, ref float next_worth, uint rank, int player_rank)
    {
        if (rank < (uint)player_rank)
        {
            next_worth = 0.0f;
            foreach (ToughnessPoint point in ContentModule.Current.s_toughness_scale)
            {
                if (point.rank == player_rank + 1)
                {
                    next_worth = (float)point.worth;
                    break;
                }
            }
        }

        if (next_worth == 0.0f)
        {
            return NO_NEXT_RANK;
        }
        float needed = next_worth - (float)worth;
        return FloatToInt(1.0f < needed ? needed : 1.0f);
    }
}

public sealed partial class ContentModule
{
    internal readonly List<ToughnessPoint> s_toughness_scale = new();
}
