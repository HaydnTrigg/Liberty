global using static Liberty.Game.Content.NpcClasses_h;

namespace Liberty.Game.Content;

public partial class SystemConnection
{
    public uint @object;
    public uint type;
    public Vector position;
    public uint system;
    public uint destination;
}

public abstract partial class NpcDirective : RefCounted
{
    public abstract bool execute(NpcDirectives? npc);

    public virtual void read(INI_Reader ini)
    {
    }

    public abstract int get_type();

    public void set_name(INI_Reader ini)
    {
        name = ini.get_line_ptr();
    }

    public string name { get; set => field = Text.Fit(value ?? "", 255); } = "";

    public RefCounted_State RefCounted_state { get; } = new();

    public void CopyFrom(NpcDirective other)
    {
        RefCounted_state.refCount = other.RefCounted_state.refCount;
        name = other.name;
    }
}

public partial class NpcDockDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_DOCK;
    }

    public Pub.AI.DirectiveDockOp op = new();
    public string pace_name { get; set => field = Text.Fit(value ?? "", 47); } = "";
}

public abstract partial class NpcGotoDirective : NpcDirective
{
    public Pub.AI.DirectiveGotoOp op = new();
    public int target = 0;
}

public partial class NpcDelayDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_DELAY;
    }

    public Pub.AI.DirectiveDelayOp op = new();
}

public partial class DirectiveList : StdList<NpcDirective?>
{
    public DirectiveList()
    {
    }

    protected virtual void Destruct()
    {
        release_all();
    }

    public void Delete() => Destruct();

    public void release_all()
    {
        for (StdList<NpcDirective?>.Iterator it = begin(); it != end(); ++it)
        {
            ((IRefCounted)it.Value!).Release();
        }
        clear();
    }

    public void add(NpcDirective? directive)
    {
        push_back(directive);
        ((IRefCounted)directive!).AddRef();
    }

    public void add_front(NpcDirective? directive)
    {
        push_front(directive);
        ((IRefCounted)directive!).AddRef();
    }

    public StdList<NpcDirective?>.Iterator release(StdList<NpcDirective?>.Iterator it)
    {
        if (it.Value != null)
        {
            ((IRefCounted)it.Value).Release();
        }
        return erase(it);
    }

    public new DirectiveList Clone()
    {
        DirectiveList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(DirectiveList other)
    {
        release_all();
        base.CopyFrom(other);
        for (StdList<NpcDirective?>.Iterator it = begin(); it != end(); ++it)
        {
            ((IRefCounted)it.Value!).AddRef();
        }
    }
}

public partial class RepInstance : RefCounted
{
    public int rep;

    public RefCounted_State RefCounted_state { get; } = new();
}

public partial class NpcObjectInfo
{
    public global::Liberty.Game.Runtime.ComPtr<RepInstance> rep = new();
    public BaseInfo? @base;
    public string nickname { get; set => field = Text.Fit(value, 47); } = "";
    public SystemInfo? system;
    public int hit_points;
}

public partial class ObjDistance
{
    public partial class Attacker
    {
        public Attacker()
        {
            clear();
        }

        public void clear()
        {
            ship = 0;
            anger = 0;
            first_time = 0;
            last_time = 0;
            anger_time = 0;
            warned = false;
            hostile = false;
        }

        public uint ship;
        public float anger;
        public float first_time;
        public float last_time;
        public float anger_time;
        public bool warned;
        public bool hostile;
    }

    public partial class Comm : IClone<Comm>
    {
        public uint id;
        public uint voice;
        public uint receiver;
        public float unknown0C;

        public Comm Clone()
        {
            Comm copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Comm other)
        {
            id = other.id;
            voice = other.voice;
            receiver = other.receiver;
            unknown0C = other.unknown0C;
        }
    }

    public uint get_id()
    {
        return id;
    }

    public string get_nickname()
    {
        return nickname;
    }

