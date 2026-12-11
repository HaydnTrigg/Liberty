
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.Linq;

public static partial class Globals
{
    public static MPlayer? FindPlayer(uint client)
    {
        return ContentModule.Current.g_players.GetValueOrDefault(client);
    }

    public static MPlayer? FindPlayerByMission(uint mission)
    {
        foreach (KeyValuePair<uint, MPlayer?> player in ContentModule.Current.g_players)
        {
            if (player.Value!.get_mission() == mission)
            {
                return player.Value;
            }
        }
        return null;
    }

    public static MPlayer? FindPlayerByShip(uint ship)
    {
        foreach (KeyValuePair<uint, MPlayer?> player in ContentModule.Current.g_players)
        {
            if (player.Value!.ship != null && player.Value.ship.get_id() == ship)
            {
                return player.Value;
            }
        }
        return null;
    }

    public static MPlayer? GetFirstPlayer()
    {
        return ContentModule.Current.g_players.Count == 0 ? null : ContentModule.Current.g_players.First().Value;
    }

    public static bool HasPlayersInSystem(uint system)
    {
        return GetSystemInfo(system)!.get_players().Count != 0;
    }
}
