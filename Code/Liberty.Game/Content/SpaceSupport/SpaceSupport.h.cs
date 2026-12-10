
namespace Liberty.Game.Content;

public static partial class Globals
{
    public const uint DOCK_OBJECT_TYPES = 6295008;
    public const uint LAUNCH_HAIL_TYPES = 2097408;
    public const int LAUNCH_HAIL_DELAY = 30;
    public const uint ANY_PHANTOM = 0;

    public static void LeaveLeader(NpcDirectives? ship)
    {
        if (ship != null && ship.leader != -1)
        {
            CancelLeaderDock(ship, ship.leader);
            ship.set_leader(-1, 0, null);
        }
    }
}