    public uint id;
    public RepInstance? rep;
    public BaseInfo? @base;
    public SystemInfo? system;
    public ObjDistance.Attacker[] attackers = Arrays.New<ObjDistance.Attacker>(8);
    public string nickname = "";
    public StdVector<ObjDistance.Comm> comms = new(() => new ObjDistance.Comm());
}

public partial class NpcPersonalityInfo : NpcObjectInfo, CommReferrable
{
    public NpcPersonalityInfo()
    {
        CommReferrable.Construct(this);
        state_graph = -1;
        has_personality = false;
        rep_group = unchecked((uint)-1);
    }

    public int state_graph;
    public Pub.AI.Personality personality = new();
    public bool has_personality;
    public uint rep_group;

    public CommReferrable_State CommReferrable_state { get; } = new();
}

public partial class NpcPersonality : ObjDistance, CommReferrable, Pub.AI.ContentCallback
{
    public bool in_combat;
    public int state_graph;
    public Pub.AI.Personality personality = new();
    public bool has_personality;

    public CommReferrable_State CommReferrable_state { get; } = new();
}

public partial class NpcDirectivesInfo : NpcObjectInfo
{
    public NpcDirectivesInfo()
    {
        formation = null;
        formation_position = unchecked((uint)-1);
        leader = -1;
        controller = 0;
        priority = (Pub.AI.DirectivePriority)0;
        ship_arch = 0;
    }

    public StdVector<uint> get_members()
    {
        return members;
    }

    public Formation? get_formation()
    {
        return formation;
    }

    public uint get_formation_position()
    {
        return formation_position;
    }

    public int get_leader_id()
    {
        return leader;
    }

    public uint get_controller()
    {
        return controller;
    }

    public Pub.AI.DirectivePriority get_priority()
    {
        return priority;
    }

    public uint get_ship_arch()
    {
        return ship_arch;
    }

    public StdVector<uint>.Iterator find_member(uint id)
    {
        return members.find(id);
    }

    public Formation? formation;
    public uint formation_position;
    public int leader;
    public VectorSet<uint> members = new();
    public DirectiveList directives = new();
    public uint controller;
    public Pub.AI.DirectivePriority priority;
    public uint ship_arch;

    protected override void Destruct()
    {
        directives.Delete();
        base.Destruct();
    }
}

public partial class NpcDirectives : ObjDistance, Pub.AI.DirectiveCallback
{
    public virtual bool is_npc_ship()
    {
        return false;
    }

    public virtual bool is_in_combat()
    {
        return in_combat;
    }

    public StdVector<uint>.Iterator find_member(uint id)
    {
        return Std.find(members.begin(), members.end(), id);
    }

    public void reset_directives()
    {
        directives.release_all();
        current_it = directives.end();
    }

    public DirectiveList get_directives()
    {
        return directives.Clone();
    }

    public uint get_controller()
    {
        return controller;
    }

    public int get_formation_position()
    {
        return (int)formation_position;
    }

    public int get_leader_id()
    {
        return leader;
    }

    public bool in_combat;
    public bool being_scanned;
    public uint lane_entry_ring;
    public uint lane_end_ring;
    public StdVector<uint> members = new();
    public uint ship_arch;
    public StdVector<StdPair<uint, float>> threats = new();
    public uint formation_position;
    public Formation? formation;
    public int leader;
    public DirectiveList directives = new();
    public StdList<NpcDirective?>.Iterator current_it = new();
    public Pub.AI.DirectivePriority priority;
    public global::Liberty.Game.Runtime.ComPtr<NpcDirective> current = new();
    public uint controller;

    protected override void Destruct()
    {
        current.Dispose();
        directives.Delete();
        base.Destruct();
    }
}

public partial class SpaceNpc
{
    public uint affiliation;
    public int individual_name;
    public ID_String npc_ship_arch = new();
    public ID_String unknown0C = new();
    public Costume costume = new();
    public uint voice;
    public ID_String nickname = new();

    public void CopyFrom(SpaceNpc other)
    {
        affiliation = other.affiliation;
        individual_name = other.individual_name;
        npc_ship_arch = other.npc_ship_arch;
        unknown0C = other.unknown0C;
        costume = other.costume;
        voice = other.voice;
        nickname = other.nickname;
    }
}

public partial struct NpcNameInfo
{
    public uint rank;
    public uint first_name;
    public uint last_name;
    public int kind;
    public uint number;
    public bool unknown14;
    public int level;
    public uint ship_arch;
}

public partial class NpcRepInfo : IClone<NpcRepInfo>
{
    public NpcRepInfo()
    {
        gender = 0;
        affiliation = unchecked((uint)-1);
    }

