
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class GotoGuideDef : MetaBehaviorDef
{
    public int priority;
    public List<GuideWaypoint> waypoints = new();
    public Vector offset;
    public Vector destination;
    public float radius;
    public string target { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public bool lead;
}

public partial class DockGuideDef : GotoGuideDef
{
    public uint dock_target;
}

public partial class NothingBehavior : RouteBehavior
{
    public override void directive_event()
    {
        apply();
    }

    public NpcDirective? directive;

    protected NothingBehavior(NothingBehavior other) : base(other)
    {
        directive = other.directive;
    }

    public new NothingBehavior Clone()
    {
        return new NothingBehavior(this);
    }
}

public partial class WanderBehavior : RouteBehavior
{
    public override void reset()
    {
        state = 0;
    }

    public override void directive_event()
    {
        apply();
    }

    public int state;
    public NpcDirective? directive;
    public uint[]? zone;
    public float radius;
    public float max_radius;
    public float height;

    protected WanderBehavior(WanderBehavior other) : base(other)
    {
        state = other.state;
        directive = other.directive;
        zone = other.zone;
        radius = other.radius;
        max_radius = other.max_radius;
        height = other.height;
    }

    public new WanderBehavior Clone()
    {
        return new WanderBehavior(this);
    }
}

public partial class PathTask : BehaviorTask
{
    public PathTask(MetaBehaviorParams? @params) : base(@params.owner)
    {
        path = @params.route.patrol.path;
        direction = @params.route.patrol.path_direction;
        index = @params.route.patrol.path_start;
        end = @params.route.patrol.path_end;
        state = 1;
    }

    public void turn(int end)
    {
        this.end = end;
        state = 1;
        if (!path.loop)
        {
            direction = -direction;
        }
    }

    public SystemPatrolPath? path;
    public int direction;
    public int index;
    public int end;
    public int state;

    protected PathTask(PathTask other) : base(other.owner)
    {
        path = other.path;
        direction = other.direction;
        index = other.index;
        end = other.end;
        state = other.state;
    }

    public new PathTask Clone()
    {
        return new PathTask(this);
    }
}

public partial class ScanTask : BehaviorTask
{
    public ScanTask(NpcShip? owner) : base(owner)
    {
        state = 0;
        scan_range = -1;
        cargo_count = -1;
        target = 0;
        scanner = 0;
        good = 0;
        cargo = null;
        elapsed = 0.0f;
        timer = -1.0f;
        enabled = true;
        announce = true;
        set_owner_Own(owner);
    }

    public void release_target()
    {
        if (target != 0)
        {
            NpcDirectives? ship = owner.get_system().find_ship(target);
            if (ship != null)
            {
                ship.being_scanned = false;
            }
            target = 0;
        }
    }

    public void send_scan_event(int kind, uint other)
    {
        GcsScanEvent @event = new GcsScanEvent(owner.get_system(), kind, owner.get_id(), target, other);
        scanner = owner.get_id();
        ContentModule.Current.gcs_manager.handle(@event);
    }

    public DirectiveList directives = new();
    public int state;
    public int scan_range;
    public int cargo_count;
    public uint target;
    public uint scanner;
    public uint good;
    public EquipDesc? cargo;
    public VectorSet<uint> @checked = new();
    public VectorSet<uint> loot = new();
    public float elapsed;
    public float scan_chance;
    public float timer;
    public bool enabled;
    public bool announce;

    public new ScanTask Clone()
    {
        return new ScanTask(this);
    }
}

public partial class PatrolBehavior : RouteBehavior
{
    public override void directive_event()
    {
        apply();
    }

    public bool scan_active()
    {
        return scan_enabled ? active : false;
    }

    public bool active;
    public bool scan_enabled;
    public int state;
    public PathTask? path;
    public ScanTask? scan;

    public new PatrolBehavior Clone()
    {
        return new PatrolBehavior(this);
    }
}

public partial class GotoGuideBehavior : GuideBehavior
{
    public override void directive_event()
    {
    }

    public GuideWaypoint current_waypoint()
    {
        return waypoints.Count == 0 ? new GuideWaypoint() : waypoints[0].Clone();
    }

    public bool target_in_group()
    {
        SystemInfo? system = owner.get_system();
        if (system == null)
        {
            return false;
        }
        NpcDirectives? ship = system.find_ship(target);
        return ship != null && ship.leader == owner.leader;
    }

    public void set_state(int state)
    {
        if (state == this.state)
        {
            return;
        }
        last_state = this.state;
        this.state = state;
        changed = true;
    }

    public Vector offset;
    public Vector destination;
    public float radius;
    public string target_name { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public uint target;
    public bool lead;
    public NpcDirective? directive;
    public int state;
    public int last_state;
    public int priority;
    public List<GuideWaypoint> waypoints = new();
    public Vector lane_entry;
    public float get_going_timer;
    public int get_going_calls;
    public List<uint> attackers = new();
    public bool changed;
    public bool node_end_called;

    protected GotoGuideBehavior(GotoGuideBehavior other) : base(other)
    {
        offset = other.offset;
        destination = other.destination;
        radius = other.radius;
        target_name = other.target_name;
        target = other.target;
        lead = other.lead;
        directive = other.directive;
        state = other.state;
        last_state = other.last_state;
        priority = other.priority;
        waypoints = other.waypoints.ConvertAll(waypoint => waypoint.Clone());
        lane_entry = other.lane_entry;
        get_going_timer = other.get_going_timer;
        get_going_calls = other.get_going_calls;
        attackers = new List<uint>(other.attackers);
        changed = other.changed;
        node_end_called = other.node_end_called;
    }

    public GotoGuideBehavior Clone()
    {
        return new GotoGuideBehavior(this);
    }
}

public partial class DockGuideBehavior : GotoGuideBehavior
{
    public void set_dock_state(int state)
    {
        if (this.state != state)
        {
            last_state = this.state;
            this.state = state;
            dock_changed = true;
        }
    }

    public uint dock_target;
    public bool dock_changed;
    public bool docked;

    public new DockGuideBehavior Clone()
    {
        return new DockGuideBehavior(this);
    }
}

public static partial class Globals
{
    public const float MAX_TRADE_DISTANCE = 10000.0f;
    public const float MAX_TRADE_DISTANCE_SQUARED = 100000000.0f;
    public const float APPROACH_MARGIN = 3000.0f;
}
