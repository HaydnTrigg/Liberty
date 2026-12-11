global using static Liberty.Game.Server.SpaceDefs_h;

namespace Liberty.Game.Server;

public static partial class Globals
{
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
        return GameRandom.NextSingle();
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
