using System.Collections.Generic;

namespace Liberty.Game.Common;

public abstract partial class IObjRW : IObjInspect, Watchable
{
    public Watchable_State Watchable_state { get; } = new();

    public abstract void set_throttle(float throttle);

    public abstract void set_axis_throttle(in Vector throttle);

    public abstract void set_nudge_vec(in Vector nudge);

    public abstract void set_strafe_dir(StrafeDir direction);

    public abstract void set_formation_leader(IObjRW? leader);

    public abstract void set_formation_offset(in Vector offset);

    public abstract void add_formation_follower(IObjRW? follower);

    public abstract void remove_formation_follower(IObjRW? follower);

    public abstract int get_formation_follower_count();

    public abstract void set_follow_leader(IObjRW? leader);

    public abstract void set_follow_offset(in Vector offset);

    public abstract void add_follow_follower(IObjRW? follower);

    public abstract void remove_follow_follower(IObjRW? follower);

    public abstract void fire_weapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, int client);

    public abstract void jettison_cargo(ushort id, uint count, uint client);

    public abstract void tractor_objects(ushort tractor, List<IObjRW> objects, int client);

    public abstract int tractor_single(ushort tractor, IObjRW? @object, int client);

    public abstract void set_gun_target(ushort gun, IObjRW? target, ushort sub_obj, int client);

    public abstract void set_target(IObjRW? target, ushort sub_obj, int client);

    public abstract void toggle_item(ushort id, bool on, int client);

    public abstract void toggle_cruise(bool on, bool disrupted, int client);

    public abstract void toggle_thrusters(bool on, int client);

    public abstract int use_item(ushort id, uint count, int client);

    public abstract void request_event(uint type, uint target, uint param, bool noTimeout, IObjAffect.RequestCB? callback);

    public abstract void request_cancel(uint type, uint target, uint param);

    public abstract int go_tradelane(IObjInspect? entrance, IObjInspect? exit, bool instant);

    public abstract void stop_tradelane();

    public abstract void request_dock_cancel(uint target);

    public abstract void instant_dock(uint target);

    public abstract void send_message(uint message);
}