    public FmtStr name = new();
    public FmtStr call_sign = new();
    public int gender;
    public uint affiliation;

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public NpcRepInfo Clone()
    {
        NpcRepInfo copy = new();
        copy.name = name.Clone();
        copy.call_sign = call_sign.Clone();
        copy.gender = gender;
        copy.affiliation = affiliation;
        return copy;
    }

    public void CopyFrom(NpcRepInfo other)
    {
        name.CopyFrom(other.name);
        call_sign.CopyFrom(other.call_sign);
        gender = other.gender;
        affiliation = other.affiliation;
    }
}

public partial class NpcRep : RepInstance
{
    public static int count = 0;
}

public partial class NpcShipArch
{
    public NpcShipArch()
    {
        ship_arch = 0;
        loadout = 0;
        state_graph = -1;
        level = 0;
    }

    public ID_String nickname = new();
    public uint ship_arch;
    public uint loadout;
    public ID_String pilot = new();
    public int state_graph;
    public VectorSet<uint> npc_class = new();
    public int level;
}

public partial class NpcCharacter
{
    public Costume costume = new();
    public uint voice;
    public int individual_name;
    public uint affiliation;
    public ID_String nickname = new();
}

public partial class CombatStateMessage
{
    public Pub.AI.ContentCallback.CSNType type;
    public uint sender;
    public uint receiver;
    public uint system;
}

public partial class MetaBehaviorInfo : RefCounted
{
    public MetaBehaviorInfo(int type, NpcShip? owner)
    {
        this.type = type;
        this.owner = owner;
    }

    public int type;
    public NpcShip? owner;

    public RefCounted_State RefCounted_state { get; } = new();
}

public partial class MetaBehaviorRoute : IClone<MetaBehaviorRoute>
{
    public MetaBehaviorRoute()
    {
        type = 0;
        ring = 0;
        ring2 = 0;
        home = 0;
    }

    public partial class Patrol
    {
        public Patrol()
        {
            path = null;
            path_end = -1;
            path_start = -1;
            path_direction = 0;
        }

        public Vector start;
        public Vector target;
        public SystemPatrolPath? path;
        public int path_end;
        public int path_start;
        public int path_direction;
    }

    public int type;
    public uint ring;
    public uint ring2;
    public uint home;
    public MetaBehaviorRoute.Patrol patrol = new();

    public MetaBehaviorRoute Clone()
    {
        MetaBehaviorRoute copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MetaBehaviorRoute other)
    {
        type = other.type;
        ring = other.ring;
        ring2 = other.ring2;
        home = other.home;
        patrol.start = other.patrol.start;
        patrol.target = other.patrol.target;
        patrol.path = other.patrol.path;
        patrol.path_end = other.patrol.path_end;
        patrol.path_start = other.patrol.path_start;
        patrol.path_direction = other.patrol.path_direction;
    }
}

public partial class MetaBehaviorParams : MetaBehaviorInfo
{
    public MetaBehaviorRoute route = new();
    public uint[]? zone;
    public uint good;
    public uint wanted_good;
    public uint home;
    public uint destination;
    public BaseInfo? home_base;
    public BaseInfo? destination_base;
}

public partial class MetaBehaviorDef : MetaBehaviorInfo
{
    public virtual void read(INI_Reader ini)
    {
    }

    public void read_section(INI_Reader ini)
    {
        line = ini.get_line_ptr();
        read(ini);
    }

    public string line { get; set => field = Text.Fit(value, 255); } = "";
}

public abstract partial class MetaBehavior : RefCounted
{
    public abstract MetaBehavior? clone();

    public abstract void apply();

    public abstract void reset();

    public abstract void directive_event(uint arg0, uint arg1);

    public virtual void handle_event(int @event, object? data)
    {
    }

    public virtual void set_owner(NpcShip? owner)
    {
        this.owner = owner;
    }

    public virtual bool is_done()
    {
        return done;
    }

