
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Players_cpp;

public static partial class Globals
{
    public static MPlayer? FindPlayer(uint client)
    {
        StdMap<uint, MPlayer?>.Iterator it = g_players.find(client);
        return it != g_players.end() ? it.Value.second : null;
    }

    public static MPlayer? FindPlayerByMission(uint mission)
    {
        foreach (ref StdPair<uint, MPlayer?> player in g_players)
        {
            if (player.second!.get_mission() == mission)
            {
                return player.second;
            }
        }
        return null;
    }

    public static MPlayer? FindPlayerByShip(uint ship)
    {
        foreach (ref StdPair<uint, MPlayer?> player in g_players)
        {
            if (player.second!.ship != null && player.second.ship.get_id() == ship)
            {
                return player.second;
            }
        }
        return null;
    }

    public static MPlayer? GetFirstPlayer()
    {
        return g_players.empty() ? null : g_players.begin().Value.second;
    }

    public static bool HasPlayersInSystem(uint system)
    {
        return !GetSystemInfo(system)!.get_players().empty();
    }
}

internal static partial class Players_cpp
{
}
