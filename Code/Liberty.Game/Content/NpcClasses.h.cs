global using static Liberty.Game.Content.NpcClasses_h;

namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;

public partial class SystemConnection
{
    public uint @object;
    public uint type;
    public Vector position;
    public uint system;
    public uint destination;
}

public abstract partial class NpcDirective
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

    public string name { get; set => field = CutText(value ?? "", MaxLineLength); } = "";

}

public partial class NpcDockDirective : NpcDirective
{
    public override int get_type()
    {
        return NPC_DIRECTIVE_DOCK;
    }

    public Pub.AI.DirectiveDockOp op = new();
    public string pace_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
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

public partial class DirectiveList : List<NpcDirective?>
{
    public DirectiveList()
    {
    }

    public DirectiveList(IEnumerable<NpcDirective?> directives)
        : base(directives)
    {
    }

    public DirectiveList Clone() => new(this);

    public void CopyFrom(DirectiveList other)
    {
        Clear();
        AddRange(other);
    }
}

public partial class RepInstance : RefCounted
{
    public int rep;

    public int refCount { get; set; } = 1;
}

public partial class NpcObjectInfo
{
    public RefPtr<RepInstance> rep = new();
    public BaseInfo? @base;
    public string nickname { get; set => field = CutText(value, MaxNicknameLength); } = "";
    public SystemInfo? system;
    public int hit_points;
}

public partial class ObjDistance
{
    public partial class Attacker
    {
        public void clear()
        {
            ship = 0;
            anger = 0;
            last_time = 0;
            anger_time = 0;
            warned = false;
            hostile = false;
        }

        public uint ship;
        public float anger;
        public float last_time;
        public float anger_time;
        public bool warned;
        public bool hostile;
    }

    public partial class Comm
    {
        public uint id;
        public uint voice;
        public uint receiver;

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
    public SystemInfo? system;
    public ObjDistance.Attacker[] attackers = Arrays.New<ObjDistance.Attacker>(8);
    public string nickname = "";
    public List<ObjDistance.Comm> comms = new();
}

public partial class NpcPersonalityInfo : NpcObjectInfo, CommReferrable
{
    public NpcPersonalityInfo()
    {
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

    public VectorSet<uint> get_members()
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
        directives.Clear();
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


    public void reset_directives()
    {
        directives.Clear();
        current_index = -1;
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
    public List<uint> members = new();
    public uint ship_arch;
    public List<(uint Ship, float Value)> threats = new();
    public uint formation_position;
    public Formation? formation;
    public int leader;
    public DirectiveList directives = new();
    public int current_index = -1;
    public Pub.AI.DirectivePriority priority;
    public NpcDirective? current;
    public uint controller;

    protected override void Destruct()
    {
        directives.Clear();
        base.Destruct();
    }
}

public partial class SpaceNpc
{
    public uint affiliation;
    public int individual_name;
    public ID_String npc_ship_arch = new();
    public Costume costume = new();
    public uint voice;

    public void CopyFrom(SpaceNpc other)
    {
        affiliation = other.affiliation;
        individual_name = other.individual_name;
        npc_ship_arch = other.npc_ship_arch;
        costume = other.costume;
        voice = other.voice;
    }
}

public partial struct NpcNameInfo
{
    public uint rank;
    public uint first_name;
    public uint last_name;
    public int kind;
    public uint number;
    public int level;
    public uint ship_arch;
}

public partial class NpcRepInfo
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

public partial class MetaBehaviorInfo
{
    public MetaBehaviorInfo(int type, NpcShip? owner)
    {
        this.type = type;
        this.owner = owner;
    }

    public int type;
    public NpcShip? owner;
}

public partial class MetaBehaviorRoute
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

    public void CopyFrom(MetaBehaviorRoute other)
    {
        type = other.type;
        ring = other.ring;
        ring2 = other.ring2;
        home = other.home;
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

    public string line { get; set => field = CutText(value, MaxLineLength); } = "";
}

public abstract partial class MetaBehavior : RefCounted
{
    public abstract MetaBehavior? clone();

    public abstract void apply();

    public abstract void reset();

    public abstract void directive_event();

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
        home_base = null;
        destination_base = null;
    }

    protected MetaBehavior(MetaBehavior other)
    {
        refCount = other.refCount;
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

    public int refCount { get; set; } = 1;
}

public abstract partial class RouteBehavior : MetaBehavior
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
}

public abstract partial class BehaviorTask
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
}

public partial class ApproachTask : BehaviorTask
{
    public ApproachTask(NpcShip? owner, in Vector position, float radius) : base(owner)
    {
        state = 0;
        this.position = position;
        this.radius = radius;
    }