    public virtual int get_type()
    {
        return type;
    }

    public virtual void scan_state_change(bool scanning)
    {
    }

    public virtual bool get_destination(ref int kind, ref Vector position, ref uint @object, ref float radius)
    {
        return false;
    }

    public virtual void get_route(ref uint home, ref uint destination, ref BaseInfo? home_base, ref BaseInfo? destination_base)
    {
        destination = 0;
        home = 0;
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref home_base))
        {
            home_base = null;
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref destination_base))
        {
            destination_base = null;
        }
    }

    public virtual void refresh()
    {
    }

    protected MetaBehavior(MetaBehavior other)
    {
        RefCounted_state.refCount = other.RefCounted_state.refCount;
        owner = other.owner;
        type = other.type;
        done = other.done;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public NpcShip? owner;
    public int type;
    public bool done;

    public RefCounted_State RefCounted_state { get; } = new();
}

public abstract partial class RouteBehavior : MetaBehavior, IClone<RouteBehavior>
{
    public RouteBehavior(MetaBehaviorParams? @params) : base(@params)
    {
        @params!.get_route(ref home, ref destination, ref home_base, ref destination_base);
    }

    public override void reset()
    {
    }

    public virtual int get_waypoints_left()
    {
        return 0;
    }

    protected RouteBehavior(RouteBehavior other) : base(other)
    {
        home = other.home;
        destination = other.destination;
        home_base = other.home_base;
        destination_base = other.destination_base;
    }

    public uint home;
    public uint destination;
    public BaseInfo? home_base;
    public BaseInfo? destination_base;

    public RouteBehavior Clone()
    {
        return (RouteBehavior)clone()!;
    }

    public void CopyFrom(RouteBehavior other)
    {
        RefCounted_state.refCount = other.RefCounted_state.refCount;
        owner = other.owner;
        type = other.type;
        done = other.done;
        home = other.home;
        destination = other.destination;
        home_base = other.home_base;
        destination_base = other.destination_base;
    }
}

public abstract partial class BehaviorTask : IClone<BehaviorTask>
{
    public BehaviorTask(NpcShip? owner)
    {
        this.owner = owner;
    }

    protected BehaviorTask(BehaviorTask other)
    {
        owner = other.owner;
    }

    public abstract BehaviorTask? clone();

    public abstract int get_kind();

    public abstract int get_status();

    public virtual int handle_event(int @event, object? data)
    {
        return get_status();
    }

    public abstract int update(DirectiveList directives);

    public virtual void set_owner(NpcShip? owner)
    {
        this.owner = owner;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public NpcShip? owner;

    public BehaviorTask Clone()
    {
        return clone()!;
    }

    public void CopyFrom(BehaviorTask other)
    {
        owner = other.owner;
    }
}

public partial class ApproachTask : BehaviorTask
{
    public ApproachTask(NpcShip? owner, in Vector position, float radius) : base(owner)
    {
        state = 0;
        this.position = position;
        this.radius = radius;
        unknown1C = 0;
    }

    protected ApproachTask(ApproachTask other) : base(other)
    {
        state = other.state;
        position = other.position;
        radius = other.radius;
        unknown1C = 0;
    }

    public override int get_kind()
    {
        return 1;
    }

    public override int get_status()
    {
        return state == 4 ? 3 : 1;
    }

    public int state;
    public Vector position;
    public float radius;
    public uint unknown1C;

    public new ApproachTask Clone()
    {
        return new ApproachTask(this);
    }

    public void CopyFrom(ApproachTask other)
    {
        base.CopyFrom(other);
        state = other.state;
        position = other.position;
        radius = other.radius;
        unknown1C = other.unknown1C;
    }
}

public partial class TradeBehavior : RouteBehavior
{
    protected override void Destruct()
    {
        task?.Delete();
        base.Destruct();
    }

    public override void reset()
    {
        state = 0;
    }

    public override void directive_event(uint arg0, uint arg1)
    {
        apply();
    }

    public override void set_owner(NpcShip? owner)
    {
        this.owner = owner;
        task!.set_owner(owner);
    }

    public virtual uint get_good()
    {
        return good;
    }

