
namespace Liberty.Game.Common;

public partial class ShipInfo
{
    public ShipInfo(IObjRW? from = null, IObjRW? obj = null)
    {
        set(from, obj);
    }

    public void set(IObjRW? from, IObjRW? obj)
    {
        observer = from;
        ship = obj;
        type_valid = false;
        attitude_valid = false;
        bounds_valid = false;
        box_valid = false;
    }

    public IObjRW? get_ship()
    {
        return ship;
    }

    public uint get_id()
    {
        return ship.get_id();
    }

    public bool is_player()
    {
        return ship.is_player();
    }

    public ref readonly Matrix3 get_orientation()
    {
        return ref ship.get_orientation();
    }

    public ref readonly Transform get_transform()
    {
        return ref ship.get_transform();
    }

    public Vector get_heading()
    {
        return -ship.get_orientation().GetK();
    }

    public Vector get_velocity()
    {
        return ship.get_velocity();
    }

    public float get_speed()
    {
        return get_velocity().Magnitude();
    }

    public IObjRW? get_target()
    {
        IObjRW? target = null;
        ship.get_target(ref target);
        return target;
    }

    public ushort get_subtarget()
    {
        ushort subtarget = 0;
        ship.get_subtarget(ref subtarget);
        return subtarget;
    }

    public float get_hit_points()
    {
        float hit_pts = 0.0f, max_hit_pts = 0.0f;
        ship.get_status(ref hit_pts, ref max_hit_pts);
        return hit_pts;
    }

    public float get_max_hit_points()
    {
        float hit_pts = 0.0f, max_hit_pts = 0.0f;
        ship.get_status(ref hit_pts, ref max_hit_pts);
        return max_hit_pts;
    }

    public void update_bounds()
    {
        if (!bounds_valid)
        {
            bounds_valid = true;
            ship.get_physical_radius(ref radius, ref center);
        }
    }

    public ref readonly Vector get_center()
    {
        update_bounds();
        return ref center;
    }

    public float get_radius()
    {
        update_bounds();
        return radius;
    }

    public void update_box()
    {
        if (!box_valid)
        {
            box_valid = true;
            Vector lo = default, hi = default;
            ship.get_archetype_extents(ref lo, ref hi);
            TurnHelper.get_box_corners(ship.get_transform(), lo, hi, box);
        }
    }

    public uint get_type()
    {
        if (!type_valid)
        {
            ship.get_type(ref type);
            type_valid = true;
        }
        return type;
    }

    public float get_my_attitude()
    {
        float mine = 0.0f, theirs = 0.0f;
        get_attitude(ref mine, ref theirs);
        return mine;
    }

    public float get_their_attitude()
    {
        float mine = 0.0f, theirs = 0.0f;
        get_attitude(ref mine, ref theirs);
        return theirs;
    }

    public float attitude;
    public float their_attitude;
    public uint type;
    public Vector center;
    public float radius;
    public Vector[] box = new Vector[8];
    public bool attitude_valid;
    public bool type_valid;
    public bool bounds_valid;
    public bool box_valid;
    public IObjRW? observer;
    public IObjRW? ship;
}

public partial struct DamageTrigger
{
    public DamageTrigger()
    {
        active = false;
        threshold = 100.0f;
        duration = 1.0f;
        elapsed = 0.0f;
    }

    public void set(float new_threshold, float new_duration)
    {
        threshold = new_threshold;
        duration = new_duration;
    }

    public bool active;
    public float threshold;
    public float duration;
    public float elapsed;
}

public partial class Surroundings
{
    public IObjDB? db;
    public PilotState? state;
    public ushort scanner;
    public StdVector<ShipInfo> ships = new(() => new ShipInfo());
    public bool ships_valid;
    public bool scanlist_held;
    public float max_hit_points;
    public float damage;
    public DamageTrigger evade_break = new();
    public DamageTrigger evade_dodge_more = new();
    public DamageTrigger brake_reverse = new();
    public DamageTrigger engine_kill_face = new();
    public DamageTrigger afterburner = new();
    public DamageTrigger roll = new();
    public DamageTrigger fire_guns = new();
    public DamageTrigger drop_mines = new();
    public DamageTrigger fire_missiles = new();
    public DamageTrigger break_formation = new();
    public DamageTrigger break_apart_formation = new();
    public float damage_fade;
    public StdList<Watcher<IObjRW>> missiles = new(() => new Watcher<IObjRW>());
    public Watcher<IObjRW> missile = new();
    public float unknownF0;
    public float missile_time;

    protected virtual void Destruct()
    {
        missile.Delete();
        foreach (Watcher<IObjRW> watcher in missiles)
        {
            watcher.Delete();
        }
    }

    public void Delete() => Destruct();
}

public partial struct RandomTimer
{
    public RandomTimer()
    {
        time = 0.0f;
        period = 1.0f;
    }

