global using static Liberty.Game.Common.ObjectType_h;

namespace Liberty.Game.Common;

public static partial class ObjectType_h
{
    public const uint OBJ_NONE = 0x00000000;
    public const uint OBJ_MOON = 0x00000001;
    public const uint OBJ_PLANET = 0x00000002;
    public const uint OBJ_SUN = 0x00000004;
    public const uint OBJ_BLACKHOLE = 0x00000008;
    public const uint OBJ_SATELLITE = 0x00000010;
    public const uint OBJ_DOCKING_RING = 0x00000020;
    public const uint OBJ_JUMP_GATE = 0x00000040;
    public const uint OBJ_TRADELANE_RING = 0x00000080;
    public const uint OBJ_STATION = 0x00000100;
    public const uint OBJ_WAYPOINT = 0x00000200;
    public const uint OBJ_AIRLOCK_GATE = 0x00000400;
    public const uint OBJ_JUMP_HOLE = 0x00000800;
    public const uint OBJ_WEAPONS_PLATFORM = 0x00001000;
    public const uint OBJ_DESTROYABLE_DEPOT = 0x00002000;
    public const uint OBJ_NON_TARGETABLE = 0x00004000;
    public const uint OBJ_MISSION_SATELLITE = 0x00008000;
    public const uint OBJ_FIGHTER = 0x00010000;
    public const uint OBJ_FREIGHTER = 0x00020000;
    public const uint OBJ_GUNBOAT = 0x00040000;
    public const uint OBJ_CRUISER = 0x00080000;
    public const uint OBJ_TRANSPORT = 0x00100000;
    public const uint OBJ_CAPITAL = 0x00200000;
    public const uint OBJ_MINING = 0x00400000;
    public const uint OBJ_GUIDED = 0x01000000;
    public const uint OBJ_BULLET = 0x02000000;
    public const uint OBJ_MINE = 0x04000000;
    public const uint OBJ_COUNTERMEASURE = 0x08000000;
    public const uint OBJ_LOOT = 0x10000000;
    public const uint OBJ_ASTEROID = 0x20000000;
    public const uint OBJ_DYNAMIC_ASTEROID = 0x40000000;
    public const uint OBJ_DEBRIS = 0x80000000;
    public const uint OBJ_GATES = OBJ_JUMP_GATE | OBJ_AIRLOCK_GATE | OBJ_JUMP_HOLE;
    public const uint OBJ_SOLARS = 0x0000FDFF;
    public const uint OBJ_SHIPS = 0x007F0000;
    public const uint OBJ_ASTEROIDS = 0x60000000;
    public const uint OBJ_ALL = 0xFFFFFFFF;
}