    public override int get_waypoints_left()
    {
        return (int)good;
    }

    public virtual uint get_wanted_good()
    {
        return wanted_good;
    }

    public int state;
    public BehaviorTask? task;
    public uint good;
    public uint wanted_good;

    public new TradeBehavior Clone()
    {
        return new TradeBehavior(this);
    }

    protected TradeBehavior(TradeBehavior other) : base(other)
    {
        state = other.state;
        good = other.good;
        wanted_good = other.wanted_good;
        task = other.task != null ? other.task.clone() : null;
    }

    public void CopyFrom(TradeBehavior other)
    {
        base.CopyFrom(other);
        state = other.state;
        task = other.task;
        good = other.good;
        wanted_good = other.wanted_good;
    }
}

public abstract partial class GuideBehavior : MetaBehavior
{
    public GuideBehavior(MetaBehaviorDef? def) : base(def)
    {
        line = def!.line;
    }

    protected GuideBehavior(GuideBehavior other) : base(other)
    {
        line = other.line;
    }

    public string line { get; set => field = Text.Fit(value, 255); } = "";
}

public partial class NpcShipInfo : NpcDirectivesInfo, IClone<NpcShipInfo>
{
    public bool unknown78;
    public uint loadout;
    public StdVector<StdPair<uint, uint>> cargo = new();
    public Matrix3 orientation;
    public Vector position;
    public int state_graph;
    public Costume costume = new();
    public uint voice;
    public global::Liberty.Game.Runtime.ComPtr<MetaBehaviorInfo> behavior = new();
    public ID_String pilot = new();
    public float despawn_time;
    public float despawn_timer;
    public float unknown10C;
    public int dock_index;
    public uint spawn_object;
    public StdList<uint> labels = new();
    public Pub.AI.Personality personality = new();
    public int creation_type;
    public int level;

    public NpcShipInfo Clone()
    {
        NpcShipInfo copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(NpcShipInfo other)
    {
        rep.CopyFrom(other.rep);
        @base = other.@base;
        nickname = other.nickname;
        system = other.system;
        hit_points = other.hit_points;
        formation = other.formation;
        formation_position = other.formation_position;
        leader = other.leader;
        members.CopyFrom(other.members);
        directives.CopyFrom(other.directives);
        controller = other.controller;
        priority = other.priority;
        ship_arch = other.ship_arch;
        unknown78 = other.unknown78;
        loadout = other.loadout;
        cargo.CopyFrom(other.cargo);
        orientation = other.orientation;
        position = other.position;
        state_graph = other.state_graph;
        costume = other.costume;
        voice = other.voice;
        behavior.CopyFrom(other.behavior);
        pilot = other.pilot;
        despawn_time = other.despawn_time;
        despawn_timer = other.despawn_timer;
        unknown10C = other.unknown10C;
        dock_index = other.dock_index;
        spawn_object = other.spawn_object;
        labels.CopyFrom(other.labels);
        personality.CopyFrom(other.personality);
        creation_type = other.creation_type;
        level = other.level;
    }

    protected override void Destruct()
    {
        behavior.Dispose();
        base.Destruct();
    }
}

public partial class NpcShip : NpcDirectives, Pub.AI.ContentCallback
{
    public override bool is_npc_ship()
    {
        return true;
    }

    public MPlayer? get_hailed_by()
    {
        return hailed_by;
    }

    public double get_hail_time()
    {
        return hail_time;
    }

    public float get_despawn_time()
    {
        return despawn_time;
    }

    public void set_despawn_time(float time)
    {
        despawn_time = time;
    }

    public void set_despawn_timer(float value)
    {
        despawn_timer = value;
    }

    public bool has_label(uint label)
    {
        return Std.find(labels.begin(), labels.end(), label) != labels.end();
    }

