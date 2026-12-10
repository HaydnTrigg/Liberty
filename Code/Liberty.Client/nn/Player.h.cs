global using static Liberty.Client.Player_h;

namespace Liberty.Client;

public partial class PlayerWaypoint : IClone<PlayerWaypoint>
{
    public Vector pos;
    public uint system;
    public uint @object;
    public int number;

    public PlayerWaypoint Clone()
    {
        PlayerWaypoint copy = new PlayerWaypoint();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(PlayerWaypoint other)
    {
        pos = other.pos;
        system = other.system;
        @object = other.@object;
        number = other.number;
    }
}

public partial class MissionObjective
{
    public FmtStr text = new();
    public uint state;

    protected virtual void Destruct()
    {
        text.Delete();
    }

    public void Delete() => Destruct();
}

public partial class MissionObjectives
{
    public StdVector<MissionObjective> objectives = new();
    public FmtStr title = new();
    public FmtStr text = new();
    public byte missionType;

    protected virtual void Destruct()
    {
        text.Delete();
        title.Delete();
        for (int i = 0; i < objectives.size(); i++)
        {
            objectives[i].Delete();
        }
    }

    public void Delete() => Destruct();
}

public static partial class Globals
{
    public static uint clientID = 0;
    public static uint playerShip = 0;
    public static ushort[] playerName = new ushort[24];
    public static uint groupMissionOffer = 0;
    public static uint groupMissionLeader = 0;
    public static ScriptSequence? groupMissionSequence;
    public const int PLAYER_MAX_WAYPOINTS = 99;
    public const uint OBJECTIVE_STATE = 0x0F;
    public const uint OBJECTIVE_DONE = 3;
    public const uint OBJECTIVE_HIDDEN = 9;
    public const uint OBJECTIVE_STEP = 10;
    public const uint OBJECTIVE_QUEUE = 0x10;
    public const uint OBJECTIVE_LOG = 0x20;
    public const uint OBJECTIVE_RESET = 0x80;
    public static StdMap<uint, MissionObjectives> missionObjectives = new(() => new MissionObjectives());
}

public static partial class Player_h
{
    public const int VISITED_SEEN = 0x01;
    public const int VISITED_INFO = 0x02;
    public const int VISITED_COMMODITIES = 0x04;
    public const int VISITED_EQUIPMENT = 0x08;
    public const int VISITED_SHIPS = 0x10;
    public const int VISITED_FACTION = 0x40;
    public const int VISITED_NEVER = 0x80;
}
