
namespace Liberty.Game.Content;

public static partial class Globals
{
    public const float DIRECTIVE_EVENT_DELAY = 10.0f;

    public static uint FindDirectiveObject(NpcDirectives? npc, string name)
    {
        SystemInfo? system = npc!.get_system();
        if (system == null)
        {
            return 0;
        }
        return system.find_object_id(name, npc.get_controller());
    }

    public static bool IsNamedObjectMissing(NpcDirectives? npc, string name, ref uint @object)
    {
        if (name.Length == 0)
        {
            return false;
        }
        @object = FindDirectiveObject(npc, name);
        return IsNullID(@object);
    }

    public static void DelayShipEvents(NpcDirectives? npc)
    {
        if (npc!.is_npc_ship())
        {
            NpcShip ship = (NpcShip)npc;
            if (!ship.is_space_pop() && !ship.is_quiet())
            {
                ContentModule.Current.npc_ship_events.delay(ship, DIRECTIVE_EVENT_DELAY);
            }
        }
    }

    public static void SetDefaultPriority(Pub.AI.BaseOp op, NpcDirectives? npc)
    {
        if (op.fireWeapons == 0)
        {
            op.fireWeapons = (int)npc!.get_priority();
        }
    }
}