    public global::Liberty.Game.Runtime.ComPtr<MetaBehavior> behavior = new();
    public StdList<uint> labels = new();
    public int flee_mode;
    public float flee_distance;
    public Vector flee_position;
    public uint flee_object;
    public MPlayer? hailed_by;
    public double hail_time;
    public bool unknown1B0;
    public bool quiet;
    public int creation_type;
    public int report_countdown;
    public float despawn_time;
    public float unknown1C0;
    public uint loadout;
    public float despawn_timer;
    public ID_String pilot = new();
    public Pub.AI.Personality personality = new();
    public bool unknown5A8;
    public ID_String encounter = new();
}

public partial class PatrolPathObject : IEqual<PatrolPathObject>
{
    public PatrolPathObject(uint @object)
    {
        this.@object = @object;
    }

    public bool Equal(PatrolPathObject other)
    {
        return @object == other.@object;
    }

    public uint @object;
    public StdVector<int> points = new();
}

public partial class SystemPatrolPath
{
    public VectorSet<PatrolPathObject> objects = new();
    public ID_String path = new();
    public StdVector<Vector> points = new();
    public StdMap<uint, StdVector<uint>> zones = new(() => new StdVector<uint>());
    public SystemInfo? system;
    public bool loop;
    public bool mission_eligible;
    public uint usage;
}

public partial class EncounterDensity
{
    public int most;
    public ID_String ship_class = new();
}

public partial class ZonePopulation
{
    public uint density;
    public float repop_time;
    public bool active;
    public bool populated;
    public float tradelane_attack;
    public StdList<EncounterDensity> density_restrictions = new(() => new EncounterDensity());
    public float unknown1C;
    public weighted_vector<Encounter> encounters = new();
    public float unknown30;
    public bool population_additive;
    public int max_battle_size;
    public float relief_time;
    public SystemInfo? system;

    protected virtual void Destruct()
    {
        for (StdVector<StdPair<Encounter, float>>.Iterator it = encounters.begin(); it != encounters.end(); ++it)
        {
            it.Value.first.Delete();
        }
        encounters.Delete();
    }

    public void Delete() => Destruct();
}

public partial class TradeLaneRing : IClone<TradeLaneRing>
{
    public TradeLaneRing()
    {
        ring = 0;
        reputation = unchecked((uint)-1);
    }

    public TradeLaneRing(uint id, in Vector pos, in Transform orient, uint rep)
    {
        ring = id;
        position = pos;
        transform = orient;
        reputation = rep;
    }

    public TradeLaneRing(uint id, in Vector pos, in Transform orient) : this(id, pos, orient, unchecked((uint)-1))
    {
    }

    public uint ring;
    public Vector position;
    public Transform transform = Transform.Identity;
    public uint reputation;

    public TradeLaneRing Clone()
    {
        return new TradeLaneRing(ring, position, transform, reputation);
    }

    public void CopyFrom(TradeLaneRing other)
    {
        ring = other.ring;
        position = other.position;
        transform = other.transform;
        reputation = other.reputation;
    }
}

public partial class SystemZone
{
    public SystemZone(uint id, SystemInfo? system)
    {
        zone = id;
        this.system = system;
        path = null;
        unpopulated = true;
        trade_lane = false;
        lawful_missions = false;
        unlawful_missions = false;
        type = 1;
    }

    public float get_radius()
    {
        return Pub.Zone.GetRadius(zone);
    }

    public uint zone;
    public ID_String nickname = new();
    public SystemInfo? system;
    public SystemPatrolPath? path;
    public bool unpopulated;
    public bool trade_lane;
    public bool lawful_missions;
    public bool unlawful_missions;
    public uint type;
    public ZonePopulation population = new();

    protected virtual void Destruct()
    {
        population.Delete();
    }

    public void Delete() => Destruct();
}

public partial class SystemZoneReader : Pub.System.ZoneEnumerator
{
    public SystemZoneReader(SystemInfo? system, bool full, StdVector<SystemZone>? zones, StdVector<SystemPathLabel>? points)
    {
        this.system = system;
        this.full = full;
        this.zones = zones;
        this.points = points;
    }

    public SystemInfo? system;
    public bool full;
    public StdVector<SystemZone>? zones;
    public StdVector<SystemPathLabel>? points;
}

public partial class TradeLaneRings : StdVector<TradeLaneRing>, IEqual<TradeLaneRings>
{
    public new TradeLaneRings Clone()
    {
        TradeLaneRings copy = new();
        copy.CopyFromDeep(this);
        return copy;
    }

