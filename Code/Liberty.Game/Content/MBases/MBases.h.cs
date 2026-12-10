
namespace Liberty.Game.Content;

public static partial class Globals
{
    public static bool AreMissionOffersOn()
    {
        return Pub.SinglePlayer() ? g_mission_offers_sp : g_mission_offers_mp;
    }
}
