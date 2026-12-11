global using static Liberty.Game.Content.PlayerClasses_h;

namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class MPlayerStats
{
    public MPlayerStats()
    {
        total_time_played = 0;
    }

    public void visit_base(uint @base)
    {
        bases_visited.AddUnique(@base);
    }

    public void visit_hole(uint hole)
    {
        holes_visited.AddUnique(hole);
    }

    public SortedDictionary<uint, int> ship_types_killed = new();
    public SortedDictionary<byte, int> rm_completed = new();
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

[global::System.Flags]
public enum PlayerFlags : uint
{
    None = 0,
    NoHostileFormations = 1,
    NoOtherFormations = 2,
    ClampAttitudes = 4,
    NoTradeLaneAttacks = 8,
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

    public VisitedNpc? find_meeting(uint @base, uint npc)
    {
        return vnpcs.Find(meeting => meeting.first == @base && meeting.second == npc);
    }

    public uint client;
    public PlayerShip? ship;
    public uint location;
    public SystemInfo? system;
    public BaseInfo? @base;
    public bool can_dock;
    public List<uint> dock_exceptions = new();
    public bool can_tl;
    public List<TradeLaneException> tl_exceptions = new();
    public MPlayerStats stats = new();
    public PlayerFlags flags;
    public float flags_timer;
    public uint mission;
    public int story_state;
    public int next_offer;
    public int maneuver;
    public int maneuver_target;
    public List<VisitedNpc> vnpcs = new();
    public List<PlayerKnowledge> known = new();
}

public partial class PlayerThreat
{
    public PlayerThreat(ObjDistance? npc)
    {
        this.npc = npc;
        unseen = 0.0f;
    }

    public ObjDistance? npc;
    public float unseen;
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
    public List<PlayerThreat> near_threats = new();
    public int threat_count;
}

public static partial class PlayerClasses_h
{
    public const int MISSION_RUNNING = 1;
    public const int MISSION_SUCCEEDED = 2;
    public const int MISSION_FAILED = 3;
    public const int MISSION_ABORTED = 4;
}

public record struct TradeLaneException(uint first_ring, uint last_ring);

public record struct PlayerKnowledge(uint id, uint count);
