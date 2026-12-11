
namespace Liberty.Game.Content;

public static partial class Globals
{
    public const ObjectType DOCK_OBJECT_TYPES = OBJ_DOCKING_RING | OBJ_JUMP_GATE | OBJ_TRADELANE_RING | OBJ_STATION | OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE | OBJ_CAPITAL | OBJ_MINING;
    public const ObjectType LAUNCH_HAIL_TYPES = OBJ_STATION | OBJ_CAPITAL;
    public const int LAUNCH_HAIL_DELAY = 30;
    public const object? ANY_PHANTOM = null;

    public static void LeaveLeader(NpcDirectives? ship)
    {
        if (ship != null && ship.leader != -1)
        {
            CancelLeaderDock(ship, ship.leader);
            ship.set_leader(-1, 0, null);
        }
    }
}
