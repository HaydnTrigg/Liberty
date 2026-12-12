using Liberty.Game.Content.Bases;
using Liberty.Game.Content.MetaBehaviors;

namespace Liberty.Game.Content.Comms;

public static class NpcRoutes
{
    public static void GetRoute(NpcShip? npc, ref uint home, ref uint destination)
    {
        BaseInfo? homeBase = null;
        BaseInfo? destinationBase = null;
        npc.GetBehavior().GetRoute(ref home, ref destination, ref homeBase, ref destinationBase);
    }

    public static int GetWaypointsLeft(NpcShip? npc)
    {
        return ((RouteBehavior)npc.GetBehavior()).GetWaypointsLeft();
    }
}