    public void start(float p)
    {
        period = p;
        time = period * (CRuntime.rand() * (1.0f / 32768.0f));
    }

    public bool update(float dt)
    {
        time += dt;
        if (time > period)
        {
            time = time % period;
            return true;
        }
        return false;
    }

    public float time;
    public float period;
}

public partial class WeaponInfo
{
    public WeaponInfo()
    {
        auto_turret = false;
        seeker = false;
        ready = false;
        interval = 3.0f;
        burst = 1.5f;
        cycle = 0.5f;
        timer = 0.0f;
        unknown1C = false;
    }

    public void update(float dt)
    {
        if (kind != 0)
        {
            ready = true;
            timer += dt;
        }
        else
        {
            if (cycle > 0.0f)
            {
                float next = (timer + dt) % cycle;
                float last = timer % cycle;
                ready = next < last;
            }
            else
            {
                ready = true;
            }
            timer += dt;
            if (timer > interval)
            {
                timer = -burst;
            }
        }
    }

    public ushort id;
    public bool auto_turret;
    public bool seeker;
    public bool ready;
    public int kind;
    public float interval;
    public float burst;
    public float cycle;
    public float timer;
    public bool unknown1C;
}

public partial struct FireSlot
{
    public FireSlot()
    {
        used = false;
        target = 0;
        gun = SUBOBJ_ID_NONE;
        clear = true;
        time = 0.0f;
        check_time = 0.0f;
        blocked = false;
    }

    public void set(uint t, ushort g)
    {
        clear = true;
        time = 0.0f;
        check_time = 0.0f;
        blocked = false;
        used = true;
        target = t;
        gun = g;
    }

    public bool used;
    public uint target;
    public ushort gun;
    public float time;
    public float check_time;
    public bool clear;
    public bool blocked;
}

public partial class Maneuvers
{
    public int fire_guns_result;
    public PilotState? state;
    public Watcher<IObjRW> target = new();
    public uint target_type;
    public Vector aim_offset;
    public float aim_time;
    public float cruise_time;
    public RandomTimer turret_timer = new();
    public WeaponInfo[] guns = Arrays.New<WeaponInfo>(64);
    public int gun_count;
    public int unknown834;
    public WeaponInfo[] mines = Arrays.New<WeaponInfo>(64);
    public int mine_count;
    public float gun_fire_interval_time;
    public float gun_fire_interval_variance_percent;
    public float auto_turret_interval_time;
    public float gun_fire_burst_interval_time;
    public float gun_fire_burst_interval_variance_percent;
    public float gun_fire_no_burst_interval_time;
    public float auto_turret_burst_interval_time;
    public float auto_turret_no_burst_interval_time;
    public float auto_turret_burst_interval_variance_percent;
    public float missile_launch_interval_time;
    public float missile_launch_interval_variance_percent;
    public float missile_launch_cone_angle;
    public float missile_launch_range;
    public float missile_launch_allow_out_of_range;
    public float mine_launch_interval;
    public float mine_launch_cone_angle;
    public float unknown107C;
    public float gun_fire_accuracy_cone_angle;
    public float gun_range;
    public int fire_multiple;
    public float unknown108C;
    public float unguided_cone_angle;
    public bool enabled;
    public FireSlot[] slots = Arrays.New<FireSlot>(16);

    protected virtual void Destruct()
    {
        target.Delete();
    }

    public void Delete() => Destruct();
}

public partial class Countermeasures
{
    public PilotState? state;
    public float time;
    public bool active;
    public int count;
    public ushort[] ids = new ushort[8];
}

public partial class SpeedLimit
{
    public float speed;
    public float throttle;
    public float distance;
    public float turn_throttle;
    public bool followers_in_place;
}

public partial class FormationInfo
{
    public uint ring;
    public uint next_ring;
    public bool in_lane;
    public bool instant;
    public float position;
}

public partial class Formation
{
    public void reset()
    {
        unknownBC = false;
        in_lane = false;
        leader_gone = false;
        leader_docking = false;
        exiting = false;
        leader_holds_fire = false;
        lane_instant = false;
        force_attack = false;
        breaking_apart = false;
        leader_dying = false;
    }

    public float attack_time;
    public float exit_time;
    public PilotState? state;
    public Watcher<IObjRW> leader = new();
    public Watcher<IObjRW> follow_leader = new();
    public IObjRW?[] followers = new IObjRW?[32];
    public float free_turn_angle;
    public float slow_turn_angle;
    public float unknownA4;
    public int lane_ring;
    public int lane_next_ring;
    public int leader_gate;
    public int leader_dock;
    public float lane_position;
    public bool unknownBC;
    public bool in_lane;
    public bool leader_gone;
    public bool leader_docking;
    public bool exiting;
    public bool leader_holds_fire;
    public bool lane_instant;
    public bool force_attack;
    public bool breaking_apart;
    public bool leader_dying;
    public bool left_formation;

