global using static Liberty.Game.Content.PlayerClasses_h;

namespace Liberty.Game.Content;

public partial class MPlayerStats
{
    public MPlayerStats()
    {
        total_cash_earned = 0;
        total_time_played = 0;
    }

    public void visit_base(uint @base)
    {
        bases_visited.insert(@base);
    }

    public void visit_hole(uint hole)
    {
        holes_visited.insert(hole);
    }

    public StdMap<uint, int> ship_types_killed = new();
    public StdMap<byte, int> rm_completed = new();
    public StdMap<byte, int> rm_aborted = new();
    public StdMap<byte, int> rm_failed = new();
    public float total_cash_earned;
    public float total_time_played;
    public VectorSet<uint> systems_visited = new();
    public VectorSet<uint> bases_visited = new();
    public VectorSet<uint> holes_visited = new();
}

public partial class VisitedNpc : IdPair
{
    public VisitedNpc(uint @base, uint npc, int count = 666, int state = MISSION_RUNNING)
    {
        this.count = count;
        this.state = state;
        first = @base;
        second = npc;
    }

    public int count;
    public int state;
}

public partial class MPlayer : RepInstance, RefCounted
{
    public uint get_client()
    {
        return client;
    }

    public bool has_ship()
    {
        return ship != null;
    }

    public PlayerShip? get_ship()
    {
        return ship;
    }

    public bool knows(uint id)
    {
        return get_known(id) != 0;
    }

    public StdVector<VisitedNpc>.Iterator find_meeting(uint @base, uint npc)
    {
        StdVector<VisitedNpc>.Iterator it = vnpcs.begin();
        for (; it != vnpcs.end(); ++it)
        {
            if (it.Value.first == @base && it.Value.second == npc)
            {
                break;
            }
        }
        return it;
    }

    public uint client;
    public PlayerShip? ship;
    public uint location;
    public SystemInfo? system;
    public BaseInfo? @base;
    public bool ship_destroyed;
    public bool can_dock;
    public StdVector<uint> dock_exceptions = new();
    public bool can_tl;
    public StdVector<StdPair<uint, uint>> tl_exceptions = new();
    public MPlayerStats stats = new();
    public uint flags;
    public float flags_timer;
    public uint mission;
    public int story_state;
    public int next_offer;
    public int maneuver;
    public int maneuver_target;
    public StdVector<VisitedNpc> vnpcs = new();
    public StdVector<StdPair<uint, uint>> known = new();
}

public partial class PlayerThreat : IClone<PlayerThreat>
{
    public PlayerThreat(ObjDistance? npc, float time)
    {
        this.npc = npc;
        this.time = time;
        unseen = 0.0f;
    }

    public ObjDistance? npc;
    public float time;
    public float unseen;

    public PlayerThreat Clone()
    {
        PlayerThreat copy = new(npc, time);
        copy.unseen = unseen;
        return copy;
    }

    public void CopyFrom(PlayerThreat other)
    {
        npc = other.npc;
        time = other.time;
        unseen = other.unseen;
    }
}

public partial class PlayerShipInfo : NpcDirectivesInfo
{
    public PlayerShipInfo()
    {
        ship = 0;
    }

    public uint ship;
}

public partial class PlayerShip : NpcDirectives
{
    public uint target;
    public double peace_time;
    public StdList<PlayerThreat> near_threats = new();
    public int threat_count;
}

public static partial class PlayerClasses_h
{
    public const int MISSION_RUNNING = 1;
    public const int MISSION_SUCCEEDED = 2;
    public const int MISSION_FAILED = 3;
    public const int MISSION_ABORTED = 4;
}
