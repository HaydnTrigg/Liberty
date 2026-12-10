
namespace Liberty.Game.Common;

public abstract partial class IObjRW : IObjInspect, IObjAffect, Watchable
{
    public Watchable_State Watchable_state { get; } = new();

    public abstract int set_throttle(float throttle);

    public abstract int set_axis_throttle(in Vector throttle);

    public abstract int set_nudge_vec(in Vector nudge);

    public abstract int set_strafe_dir(StrafeDir direction);

    public abstract FORMATION_RTYPE set_formation_leader(IObjRW? leader);

    public abstract FORMATION_RTYPE set_formation_offset(in Vector offset);

    public abstract FORMATION_RTYPE add_formation_follower(IObjRW? follower);

    public abstract FORMATION_RTYPE remove_formation_follower(IObjRW? follower);

    public abstract int get_formation_follower_count();

    public abstract FORMATION_RTYPE set_follow_leader(IObjRW? leader);

    public abstract FORMATION_RTYPE set_follow_offset(in Vector offset);

    public abstract FORMATION_RTYPE add_follow_follower(IObjRW? follower);

    public abstract FORMATION_RTYPE remove_follow_follower(IObjRW? follower);

    public abstract int fire_weapons(global::System.ReadOnlySpan<ushort> guns, uint count, in Vector target, int client);

    public abstract int jettison_cargo(ushort id, uint count, uint client);

    public abstract int tractor_objects(ushort tractor, StdVector<IObjRW?> objects, int client);

    public abstract int tractor_single(ushort tractor, IObjRW? @object, int client);

    public abstract int set_gun_target(ushort gun, IObjRW? target, ushort sub_obj, int client);

    public abstract int set_target(IObjRW? target, ushort sub_obj, int client);

    public abstract int toggle_item(ushort id, bool on, int client);

    public abstract int toggle_cruise(bool on, bool disrupted, int client);

    public abstract int toggle_thrusters(bool on, int client);

    public abstract int use_item(ushort id, uint count, int client);

    public abstract int request_event(uint type, uint target, uint param, uint unknown, IObjAffect.RequestCB? callback);

    public abstract int request_cancel(uint type, uint target, uint unknown);

    public abstract int go_tradelane(IObjInspect? entrance, IObjInspect? exit, bool instant, float position);

    public abstract int stop_tradelane();

    public abstract int request_dock_cancel(uint target, uint unknown);

    public abstract int instant_dock(uint target);

    public abstract int send_message(uint message);
}