    protected virtual void Destruct()
    {
        follow_leader.Delete();
        leader.Delete();
    }

    public void Delete() => Destruct();
}

public partial class TractorManager
{
    public TractorManager()
    {
        tractor = SUBOBJ_ID_NONE;
    }

    public void update(float arg0)
    {
    }

    public PilotState? state;
    public Watcher<IObjRW> loot = new();
    public ushort tractor;

    protected virtual void Destruct()
    {
        loot.Delete();
    }

    public void Delete() => Destruct();
}

public abstract partial class PotionHelper
{
    public PotionHelper()
    {
        state = 0;
        id = SUBOBJ_ID_NONE;
        count = 0;
        pre_delay = 2.0f;
        post_delay = 5.0f;
        at_damage_percent = 0.35f;
        time = 0.0f;
    }

    public abstract void init();

    public abstract float get_level(IObjInspect? ship);

    public int state;
    public Archetype.AClassType type;
    public ushort id;
    public int count;
    public float pre_delay;
    public float post_delay;
    public float at_damage_percent;
    public float time;
}

public partial class HullHelper : PotionHelper
{
    public override void init()
    {
        type = Archetype.AClassType.REPAIR_KIT;
    }

    public override float get_level(IObjInspect? ship)
    {
        float level = 1.0f;
        ship.get_status(ref level);
        return level;
    }
}

public partial class ShieldHelper : PotionHelper
{
    public override void init()
    {
        type = Archetype.AClassType.SHIELD_BATTERY;
    }

    public override float get_level(IObjInspect? ship)
    {
        bool up = false;
        float level = 1.0f;
        ship.get_shield_status(ref level, ref up);
        return level;
    }
}

public partial class RepairManager : IObjInspect.CargoEnumerator
{
    public PilotState? state;
    public HullHelper hull = new();
    public ShieldHelper shield = new();
    public float time;
}

public partial class PilotState : SystemManager
{
    public uint id;
    public IBehaviorManager? manager;
    public Watcher<IObjRW> ship = new();
    public IObjDB? db;
    public bool tougher;
    public ThrustManager thrust = new();
    public Surroundings surroundings = new();
    public Maneuvers maneuvers = new();
    public Countermeasures countermeasures = new();
    public Formation formation = new();
    public TargetManager targets = new();
    public TractorManager tractor = new();
    public RepairManager repair = new();
    public ShipInfo info = new();
    public Pub.AI.Personality personality = new();

    protected virtual void Destruct()
    {
        tractor.Delete();
        formation.Delete();
        maneuvers.Delete();
        surroundings.Delete();
        ship.Delete();
    }

    public void Delete() => Destruct();
}

public abstract partial class Behavior
{
    public virtual bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        if (o == null || s == null)
        {
            return false;
        }

        owner = o;
        owner_id = o.get_id();
        state = s;
        mgr = m;
        return true;
    }

    public virtual void set_db(IObjDB? v)
    {
        db = v;
    }

    public abstract int evaluate(float arg0);

    public abstract int update();

    public virtual void frame_update()
    {
    }

    public virtual int get_result()
    {
        return result;
    }

    public virtual bool set_directive(Pub.AI.BaseOp? arg0)
    {
        return true;
    }

    public virtual bool allow_steering()
    {
        return false;
    }

    public virtual void update_direction(in Vector arg0)
    {
    }

    public virtual void update_throttle(float arg0)
    {
    }

    public virtual void update_cruise(bool arg0)
    {
    }

    public virtual void update_engage_engine(bool arg0)
    {
    }

    public virtual void update_brake_reverse(bool arg0)
    {
    }

    public virtual bool allow_head_tracking()
    {
        return true;
    }

    public virtual bool cancel(CancelRequestType arg0)
    {
        return true;
    }

    public virtual void object_destroyed(uint arg0)
    {
    }

    public virtual void notify(BehaviorEvent arg0)
    {
    }

    public virtual void clear_directed()
    {
        directed = false;
    }

    public virtual IObjRW? get_target()
    {
        return null;
    }

    public virtual bool unknown_vf25(int arg0)
    {
        return false;
    }

    public virtual IObjRW? get_target2()
    {
        return null;
    }

    public void set_dt(float t)
    {
        dt = t;
    }

    public int set_status(int s)
    {
        if (unknown29)
        {
            return status = 3;
        }
        return status = s;
    }

    public int type;
    public uint owner_id;
    public int status;
    public int result;
    public IObjRW? owner;
    public IObjDB? db;
    public float dt;
    public IBehaviorManager? mgr;
    public PilotState? state;
    private byte bitfield0;
    public bool finished { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public bool directed { get => ((bitfield0 >> 1) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 1)) | ((value ? 1 : 0) << 1)); }
    public bool unknown29;
}