    protected ApproachTask(ApproachTask other) : base(other)
    {
        state = other.state;
        position = other.position;
        radius = other.radius;
    }

    public int get_status()
    {
        return state == 4 ? 3 : 1;
    }

    public int state;
    public Vector position;
    public float radius;

    public new ApproachTask Clone()
    {
        return new ApproachTask(this);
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

    public override void directive_event()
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

    public string line { get; set => field = CutText(value, MaxLineLength); } = "";
}

public partial class NpcShipInfo : NpcDirectivesInfo
{
    public uint loadout;
    public List<GoodCount> cargo = new();
    public Matrix3 orientation;
    public Vector position;
    public int state_graph;
    public Costume costume = new();
    public uint voice;
    public MetaBehaviorInfo? behavior;
    public ID_String pilot = new();
    public float despawn_time;
    public float despawn_timer;
    public int dock_index;
    public uint spawn_object;
    public List<uint> labels = new();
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
        rep.release();
        rep.CopyFrom(other.rep.@object);
        @base = other.@base;
        nickname = other.nickname;
        system = other.system;
        hit_points = other.hit_points;
        formation = other.formation;
        formation_position = other.formation_position;
        leader = other.leader;
        members.Clear();
        members.AddRange(other.members);
        directives.CopyFrom(other.directives);
        controller = other.controller;
        priority = other.priority;
        ship_arch = other.ship_arch;
        loadout = other.loadout;
        cargo.Clear();
        cargo.AddRange(other.cargo);
        orientation = other.orientation;
        position = other.position;
        state_graph = other.state_graph;
        costume = other.costume;
        voice = other.voice;
        behavior = null;
        behavior = other.behavior;
        pilot = other.pilot;
        despawn_time = other.despawn_time;
        despawn_timer = other.despawn_timer;
        dock_index = other.dock_index;
        spawn_object = other.spawn_object;
        labels.Clear();
        labels.AddRange(other.labels);
        personality.CopyFrom(other.personality);
        creation_type = other.creation_type;
        level = other.level;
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
        return labels.Contains(label);
    }

    public RefPtr<MetaBehavior> behavior = new();
    public List<uint> labels = new();
    public int flee_mode;
    public float flee_distance;
    public Vector flee_position;
    public uint flee_object;
    public MPlayer? hailed_by;
    public double hail_time;
    public bool quiet;
    public int creation_type;
    public int report_countdown;
    public float despawn_time;
    public float despawn_timer;
    public ID_String pilot = new();
    public Pub.AI.Personality personality = new();
}

public partial class PatrolPathObject : IEquatable<PatrolPathObject>
{
    public PatrolPathObject(uint @object)
    {
        this.@object = @object;
    }

    public bool Equals(PatrolPathObject? other)
    {
        return other != null && @object == other.@object;
    }

    public uint @object;
    public List<int> points = new();
}

public partial class SystemPatrolPath
{
    public VectorSet<PatrolPathObject> objects = new();
    public List<Vector> points = new();
    public SortedDictionary<uint, List<uint>> zones = new();
    public bool loop;
    public PathUsage usage;
}

[global::System.Flags]
public enum PathUsage : uint
{
    None = 0,
    Patrol = 0x1,
    Trade = 0x10,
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
    public bool populated;
    public float tradelane_attack;
    public List<EncounterDensity> density_restrictions = new();
    public weighted_vector<Encounter> encounters = new();
    public bool population_additive;
    public int max_battle_size;
    public float relief_time;
    public SystemInfo? system;
}

public partial class TradeLaneRing
{
    public TradeLaneRing()
    {
        ring = 0;
    }

    public TradeLaneRing(uint id, in Vector pos, in Transform orient)
    {
        ring = id;
        position = pos;
        transform = orient;
    }

    public uint ring;
    public Vector position;
    public Transform transform = Transform.Identity;

    public TradeLaneRing Clone()
    {
        return new TradeLaneRing(ring, position, transform);
    }

