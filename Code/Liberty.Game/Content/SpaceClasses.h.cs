global using static Liberty.Game.Content.SpaceClasses_h;

namespace Liberty.Game.Content;

public partial class SpawnObstacle : IClone<SpawnObstacle>
{
    public SpawnObstacle()
    {
    }

    public SpawnObstacle(in Vector position, float radius)
    {
        this.position = position;
        this.radius = radius;
    }

    public Vector position;
    public float radius;

    public SpawnObstacle Clone()
    {
        SpawnObstacle copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(SpawnObstacle other)
    {
        position = other.position;
        radius = other.radius;
    }
}

public partial class SpawnLocation
{
    public bool flag;
    public uint zone_kind;
    public uint controller;
    public ObjDistance? @object;
    public Transform transform = Transform.Identity;
    public Vector velocity;
    public StdVector<SpawnObstacle> obstacles = new(() => new SpawnObstacle());
}

public partial struct NpcShipQueue
{
    public static StdMap<uint, StdList<NpcShipInfo>> ships = new(() => new StdList<NpcShipInfo>());
}

public partial class NpcShipEvent : IClone<NpcShipEvent>
{
    public NpcShip? npc;
    public int report_line;
    public uint timer;
    public uint @object;
    public Pub.AI.ContentCallback.LeadProgressType lead;
    public Pub.AI.ContentCallback.FollowStatusType follow;
    public Pub.AI.ContentCallback.TetherStatusType tether;
    public float distance;
    public Vector position;
    public int kind;

    public NpcShipEvent Clone()
    {
        NpcShipEvent copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(NpcShipEvent other)
    {
        npc = other.npc;
        report_line = other.report_line;
        timer = other.timer;
        @object = other.@object;
        lead = other.lead;
        follow = other.follow;
        tether = other.tether;
        distance = other.distance;
        position = other.position;
        kind = other.kind;
    }
}

public partial class NpcShipEvents : StdList<NpcShipEvent>
{
    public Pub.AI.ContentCallback.LeadProgressType last_lead;
    public Pub.AI.ContentCallback.FollowStatusType last_follow;
    public Pub.AI.ContentCallback.TetherStatusType last_tether;
    public static NpcShipEvents instance = new();
}

public partial class DockReservation : IClone<DockReservation>
{
    public DockReservation(uint system, uint ship, uint target, int index, bool unknown20)
    {
        time = Globals.GetGameTime();
        this.system = system;
        this.ship = ship;
        this.index = index;
        this.target = target;
        at_point = false;
        this.unknown20 = unknown20;
    }

    public DockReservation(NpcDirectives? npc, uint target, int index)
    {
        time = Globals.GetGameTime();
        unknown20 = false;
        system = npc!.get_system()!.get_id();
        ship = npc.id;
        this.index = index;
        this.target = target;
        at_point = false;
    }

    public uint system;
    public uint ship;
    public uint target;
    public int index;
    public bool at_point;
    public double time;
    public bool unknown20;

    public DockReservation Clone()
    {
        DockReservation copy = (DockReservation)MemberwiseClone();
        return copy;
    }

    public void CopyFrom(DockReservation other)
    {
        system = other.system;
        ship = other.ship;
        target = other.target;
        index = other.index;
        at_point = other.at_point;
        time = other.time;
        unknown20 = other.unknown20;
    }
}

public partial class DockActivation : IClone<DockActivation>
{
    public uint @object;
    public int index;
    public bool active;

    public DockActivation Clone()
    {
        DockActivation copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(DockActivation other)
    {
        @object = other.@object;
        index = other.index;
        active = other.active;
    }
}

public partial class LockedGate : IClone<LockedGate>
{
    public LockedGate(uint gate, VectorSet<uint> clients)
    {
        this.gate = gate;
        this.clients.CopyFrom(clients);
    }

    public bool is_locked(uint client)
    {
        return clients.contains(ALL_OBJECTS) || clients.contains(client);
    }

    public uint gate;
    public VectorSet<uint> clients = new();

    public LockedGate Clone()
    {
        return new LockedGate(gate, clients);
    }

    public void CopyFrom(LockedGate other)
    {
        gate = other.gate;
        clients.CopyFrom(other.clients);
    }
}

public partial struct DockState
{
    public static VectorSet<uint> npc_locked_gates = new();
    public static StdVector<LockedGate> locked_gates = new();
    public static StdVector<DockActivation> activations = new(() => new DockActivation());
    public static StdVector<DockActivation> pending_activations = new(() => new DockActivation());
}

public static partial class Globals
{
    public static float g_wander_clearance = 150.0f;
}

public static partial class SpaceClasses_h
{
    public const int MB_NONE = 0;
    public const int MB_NOTHING = 1;
    public const int MB_TRADE = 2;
    public const int MB_PATROL_PATH = 3;
    public const int MB_WANDER = 4;
    public const int MB_GOTO_GUIDE = 5;
    public const int MB_DOCK_GUIDE = 6;
    public const int MB_PATROL_GUIDE = 7;
}