public abstract partial class BaseIdea
{
    public BaseIdea()
    {
        owner = null;
        state = null;
        initialized = false;
    }

    public virtual bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        if (o == null || s == null)
        {
            return false;
        }
        owner = o;
        state = s;
        mgr = m;
        initialized = true;
        return true;
    }

    public abstract int update(float dt);

    public virtual void update_cruise(float arg0)
    {
    }

    public abstract ushort get_type();

    public abstract void stop();

    public virtual bool unknown_vf5(int arg0, int arg1)
    {
        return false;
    }

    public IObjRW? owner;
    public PilotState? state;
    public IBehaviorManager? mgr;
    public bool initialized;
}

public partial class StopIdea : BaseIdea
{
}

public partial class MoveIdea : BaseIdea
{
    public Watcher<IObjRW> target = new();
    public Vector position;
    public Vector direction;
    public int mode;
    public float turn_rate;
    public float arrive_distance;
    public float throttle;
    public int cruise;
    public int target_type;
    public Vector approach;
    public bool unknown58;
    public bool engine_kill_on_turn;
    public float max_speed;
    public float max_turn_speed;
    public StopIdea stopper = new();

    protected virtual void Destruct()
    {
        target.Delete();
    }

    public void Delete() => Destruct();
}

public partial class MatchThrottle2Idea : BaseIdea
{
    public Watcher<IObjRW> target = new();
    public Vector offset;
    public float distance;
    public float correction_scale;
    public float throttle_correction;
    public float angle;
    public bool match_cruise;
    public bool keep_throttle;
    public bool match_nudge;
    public bool use_afterburner;
    public bool cruise_to_catch_up;
    public bool catching_up;
    public float overshoot_distance;
    public float overshoot_correction;
    public float unknown48;
    public float cruise_correction_scale;
    public float engine_correction_scale;
    public float correction_dead_zone;
    public float catch_up_distance;

    protected virtual void Destruct()
    {
        target.Delete();
    }

    public void Delete() => Destruct();
}

public partial class FaceIdea : BaseIdea
{
    public Watcher<IObjRW> target = new();
    public Vector position;
    public Vector direction;
    public Matrix3 orientation;
    public Vector turn_throttle;
    public bool use_up;
    public Matrix3 up_orientation;
    public float tolerance;
    public float speed_limit;
    public float max_throttle;
    public float ease_angle;
    public float unknown9C;
    public int face_mode;
    public uint unknownA4;
    public float angle;
    public bool unknownAC;
    public bool has_up;
    public Vector up;
    public float unknownBC;

    protected virtual void Destruct()
    {
        target.Delete();
    }

    public void Delete() => Destruct();
}

public partial class SplineMoveIdea : BaseIdea
{
    public MoveIdea move = new();
    public FaceIdea face = new();
    public ICRSplineSegment? spline;
    public bool cruise_engine;
    public float throttle;
    public int end_cruise;
    public float speed;
    public float stop_distance;
    public float length;
    public float search_step;
    public float arrive_distance;
    public float t;

    protected virtual void Destruct()
    {
        face.Delete();
        move.Delete();
    }

    public void Delete() => Destruct();
}

public partial class AfterburnerIdea : BaseIdea
{
}

public partial class PaceKeeper
{
    public Watcher<IObjRW> @object = new();
    public float near_distance;
    public float far_distance;
    public float speed_ratio;
    public int zone;
    public int last_zone;

    protected virtual void Destruct()
    {
        @object.Delete();
    }

    public void Delete() => Destruct();
}

public partial class GotoBehavior : Behavior
{
    public override bool allow_steering()
    {
        return true;
    }

    public override void object_destroyed(uint id)
    {
        if (target.get() != null && target.get().get_id() == id)
        {
            target.set(null);
        }
        if (pace.@object.get() is IObjRW o)
        {
            if (o.get_id() == id)
            {
                pace.@object.set(null);
            }
        }
    }

    public override IObjRW? get_target()
    {
        return target.get();
    }

    public MoveIdea move = new();
    public FaceIdea face = new();
    public SplineMoveIdea spline = new();
    public Vector turn;
    public float throttle;
    public bool cruise;
    public bool engine_engaged;
    public bool turning;
    public bool throttle_set;
    public bool brake_reverse;
    public float unknown2F0;
    public int goto_mode;
    public Vector destination;
    public Vector target_position;
    public Watcher<IObjRW> target = new();
    public ICRSplineSegment path = new();
    public float arrive_distance;
    public float speed;
    public float directive_throttle;
    public bool far_target;
    public bool first_update;
    public bool no_stop;
    public bool unknown367;
    public bool cruise_engaged;
    public bool unknown369;
    public bool force_cruise;
    public bool no_cruise;
    public bool wait_for_facing;
    public PaceKeeper pace = new();
    public Pub.AI.DirectiveGotoOp op = new();

