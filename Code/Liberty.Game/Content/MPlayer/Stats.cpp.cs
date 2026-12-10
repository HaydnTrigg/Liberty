
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Stats_cpp;

public partial class MPlayerStats
{
    public void visit_system(uint system)
    {
        uint fp7 = 0;
        Pub.GetSystemID(ref fp7, "FP7_system");
        if (system != fp7)
        {
            systems_visited.insert(system);
        }
    }

    public void save(CFile? file)
    {
        foreach (ref StdPair<uint, int> kill in ship_types_killed)
        {
            CFile.fprintf(file!, "ship_type_killed = %u, %d\n", kill.first, kill.second);
        }
        foreach (ref StdPair<byte, int> completed in rm_completed)
        {
            CFile.fprintf(file!, "rm_completed = %u, %d\n", (int)completed.first, completed.second);
        }
        foreach (ref StdPair<byte, int> aborted in rm_aborted)
        {
            CFile.fprintf(file!, "rm_aborted = %u, %d\n", (int)aborted.first, aborted.second);
        }
        foreach (ref StdPair<byte, int> failed in rm_failed)
        {
            CFile.fprintf(file!, "rm_failed = %u, %d\n", (int)failed.first, failed.second);
        }

        CFile.fprintf(file!, "total_cash_earned = %f\n", total_cash_earned);
        CFile.fprintf(file!, "total_time_played = %f\n", total_time_played);

        foreach (uint system in systems_visited)
        {
            CFile.fprintf(file!, "sys_visited = %u\n", system);
        }
        foreach (uint @base in bases_visited)
        {
            CFile.fprintf(file!, "base_visited = %u\n", @base);
        }
        foreach (uint hole in holes_visited)
        {
            CFile.fprintf(file!, "holes_visited = %u\n", hole);
        }
    }

    public void read_value(INI_Reader ini)
    {
        if (ini.is_value("ship_type_killed"))
        {
            int count = ini.get_value_int(1);
            uint type = (uint)ini.get_value_int(0);
            ship_types_killed.insert(new StdPair<uint, int>(type, count));
        }
        else if (ini.is_value("rm_completed"))
        {
            int count = ini.get_value_int(1);
            byte type = (byte)ini.get_value_int(0);
            rm_completed.insert(new StdPair<byte, int>(type, count));
        }
        else if (ini.is_value("rm_aborted"))
        {
            int count = ini.get_value_int(1);
            byte type = (byte)ini.get_value_int(0);
            rm_aborted.insert(new StdPair<byte, int>(type, count));
        }
        else if (ini.is_value("rm_failed"))
        {
            int count = ini.get_value_int(1);
            byte type = (byte)ini.get_value_int(0);
            rm_failed.insert(new StdPair<byte, int>(type, count));
        }
        else if (ini.is_value("total_cash_earned"))
        {
            total_cash_earned = ini.get_value_float(0);
        }
        else if (ini.is_value("total_time_played"))
        {
            total_time_played = ini.get_value_float(0);
        }
        else if (ini.is_value("sys_visited"))
        {
            systems_visited.insert((uint)ini.get_value_int(0));
        }
        else if (ini.is_value("base_visited"))
        {
            bases_visited.insert((uint)ini.get_value_int(0));
        }
        else if (ini.is_value("holes_visited"))
        {
            holes_visited.insert((uint)ini.get_value_int(0));
        }
    }
}

