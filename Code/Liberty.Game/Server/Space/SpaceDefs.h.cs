global using static Liberty.Game.Server.SpaceDefs_h;

namespace Liberty.Game.Server;

public static partial class Globals
{
    public const uint EQUIP_LIGHT = 0x00000001;
    public const uint EQUIP_ATTACHED_FX = 0x00000002;
    public const uint EQUIP_MINE_DROPPER = 0x00000020;
    public const uint EQUIP_COUNTERMEASURE_DROPPER = 0x00000040;
    public const uint EQUIP_GUN = 0x00000080;
    public const uint EQUIP_SHIELD = 0x00000100;
    public const uint EQUIP_THRUSTER = 0x00000400;
    public const uint EQUIP_CARGO_POD = 0x00000800;
    public const uint EQUIP_CLOAK = 0x00001000;
    public const uint EQUIP_CARGO = 0x00010000;
    public const uint EQUIP_ENGINE = 0x00020000;
    public const uint EQUIP_POWER = 0x00040000;
    public const uint EQUIP_SCANNER = 0x00080000;
    public const uint EQUIP_TRACTOR = 0x00100000;
    public const uint EQUIP_REPAIR_DROID = 0x00200000;
    public const uint EQUIP_ARMOR = 0x01000000;

    public const uint EQUIP_ATTACHED = 0x00001FE0;
    public const uint EQUIP_ATTACHED_NO_SHIELD = 0x00001EE0;
    public const uint EQUIP_GROUP_CONTENTS = 0x00001FE3;

    public const int BEHAVIOR_MSG_DAMAGE = 0;
    public const int BEHAVIOR_MSG_MUNITION_HIT = 1;
    public const int BEHAVIOR_MSG_MANEUVER = 2;
    public const int BEHAVIOR_MSG_OBJECT_GONE = 3;
    public const int BEHAVIOR_MSG_TRADELANE = 4;
    public const int BEHAVIOR_MSG_DOCK = 5;
    public const int BEHAVIOR_MSG_MISSILE = 6;
    public const int BEHAVIOR_MSG_DYING = 7;

    public const uint LOOT_JETTISONED = 1;
    public const uint LOOT_DROPPED = 2;
    public const uint LOOT_SPAWNED = 3;
    public const uint LOOT_CONTENT = 4;

    public const uint INVULNERABLE_LAUNCH = 1;
    public const uint INVULNERABLE_DOCKING = 2;
    public const uint INVULNERABLE_OTHER = 5;

    public static float RandomFraction()
    {
        return CRuntime.rand() * (1.0f / 32768.0f);
    }

    public static StarSystem? FindObjectSystem(uint id)
    {
        GameObject? @object = null;
        StarSystem? system = null;
        FindObject(id, ref @object, ref system);

        return system;
    }
}

public static partial class SpaceDefs_h
{
    public const uint REQUEST_DOCK = 0;
    public const uint REQUEST_FORMATION = 1;
    public const uint REQUEST_LANE = 2;
}