    protected override void Destruct()
    {
        pace.Delete();
        target.Delete();
        spline.Delete();
        face.Delete();
        move.Delete();
        base.Destruct();
    }
}

public partial class DockBehavior : Behavior, IObjAffect.RequestCB
{
    public partial class Waypoint
    {
        public Vector pos;
        public Matrix3 orient;
    }

    public override void object_destroyed(uint id)
    {
        if (target.get() != null && target.get().get_id() == id)
        {
            target.set(null);
        }
        if (pace.@object.get() is IObjRW o)
        {
            if (o.get_id() == id)
            {
                pace.@object.set(null);
            }
        }
    }

    public override bool allow_steering()
    {
        if (dock_state == 6 || dock_state == 7 || dock_state == 8 || dock_state == 10)
        {
            return false;
        }
        return true;
    }

    public MoveIdea move = new();
    public FaceIdea face = new();
    public SplineMoveIdea spline = new();
    public AfterburnerIdea afterburner = new();
    public GotoBehavior? approach;
    public Pub.AI.DirectiveDockOp op = new();
    public int dock_state;
    public Watcher<IObjRW> target = new();
    public uint dock_flags;
    public int port;
    public bool port_fixed;
    public byte[] unknown335 = new byte[3];
    public float approach_distance;
    public float arrive_distance;
    public float wait_time;
    public bool straight_in;
    public byte[] unknown345 = new byte[3];
    public ICRSplineSegment path = new();
    public IObjRW? dock_object;
    public Vector dock_dir;
    public bool docked;
    public bool left_lane;
    public bool requested;
    public bool disabled;
    public DockBehavior.Waypoint enter = new();
    public DockBehavior.Waypoint approach_point = new();
    public Vector dock_pos;
    public float port_radius;
    public Matrix3 dock_orient;
    public Vector mount_offset;
    public int dock_index;
    public TERMINAL_TYPE terminal;
    public Vector formation_offset;
    public PaceKeeper pace = new();
    public float max_speed;

    protected override void Destruct()
    {
        pace.Delete();
        target.Delete();
        spline.Delete();
        face.Delete();
        move.Delete();
        base.Destruct();
    }
}

public partial interface DirectionPicker
{
    DirectionPicker_State DirectionPicker_state { get; }

    ref int last => ref DirectionPicker_state.last;

    ref float[] weight => ref DirectionPicker_state.weight;
}

public partial class DirectionPicker_State
{
    public DirectionPicker_State()
    {
        weight[0] = 1.0f;
        weight[1] = 1.0f;
        weight[2] = 1.0f;
        weight[3] = 1.0f;
        last = 0;
    }

    public int last;
    public float[] weight = new float[4];
}

public partial class DodgeIdea : BaseIdea, DirectionPicker
{
    public Watcher<IObjRW> threat = new();
    public bool has_threat;
    public float interval_time;
    public float interval_variance;
    public float cone_angle;
    public float cone_angle_variance;
    public float waggle_axis_cone_angle;
    public float roll_angle;
    public float distance;
    public float distance_factor;
    public float distance_variance;
    public Vector dodge_direction;
    public bool has_direction;
    public Matrix3 orientation;
    public float timer;
    public float turn_throttle;
    public float throttle;
    public bool use_axis;
    public Vector axis_origin;
    public Vector axis;
    public int style;
    public Vector slide_direction;
    public float unknownC4;
    public float slide_throttle;
    public Vector corkscrew_throttle;
    public bool roll_flip;
    public bool unknownD9;
    public bool afterburner;
    public float speed_factor;

    public DirectionPicker_State DirectionPicker_state { get; } = new();

    protected virtual void Destruct()
    {
        threat.Delete();
    }

    public void Delete() => Destruct();
}

public partial class BreakAwayIdea : BaseIdea, DirectionPicker
{
    public Watcher<IObjRW> target = new();
    public bool is_threat;
    public int style;
    public float break_distance;
    public bool unknown3C;
    public float throttle;
    public bool unknown44;
    public float reverse_time;
    public float attempt_reverse_time;
    public float reverse_timer;
    public float reverse_distance;
    public float max_reverse_time;
    public bool reversing;
    public Matrix3 orientation;
    public float timer;
    public float interval_time;
    public float afterburner_delay;
    public float afterburner_timer;
    public float turn_throttle;
    public float roll_throttle;

    public DirectionPicker_State DirectionPicker_state { get; } = new();

    protected virtual void Destruct()
    {
        target.Delete();
    }

    public void Delete() => Destruct();
}

public partial class DodgeMissileIdea : BaseIdea
{
    public Watcher<IObjRW> missile = new();
    public int style;

    protected virtual void Destruct()
    {
        missile.Delete();
    }

    public void Delete() => Destruct();
}