    public void CopyFrom(TradeLaneRings other)
    {
        CopyFromDeep(other);
    }
}

public partial class TradeLaneTarget : IClone<TradeLaneTarget>
{
    public int ring;
    public weighted_vector<SystemZone?> zones = new();

    protected virtual void Destruct()
    {
        zones.Delete();
    }

    public void Delete() => Destruct();

    public TradeLaneTarget Clone()
    {
        TradeLaneTarget copy = new();
        copy.ring = ring;
        copy.zones = zones.Clone();
        return copy;
    }

    public void CopyFrom(TradeLaneTarget other)
    {
        ring = other.ring;
        zones.CopyFrom(other.zones);
    }
}

public partial class TradeLane
{
    public TradeLane()
    {
        forward_time = -1.0f;
        backward_time = -1.0f;
        attack_chance = 0.0f;
        attack_time = 0.0f;
    }

    public StdVector<TradeLaneRing>.Iterator find_ring(uint ring)
    {
        for (StdVector<TradeLaneRing>.Iterator it = rings.begin(); it != rings.end(); ++it)
        {
            if (it.Value.ring == ring)
            {
                return it;
            }
        }
        return rings.end();
    }

    public TradeLaneRings rings = new();
    public Vector start;
    public Vector end;
    public Transform orientation = Transform.Identity;
    public StdVector<uint> forward = new();
    public StdVector<uint> backward = new();
    public float forward_time;
    public float backward_time;
    public float attack_chance;
    public float attack_time;
    public weighted_vector<TradeLaneTarget> targets = new();

    protected virtual void Destruct()
    {
        for (StdVector<StdPair<TradeLaneTarget, float>>.Iterator it = targets.begin(); it != targets.end(); ++it)
        {
            it.Value.first.Delete();
        }
        targets.Delete();
    }

    public void Delete() => Destruct();
}

public partial class SystemPathLabel : IClone<SystemPathLabel>
{
    public SystemPathLabel()
    {
        zone = 0;
        usage = 0;
        mission_eligible = false;
    }

    public partial class Ends
    {
        public Vector start;
        public Vector end;
    }

    public uint zone;
    public ID_String label = new();
    public VectorSet<uint> indices = new();
    public SystemPathLabel.Ends ends = new();
    public uint usage;
    public bool mission_eligible;

    public SystemPathLabel Clone()
    {
        SystemPathLabel copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(SystemPathLabel other)
    {
        zone = other.zone;
        label = other.label;
        indices.CopyFrom(other.indices);
        ends.start = other.ends.start;
        ends.end = other.ends.end;
        usage = other.usage;
        mission_eligible = other.mission_eligible;
    }
}

public partial struct SystemPathLabelLess
{
    public readonly bool Invoke(SystemPathLabel a, SystemPathLabel b)
    {
        return a.label.id < b.label.id;
    }
}

public partial class SystemInfo : CommReferrable
{
    public TradeLane? find_lane(uint ring)
    {
        StdMap<uint, TradeLane?>.Iterator it = lane_index.find(ring);
        return it != lane_index.end() ? it.Value.second : null;
    }

    public uint get_id()
    {
        return system_id;
    }

    public void load_dyn(INI_Reader ini)
    {
    }

    public uint system_id;
    public int use_count;
    public StdVector<SystemPatrolPath> patrol_paths = new();
    public StdVector<SystemZone> zone_list = new();
    public StdMap<uint, SystemZone?> zones = new();
    public uint local_faction;
    public StdVector<NpcPersonality> objects = new();
    public StdVector<uint> solars = new();
    public StdVector<uint> far_solars = new();
    public VectorSet<MPlayer?> players = new();
    public StdMap<uint, Vector> unknown0C8 = new();
    public StdList<NpcShip?> ships = new();
    public StdVector<TradeLane> lanes = new(() => new TradeLane());
    public StdMap<uint, TradeLane?> lane_index = new();
    public StdVector<SystemConnection> connections = new(() => new SystemConnection());
    public bool rpop_solar_detection;
    public SystemEncounters? encounter_params;

    public CommReferrable_State CommReferrable_state { get; } = new();
}

public static partial class Globals
{

