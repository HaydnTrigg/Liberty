global using static Liberty.Game.Common.EquipmentValType;
global using static Liberty.Game.Common.StrafeDir;
global using static Liberty.Game.Common.TERMINAL_TYPE;

namespace Liberty.Game.Common;

public enum StrafeDir
{
}

public enum TERMINAL_TYPE
{
    TERMINAL_NONE = 0,
    TERMINAL_BERTH = 1,
    TERMINAL_UNNAMED_2 = 2,
    TERMINAL_MOOR_SMALL = 3,
    TERMINAL_MOOR_MEDIUM = 4,
    TERMINAL_MOOR_LARGE = 5,
    TERMINAL_RING = 6,
    TERMINAL_JUMP = 7,
    TERMINAL_AIRLOCK = 8,
}

public enum EquipmentValType
{
}

public static partial class IObject
{
    public enum ThrustEquipType
    {
        ThrustEquipType_Normal = 1,
        ThrustEquipType_Thruster = 2,
        ThrustEquipType_Nudge = 3,
        ThrustEquipType_Cruise = 4,
    }
}

public partial class EquipmentVal
{

    public float f;
    public int i;
    public uint u;
    public bool b;
}

public abstract partial class IObjInspect
{
    public abstract partial class CargoEnumerator
    {
        public abstract bool cargo(ushort id, Archetype.Equipment? archetype, uint count);
    }

    public abstract partial class SubtargetEnumerator
    {
        public abstract bool equipment(ushort id, uint type);

        public abstract bool collision_group(ushort id, uint type);
    }

    public abstract ref readonly Vector get_position();

    public abstract Vector get_velocity();

    public abstract Vector get_angular_velocity();

    public abstract ref readonly Matrix3 get_orientation();

    public abstract ref readonly Transform get_transform();

    public abstract Vector get_center_of_mass();

    public abstract int get_sub_obj_center_of_mass(ushort sub_obj, ref Vector center);

    public abstract int get_index();

    public abstract uint get_id();

    public abstract int get_good_id(ref uint good);

    public abstract int get_archetype_extents(ref Vector min, ref Vector max);

    public abstract int get_physical_radius(ref float radius, ref Vector center);

    public abstract float get_mass();

    public abstract bool is_targetable();

    public abstract bool is_dying();

    public abstract int get_status(ref float hit_pts);

    public abstract int get_status(ref float hit_pts, ref float max_hit_pts);

    public abstract int get_shield_status(ref float health, ref bool online);

    public abstract int get_shield_status(ref float health, ref float max_health, ref bool online);

    public abstract int get_throttle(ref float throttle);

    public abstract int get_axis_throttle(ref Vector throttle);

    public abstract int get_nudge_vec(ref Vector nudge);

    public abstract int get_strafe_dir(ref StrafeDir direction);

    public abstract int is_cruise_active(ref bool active);

    public abstract int is_cruise_active(ref bool active, ref bool charging);

    public abstract int are_thrusters_active(ref bool active);

    public abstract int get_attitude_towards(ref float attitude, IObjInspect? other);

    public abstract int get_attitude_towards_symmetrical(ref float attitude, IObjInspect? other, ref float other_attitude);

    public abstract int get_reputation(ref float feeling, uint group);

    public abstract int get_target(ref IObjRW? target);

    public abstract int get_subtarget(ref ushort sub_obj);

    public abstract int get_subtarget_center_of_mass(ref Vector center);

    public abstract int get_rank(ref uint rank);

    public abstract int get_affiliation(ref uint group);

    public abstract int get_type(ref uint type);

    public abstract int get_base(ref uint @base);

    public abstract int get_dock_target(ref uint target);

    public abstract int get_power(ref float power);

    public abstract int get_zone_props(ref uint properties);

    public abstract float get_scanner_interference();

    public abstract int get_hold_left(ref float volume);

    public abstract int enumerate_cargo(IObjInspect.CargoEnumerator? enumerator);

    public abstract int get_data(ref object? data);

    public abstract int get_formation_offset(ref Vector offset);

    public abstract int get_formation_leader(ref IObjRW? leader);

    public abstract int get_follow_offset(ref Vector offset);

    public abstract int get_follow_leader(ref IObjRW? leader);

    public abstract bool is_player();

    public abstract int get_hardpoint(string? name, ref Vector position, ref Matrix3 orientation);

    public abstract bool has_dock_hardpoints();

    public abstract int get_dock_hardpoints(int index, ref TERMINAL_TYPE type, ref Transform dock, ref Transform approach1, ref Transform approach2, ref float radius);

    public abstract float get_time_to_accelerate(float from, float to, float drag, IObject.ThrustEquipType thrust);

    public abstract float get_distance_travelled(float from, float to, float drag, IObject.ThrustEquipType thrust);

    public abstract float get_projected_throttle(float speed, IObject.ThrustEquipType thrust);

    public abstract float get_speed(float throttle, IObject.ThrustEquipType thrust);

    public abstract float get_initial_speed_to_coast_distance(float distance, bool cruise);

    public abstract float get_time_to_accelerate_angularly(float arg0, float arg1, float arg2, float arg3);

    public abstract float get_time_to_accelerate_angularly(float arg0, float arg1, float arg2);

    public abstract float get_angular_distance_travelled(float arg0, float arg1, float arg2, float arg3);

    public abstract float get_angular_distance_travelled(float arg0, float arg1, float arg2);

    public abstract float get_angular_speed_XY(float arg0, float arg1);

    public abstract float get_angular_speed_Z(float arg0);

    public abstract float get_projected_axis_throttle_XY(float arg0);

    public abstract float get_projected_axis_throttle_Z(float arg0);

    public abstract float get_max_bank_angle();

    public abstract int get_scanlist(ref ScanList? list, uint types, bool all);

    public abstract int get_tgt_lead_fire_pos(ushort gun, ref Vector position);

    public abstract int is_pointing_at(ref bool pointing, ushort gun, float tolerance);

    public abstract int can_point_at(ref bool can, ushort gun, in Vector position, float tolerance);

    public abstract int find_equipment(global::System.Span<ushort> ids, uint max_ids, uint types);

    public abstract int get_equipment_status(EquipStatus status, ushort id);

    public abstract int get_equipment_val(EquipmentVal value, ushort id, EquipmentValType type, float time);

    public abstract int scan_cargo(IObjRW? scanner, EquipDescVector cargo);

    public abstract int enumerate_subtargets(IObjInspect.SubtargetEnumerator? enumerator);

    public abstract int get_lane_direction(in Transform transform, ref bool forward);

    public abstract int get_ring_side(in Transform transform, ref bool side);

    public abstract int traverse_rings(ref uint ring, bool forward);

    public abstract int is_using_tradelane(ref bool using_lane);

    public abstract int get_lane_start(IObjInspect? lane, ref IObjInspect? start, ref Vector position, ref Vector direction);

    public abstract bool generate_follow_offset(IObjInspect? leader, ref Transform offset);

    public abstract int get_atmosphere_range(ref float range);

    public abstract int get_toughness();

    public abstract int get_behavior_id();

    public abstract int get_formation_followers(global::System.Span<IObjRW?> followers, uint max_followers);

    public abstract CObject? cobject();
}