public partial class IdleIdea : BaseIdea
{
}

public partial class BuzzBehavior : Behavior
{
    public const int HEAD_TOWARD = 0;
    public const int PASS_BY = 1;
    public const int HEAD_AWAY = 2;

    public MoveIdea move = new();
    public FaceIdea face = new();
    public AfterburnerIdea afterburner = new();
    public DodgeIdea dodge = new();
    public BreakAwayIdea break_away = new();
    public Vector unknown2F4;
    public float unknown300;
    public bool unknown304;
    public float fly_along_timer;
    public float fly_along_time;
    public float aligned_timer;
    public float afterburner_delay;
    public int buzz_state;
    public int head_toward_style;
    public int pass_by_style;
    public float head_toward_distance;
    public float unknown328;
    public float pass_by_distance;
    public float unknown330;
    public float pass_by_time;
    public float pass_by_timer;
    public float head_away_time;
    public float head_away_timer;
    public float fly_along_distance;
    public float roll_throttle;
    public float engine_throttle;
    public float turn_throttle;

    protected override void Destruct()
    {
        break_away.Delete();
        dodge.Delete();
        face.Delete();
        move.Delete();
        base.Destruct();
    }
}

public partial class FreeFlightBehavior : GotoBehavior
{
    public override int check(float arg0)
    {
        return 1;
    }

    public bool unknown3FC;
}

public partial class FleeBehavior : Behavior
{
    public override bool init(IObjRW? owner, IBehaviorManager? mgr, PilotState? state)
    {
        return base.init(owner, mgr, state);
    }

    public bool started;
    public int reason;
    public int destination;
    public bool with_leader;
    public GotoBehavior? go;
    public DockBehavior? dock;
    public Behavior? formation;
    public bool resume;
    public Pub.AI.DirectiveGotoOp saved_goto = new();
    public Pub.AI.DirectiveDockOp saved_dock = new();
}

public partial class EvadeBehavior : Behavior
{
    public const int NONE = 0;
    public const int DODGE = 1;
    public const int BREAK = 2;
    public const int FORMATION = 3;
    public const int MISSILE = 4;

    public override void object_destroyed(uint id)
    {
        if (threat.get() != null && threat.get().get_id() == id)
        {
            threat.set(null);
        }
    }

    public override IObjRW? get_target()
    {
        return threat.get();
    }

    public int mode;
    public DodgeIdea dodge = new();
    public BreakAwayIdea break_away = new();
    public DodgeMissileIdea dodge_missile = new();
    public FaceIdea face = new();
    public AfterburnerIdea afterburner = new();
    public Watcher<IObjRW> threat = new();
    public float dodge_time;
    public float break_time;
    public float timer;
    public bool forced;
    public bool dodge_more;
    public bool no_dodge;
    public bool no_break;
    public float dodge_ahead_cos;
    public float threat_ahead_cos;

    protected override void Destruct()
    {
        threat.Delete();
        face.Delete();
        dodge_missile.Delete();
        break_away.Delete();
        dodge.Delete();
        base.Destruct();
    }
}

public partial class DrasticEvadeBehavior : Behavior
{
    public override bool init(IObjRW? owner, IBehaviorManager? mgr, PilotState? state)
    {
        return base.init(owner, mgr, state);
    }

    public float timer;
    public float time;
    public Vector nudge;
    public int evade_type;
}

public partial class FaceBehavior : Behavior
{
    public override void update_afterburner(bool arg0)
    {
    }

    public override void object_destroyed(uint id)
    {
        if (target.get() != null && target.get().get_id() == id)
        {
            target.set(null);
        }
    }

    public override IObjRW? get_target()
    {
        return target.get();
    }

    public int face_type;
    public Watcher<IObjRW> target = new();
    public Matrix3 orientation;
    public Vector position;
    public MoveIdea move = new();
    public FaceIdea face = new();
    public AfterburnerIdea afterburner = new();
    public bool turning;
    public Vector turn;
    public bool kill_engine;
    public bool engine_kill;
    public float engine_kill_timer;
    public float turn_speed;
    public float unknown1D0;
    public bool throttle_changed;
    public float afterburner_timer;

    protected override void Destruct()
    {
        face.Delete();
        move.Delete();
        target.Delete();
        base.Destruct();
    }
}

public partial class TrailBehavior : Behavior
{
    public MatchThrottle2Idea match = new();
    public FaceIdea face = new();
    public MoveIdea move = new();
    public AfterburnerIdea afterburner = new();
    public Watcher<IObjRW> target = new();
    public uint target_id;
    public bool has_directive;
    public float trail_offset;
    public float trail_distance;
    public bool locked;
    public float lock_cos;
    public float break_timer;
    public float lock_timer;
    public float break_time;
    public float unknown200;
    public float min_no_lock_time;
    public float break_roll_throttle;
    public bool break_afterburner;
    public float max_turn_throttle;
    public bool was_locked;
    public float sights_timer;
    public float sights_time;
    public float unknown220;
    public float unknown224;
    public float unknown228;
    public bool turning;
    public Vector turn;
    public bool facing;
    public float unknown240;
    public float catch_up_distance;