public partial class MPlayer
{
    public void add_ship_kill(uint type)
    {
        stats.ship_types_killed[type]++;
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
                flags &= ~4u;
            }
        }
    }

    public void add_rm_completed(byte type)
    {
        stats.rm_completed[type]++;
    }

    public void add_rm_aborted(byte type)
    {
        stats.rm_aborted[type]++;
    }

    public void add_rm_failed(byte type)
    {
        stats.rm_failed[type]++;
    }

    public int get_rm_completed(byte type)
    {
        StdMap<byte, int>.Iterator it = stats.rm_completed.find(type);
        return it != stats.rm_completed.end() ? it.Value.second : 0;
    }

    public int get_rm_aborted(byte type)
    {
        StdMap<byte, int>.Iterator it = stats.rm_aborted.find(type);
        return it != stats.rm_aborted.end() ? it.Value.second : 0;
    }

    public int get_rm_failed(byte type)
    {
        StdMap<byte, int>.Iterator it = stats.rm_failed.find(type);
        return it != stats.rm_failed.end() ? it.Value.second : 0;
    }

    public int get_bases_visited()
    {
        return stats.bases_visited.size();
    }

    public int get_holes_visited()
    {
        return stats.holes_visited.size();
    }

    public int get_systems_visited()
    {
        return stats.systems_visited.size();
    }

    public int get_cash_earned()
    {
        return CRuntime.LegacyFtol(stats.total_cash_earned);
    }

    public int get_time_played()
    {
        return CRuntime.LegacyFtol(stats.total_time_played);
    }

    public int get_ship_kill_types()
    {
        return stats.ship_types_killed.size();
    }

    public void get_ship_kills(global::System.Span<ShipTypeKills> kills)
    {
        int index = 0;
        foreach (ref StdPair<uint, int> kill in stats.ship_types_killed)
        {
            kills[index].type = kill.first;
            kills[index].count = kill.second;
            index++;
        }
    }

    public void update_rank()
    {
        uint worth = (uint)CRuntime.LegacyFtol(get_worth());

        float next_worth = 0.0f;
        StdVector<StdPair<uint, int>>.Iterator last = s_toughness_scale.begin();
        StdVector<StdPair<uint, int>>.Iterator it = last;
        for (; it != s_toughness_scale.end(); ++it)
        {
            if (it.Value.first > worth)
            {
                next_worth = (float)it.Value.first;
                break;
            }
            last = it;
        }

        uint rank = last == it ? 0 : (uint)last.Value.second;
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

public static partial class Globals
{
    public static void ReadToughnessScale(INI_Reader ini)
    {
        int worth = 0;
        while (ini.read_header())
        {
            if (!ini.is_header("PlayerToughnessScale"))
            {
                continue;
            }

            s_toughness_scale.reserve(MAX_RANK + 1);
            while (ini.read_value())
            {
                if (ini.is_value("ptough_graph_pt"))
                {
                    int point_rank = ini.get_value_int(1);
                    uint point_worth = (uint)ini.get_value_int(0);
                    StdPair<uint, int> point = new(point_worth, point_rank);
                    if (point.first < (uint)worth)
                    {
                        point.first = (uint)worth;
                    }
                    worth = (int)point.first;
                    int lower = point.second < MAX_RANK ? point.second : MAX_RANK;
                    point.second = 1 < lower ? lower : 1;
                    s_toughness_scale.push_back(point);
                }
            }
            break;
        }

        if (!Pub.SinglePlayer())
        {
            while (worth < MAX_WORTH)
            {
                worth += 1 < worth / 8 ? worth / 8 : 1;
                s_toughness_scale.push_back(new StdPair<uint, int>((uint)worth, s_toughness_scale.size()));
            }
        }
    }

    public static StdVector<StdPair<uint, int>> CensusToughnessScale()
    {
        return s_toughness_scale;
    }
}

internal static partial class Stats_cpp
{

    internal static StdVector<StdPair<uint, int>> s_toughness_scale = new();
    internal const int MAX_RANK = 40;
    internal const int MAX_WORTH = 999999999;
    internal const int NO_NEXT_RANK = 0x7FFFFFFF;

    internal static int GetMoneyNeeded(uint worth, ref float next_worth, uint rank, int player_rank)
    {
        if (rank < (uint)player_rank)
        {
            next_worth = 0.0f;
            foreach (ref StdPair<uint, int> point in s_toughness_scale)
            {
                if (point.second == player_rank + 1)
                {
                    next_worth = (float)point.first;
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