    public void CopyFrom(TradeLaneRing other)
    {
        ring = other.ring;
        position = other.position;
        transform = other.transform;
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
    public SystemInfo? system;
    public SystemPatrolPath? path;
    public bool unpopulated;
    public bool trade_lane;
    public bool lawful_missions;
    public bool unlawful_missions;
    public uint type;
    public ZonePopulation population = new();
}

public partial class SystemZoneReader : Pub.System.ZoneEnumerator
{
    public SystemZoneReader(SystemInfo? system, bool full, List<SystemZone>? zones, List<SystemPathLabel>? points)
    {
        this.system = system;
        this.full = full;
        this.zones = zones;
        this.points = points;
    }

    public SystemInfo? system;
    public bool full;
    public List<SystemZone>? zones;
    public List<SystemPathLabel>? points;
}

public partial class TradeLaneRings : List<TradeLaneRing>, IEquatable<TradeLaneRings>
{
    public TradeLaneRings Clone()
    {
        TradeLaneRings copy = new();
        CopyRings(this, copy);
        return copy;
    }

    public void CopyFrom(TradeLaneRings other)
    {
        CopyRings(other, this);
    }

    public static void CopyRings(List<TradeLaneRing> from, List<TradeLaneRing> to)
    {
        to.Clear();
        foreach (TradeLaneRing ring in from)
        {
            to.Add(ring.Clone());
        }
    }
}

public partial class TradeLaneTarget
{
    public int ring;
    public weighted_vector<SystemZone?> zones = new();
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

    public int find_ring(uint ring)
    {
        int index = rings.FindIndex(it => it.ring == ring);
        return index < 0 ? rings.Count : index;
    }

    public TradeLaneRings rings = new();
    public Vector start;
    public Vector end;
    public Transform orientation = Transform.Identity;
    public List<uint> forward = new();
    public List<uint> backward = new();
    public float forward_time;
    public float backward_time;
    public float attack_chance;
    public float attack_time;
    public weighted_vector<TradeLaneTarget> targets = new();
}

public partial class SystemPathLabel
{
    public SystemPathLabel()
    {
        zone = 0;
        usage = PathUsage.None;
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
    public PathUsage usage;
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
        return lane_index.GetValueOrDefault(ring);
    }

    public uint get_id()
    {
        return system_id;
    }

    public uint system_id;
    public int use_count;
    public List<SystemPatrolPath> patrol_paths = new();
    public List<SystemZone> zone_list = new();
    public Dictionary<uint, SystemZone?> zones = new();
    public List<NpcPersonality> objects = new();
    public List<uint> solars = new();
    public List<uint> far_solars = new();
    public VectorSet<MPlayer?> players = new();
    public List<NpcShip?> ships = new();
    public List<TradeLane> lanes = new();
    public Dictionary<uint, TradeLane?> lane_index = new();
    public List<SystemConnection> connections = new();
    public bool rpop_solar_detection;
    public SystemEncounters? encounter_params;

    public CommReferrable_State CommReferrable_state { get; } = new();
}

public static partial class Globals
{

    public static void NewDirective(int type, out NpcDelayDirective directive, int priority)
    {
        directive = (NpcDelayDirective)CreateDirective(type)!;
        directive.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, out NpcDockDirective directive, int priority)
    {
        directive = (NpcDockDirective)CreateDirective(type)!;
        directive.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, out NpcGotoDirective directive, int priority)
    {
        directive = (NpcGotoDirective)CreateDirective(type)!;
        directive.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, out NpcGuideDirective directive, int priority)
    {
        directive = (NpcGuideDirective)CreateDirective(type)!;
        directive.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, out NpcLaunchDirective directive, int priority)
    {
        directive = (NpcLaunchDirective)CreateDirective(type)!;
        directive.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, out NpcTractorBeamDirective directive, int priority)
    {
        directive = (NpcTractorBeamDirective)CreateDirective(type)!;
        directive.op.fireWeapons = priority;
    }

    public static void NewDirective(int type, out NpcTrailDirective directive, int priority)
    {
        directive = (NpcTrailDirective)CreateDirective(type)!;
        directive.op.fireWeapons = priority;
    }

    public static bool IsFollower(NpcDirectives? npc)
    {
        return npc!.formation_position != 0 && npc.leader != -1;
    }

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

public record struct GoodCount(uint id, uint count);

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, NpcShipArch> g_npc_ship_archs = new();
    internal readonly SortedDictionary<uint, NpcCharacter> g_npc_characters = new();
}