    protected override void Destruct()
    {
        target.Delete();
        move.Delete();
        face.Delete();
        match.Delete();
        base.Destruct();
    }
}

public partial class IdleBehavior : Behavior
{
    public IdleIdea idle = new();
}

public partial class LaunchBehavior : Behavior
{
    public MoveIdea move = new();
    public FaceIdea face = new();
    public int launch_state;
    public Watcher<IObjRW> @base = new();
    public uint system;
    public uint dock_flags;
    public int port;
    public bool aligned;
    public float wait_time;
    public float wait_timer;
    public float timer;
    public float max_time;
    public Vector approach;
    public Csys outer = new();
    public Csys middle = new();
    public Csys inner = new();
    public float speed_limit;
    public bool throttle_out;
    public bool turn_round;

    protected override void Destruct()
    {
        @base.Delete();
        face.Delete();
        move.Delete();
        base.Destruct();
    }
}

public partial class InstantTradeLaneBehavior : Behavior, IObjAffect.RequestCB
{
    public void cancel_request()
    {
        if (requested || granted)
        {
            uint id = ring.get_id();
            owner.request_cancel(2, id, 0);
            requested = false;
            granted = false;
        }
    }

    public int itl_state;
    public IObjRW? ring;
    public IObjRW? next_ring;
    public Vector lane_pos;
    public Vector lane_dir;
    public bool in_lane;
    public bool requested;
    public bool granted;
    public float position;
}

public abstract partial class BaseFollowerBehavior : Behavior
{
    public abstract override int check(float arg0);

    public abstract override bool set_directive(Pub.AI.BaseOp? op);

    public abstract void fly_to_leader();

    public abstract Vector get_leader_offset();

    public Watcher<IObjRW> leader = new();
    public MatchThrottle2Idea match = new();
    public FaceIdea face = new();
    public MoveIdea move = new();
    public BreakAwayIdea break_away = new();
    public AfterburnerIdea afterburner = new();
    public DockBehavior? dock;
    public GotoBehavior? go;
    public bool left_lane;
    public bool in_lane;
    public bool docking;
    public bool catch_up;
    public bool going;
    public new bool finished;
    public int unknown288;
    public bool keep_throttle;
    public Vector offset;
    public int unknown29C;

    protected override void Destruct()
    {
        break_away.Delete();
        move.Delete();
        face.Delete();
        match.Delete();
        leader.Delete();
        base.Destruct();
    }
}

public partial class FormationBehavior : BaseFollowerBehavior
{
    public float distance;
    public float cruise_distance;
    public bool turning;
    public Vector turn;
}

public partial class LargeShipBehavior : Behavior
{
    public float weapon_range;
    public MoveIdea move = new();
    public FaceIdea face = new();
    public float move_timer;
    public float hold_timer;
    public Vector goal;
    public byte[] unknown17C = new byte[4];

    protected override void Destruct()
    {
        face.Delete();
        move.Delete();
        base.Destruct();
    }
}

public partial class CruiseBehavior : Behavior
{
    public override bool init(IObjRW? owner, IBehaviorManager? mgr, PilotState? state)
    {
        return base.init(owner, mgr, state);
    }
}

public partial class StrafeBehavior : Behavior
{
    protected bool can_strafe(IObjRW? target)
    {
        if ((TurnHelper.get_dock_flags(target) & (OBJ_FIGHTER | OBJ_FREIGHTER | OBJ_GUNBOAT)) != 0)
        {
            return false;
        }
        if ((state.info.get_type() & (OBJ_FIGHTER | OBJ_FREIGHTER | OBJ_GUNBOAT)) == 0)
        {
            return false;
        }
        if (target.get_velocity().MagnitudeSquared() > 400.0f)
        {
            return false;
        }
        return true;
    }

    public float turn_distance;
    public float unknown030;
    public float run_away_distance;
    public Vector run_away_dir;
    public float front;
    public int strafe_state;
    public Vector strafe_pos;
    public float attack_throttle;
    public float turn_throttle;
    public int unknown060;
    public bool unknown064;
    public int unknown068;
    public int unknown06C;
    public MoveIdea move = new();
    public FaceIdea face = new();
    public AfterburnerIdea afterburner = new();

    protected override void Destruct()
    {
        face.Delete();
        move.Delete();
        base.Destruct();
    }
}

public partial class GuideBehavior : Behavior
{
    public override IObjRW? get_target()
    {
        return target.get();
    }