    public static void NewDirective(int type, global::Liberty.Game.Runtime.ComPtr<NpcDelayDirective> directive, int priority)
    {
        ref NpcDelayDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(type, ref created);
        slot = (NpcDelayDirective?)created;
        directive.ptr!.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, global::Liberty.Game.Runtime.ComPtr<NpcDockDirective> directive, int priority)
    {
        ref NpcDockDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(type, ref created);
        slot = (NpcDockDirective?)created;
        directive.ptr!.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, global::Liberty.Game.Runtime.ComPtr<NpcGotoDirective> directive, int priority)
    {
        ref NpcGotoDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(type, ref created);
        slot = (NpcGotoDirective?)created;
        directive.ptr!.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, global::Liberty.Game.Runtime.ComPtr<NpcGuideDirective> directive, int priority)
    {
        ref NpcGuideDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(type, ref created);
        slot = (NpcGuideDirective?)created;
        directive.ptr!.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, global::Liberty.Game.Runtime.ComPtr<NpcLaunchDirective> directive, int priority)
    {
        ref NpcLaunchDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(type, ref created);
        slot = (NpcLaunchDirective?)created;
        directive.ptr!.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, global::Liberty.Game.Runtime.ComPtr<NpcTractorBeamDirective> directive, int priority)
    {
        ref NpcTractorBeamDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(type, ref created);
        slot = (NpcTractorBeamDirective?)created;
        directive.ptr!.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, global::Liberty.Game.Runtime.ComPtr<NpcTrailDirective> directive, int priority)
    {
        ref NpcTrailDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(type, ref created);
        slot = (NpcTrailDirective?)created;
        directive.ptr!.op.fireWeapons = priority;
    }

    public static bool IsFollower(NpcDirectives? npc)
    {
        return npc!.formation_position != 0 && npc.leader != -1;
    }

    public static StdMap<uint, NpcShipArch> g_npc_ship_archs = new(() => new NpcShipArch());
    public static StdMap<uint, NpcCharacter> g_npc_characters = new(() => new NpcCharacter());
    public const float PATH_OBJECT_RANGE_SQUARED = (float)(5000.0f * 5000.0f);
}

public static partial class NpcClasses_h
{
    public const int NPC_DIRECTIVE_AVOIDANCE = 0x00;
    public const int NPC_DIRECTIVE_DELAY = 0x01;
    public const int NPC_DIRECTIVE_IDLE = 0x02;
    public const int NPC_DIRECTIVE_GOTO_SHIP = 0x03;
    public const int NPC_DIRECTIVE_GOTO_SPLINE = 0x04;
    public const int NPC_DIRECTIVE_GOTO_VEC = 0x05;
    public const int NPC_DIRECTIVE_TRAIL = 0x06;
    public const int NPC_DIRECTIVE_FOLLOW = 0x07;
    public const int NPC_DIRECTIVE_GUIDE = 0x08;
    public const int NPC_DIRECTIVE_GUIDE_SHIP = 0x09;
    public const int NPC_DIRECTIVE_FACE = 0x0A;
    public const int NPC_DIRECTIVE_SET_LIFE_TIME = 0x0B;
    public const int NPC_DIRECTIVE_SET_PRIORITY = 0x0C;
    public const int NPC_DIRECTIVE_STAY_IN_RANGE = 0x0D;
    public const int NPC_DIRECTIVE_STAY_OUT_OF_RANGE = 0x0E;
    public const int NPC_DIRECTIVE_MAKE_NEW_FORMATION = 0x0F;
    public const int NPC_DIRECTIVE_FOLLOW_PLAYER = 0x10;
    public const int NPC_DIRECTIVE_BREAK_FORMATION = 0x11;
    public const int NPC_DIRECTIVE_CANCEL_OBJECTIVE = 0x12;
    public const int NPC_DIRECTIVE_DOCK = 0x13;
    public const int NPC_DIRECTIVE_INSTANT_TRADELANE = 0x14;
    public const int NPC_DIRECTIVE_LAUNCH = 0x15;
    public const int NPC_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER = 0x16;
    public const int NPC_DIRECTIVE_TRACTOR_BEAM = 0x19;
}
