global using static Liberty.Game.Content.SpaceClasses_h;

namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class SpawnObstacle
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
    public bool nearby;
    public uint zone_kind;
    public uint controller;
    public ObjDistance? @object;
    public Transform transform = Transform.Identity;
    public Vector velocity;
    public List<SpawnObstacle> obstacles = new();
}

public static partial class NpcShipQueue
{
    public static uint? NextQueue(uint? queue)
    {
        foreach (uint @object in ContentModule.Current.queued_npc_ships.Keys)
        {
            if (queue == null || @object > queue)
            {
                return @object;
            }
        }
        return null;
    }
}

public partial class NpcShipEvent
{
    public NpcShip? npc;
    public int report_line;
    public uint timer;
    public uint @object;
    public Pub.AI.ContentCallback.LeadProgressType lead;
    public Pub.AI.ContentCallback.TetherStatusType tether;
    public float distance;
    public Vector position;
    public int kind;
}

public partial class NpcShipEvents : List<NpcShipEvent>
{
    public Pub.AI.ContentCallback.LeadProgressType last_lead;
    public Pub.AI.ContentCallback.TetherStatusType last_tether;
}

public partial class DockReservation
{
    public DockReservation(uint system, uint ship, uint target, int index, bool scripted)
    {
        time = Globals.GetGameTime();
        this.system = system;
        this.ship = ship;
        this.index = index;
        this.target = target;
        at_point = false;
        this.scripted = scripted;
    }

    public DockReservation(NpcDirectives? npc, uint target, int index)
    {
        time = Globals.GetGameTime();
        scripted = false;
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
    public bool scripted;

    public DockReservation Clone()
    {
        DockReservation copy = (DockReservation)MemberwiseClone();
        return copy;
    }
}

public partial class DockActivation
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

public partial class LockedGate
{
    public LockedGate(uint gate, VectorSet<uint> clients)
    {
        this.gate = gate;
        this.clients.Clear();
        this.clients.AddRange(clients);
    }

    public bool is_locked(uint client)
    {
        return clients.Contains(ALL_OBJECTS) || clients.Contains(client);
    }

    public uint gate;
    public VectorSet<uint> clients = new();
}

public static partial class Globals
{
    public const float WANDER_CLEARANCE = 150.0f;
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

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, LinkedList<NpcShipInfo>> queued_npc_ships = new();
    internal readonly NpcShipEvents npc_ship_events = new();
    internal readonly VectorSet<uint> npc_locked_gates = new();
    internal readonly List<LockedGate> locked_gates = new();
    internal readonly List<DockActivation> dock_activations = new();
    internal readonly List<DockActivation> pending_dock_activations = new();
}