    public Watcher<IObjRW> target = new();
    public float range;
    public bool lead;
    public float min_range;
    public float max_range;
    public float follow_range;
    public Vector goal;
    public float arrive_range;
    public float closing;
    public float angle;
    public GotoBehavior? go;
    public FollowBehavior? follow;
    public Pub.AI.DirectiveGotoOp goto_op = new();
    public Pub.AI.DirectiveFollowOp follow_op = new();
    public Watcher<IObjRW> goal_object = new();
    public float period;
    public float period_timer;
    public float last_distance;
    public float unknown110;
    public float min_closing;
    public float max_closing;
    public float max_angle;
    public bool leading;

    protected override void Destruct()
    {
        goal_object.Delete();
        target.Delete();
        base.Destruct();
    }
}

public partial class LootBehavior : Behavior
{
    public partial class Loot
    {
        public void clear()
        {
            @object.set(null);
            directed = false;
        }

        public Watcher<IObjRW> @object = new();
        public bool directed;

        protected virtual void Destruct()
        {
            @object.Delete();
        }

        public void Delete() => Destruct();
    }

    public bool is_wanted(uint good)
    {
        for (int i = 0; i < state.personality.job.wanted_good_count; i++)
        {
            if (state.personality.job.wanted_goods[i] == good)
            {
                return true;
            }
        }
        return false;
    }

    public MoveIdea move = new();
    public FaceIdea face = new();
    public bool has_tractor;
    public float tractor_range;
    public bool unknown16C;
    public float unknown170;
    public LootBehavior.Loot loot = new();

    protected override void Destruct()
    {
        loot.Delete();
        face.Delete();
        move.Delete();
        base.Destruct();
    }
}

public partial class FollowBehavior : BaseFollowerBehavior
{
    public float distance;
    public bool in_range;
    public float offset_length;
    public float unknown2AC;
    public float lead_time;
    public float max_range;
    public float range_margin;
}

public partial class DelayBehavior : Behavior
{
    public IdleIdea idle = new();
    public float delay;
    public float elapsed;
}

public partial class BaseIdea
{
}

public static partial class Globals
{
    public static float random_range(float lo, float hi)
    {
        return (hi - lo) * (CRuntime.rand() * (1.0f / 32768.0f)) + lo;
    }

    public static PilotState? GetPilotState(IBehaviorManager? mgr)
    {
        return (PilotState?)mgr.sys;
    }

    public const uint DOCKABLE_TYPES = 6295008;

    public static void clamp(ref float value, float lo, float hi)
    {
        float at_least = value < lo ? lo : value;
        value = hi < at_least ? hi : at_least;
    }

    public static void turn_input(IBehaviorManager? mgr, in Vector dir, ref Vector turn)
    {
        turn.X = -dir.Y;
        turn.Y = -dir.X;
        turn.Z = 0.0f;
        float sensitivity = mgr.get_turn_sensitivity();
        if (sensitivity > 0.0)
        {
            float scale = 1.0f / sensitivity;
            turn.X *= scale;
            turn.Y *= scale;
        }
        clamp(ref turn.X, -1.0f, 1.0f);
        clamp(ref turn.Y, -1.0f, 1.0f);
    }

    public static void copy_op(Pub.AI.DirectiveDockOp to, Pub.AI.DirectiveDockOp from)
    {
        to.type = from.type;
        to.fireWeapons = from.fireWeapons;
        to.target = from.target;
        to.directionRing = from.directionRing;
        to.useIndex = from.useIndex;
        to.index = from.index;
        to.paceObject = from.paceObject;
        to.paceNearDistance = from.paceNearDistance;
        to.paceFarDistance = from.paceFarDistance;
        to.paceSpeedRatio = from.paceSpeedRatio;
    }

    public static void copy_op(Pub.AI.DirectiveFollowOp to, Pub.AI.DirectiveFollowOp from)
    {
        to.type = from.type;
        to.fireWeapons = from.fireWeapons;
        to.target = from.target;
        to.distance = from.distance;
        to.offset = from.offset;
        to.maxRange = from.maxRange;
    }

    public static void copy_op(Pub.AI.DirectiveGotoOp to, Pub.AI.DirectiveGotoOp from)
    {
        to.type = from.type;
        to.fireWeapons = from.fireWeapons;
        to.gotoType = from.gotoType;
        to.position = from.position;
        to.target = from.target;
        global::System.Array.Copy(from.spline.points, to.spline.points, 4);
        to.range = from.range;
        to.thrust = from.thrust;
        to.keepMoving = from.keepMoving;
        to.unknown59 = from.unknown59;
        to.forceCruise = from.forceCruise;
        to.noCruise = from.noCruise;
        to.paceObject = from.paceObject;
        to.paceNearDistance = from.paceNearDistance;
        to.paceFarDistance = from.paceFarDistance;
        to.paceSpeedRatio = from.paceSpeedRatio;
        to.noAvoidance = from.noAvoidance;
    }
}
