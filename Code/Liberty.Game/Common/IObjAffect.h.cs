global using static Liberty.Game.Common.FORMATION_RTYPE;

namespace Liberty.Game.Common;

public enum FORMATION_RTYPE
{
}

public partial interface IObjAffect
{
    public partial interface RequestCB
    {
        bool response(uint type, uint response, uint param);
    }

    int set_throttle(float throttle);

    int set_axis_throttle(in Vector throttle);

    int set_nudge_vec(in Vector nudge);

    int set_strafe_dir(StrafeDir direction);

    FORMATION_RTYPE set_formation_leader(IObjRW? leader);

    FORMATION_RTYPE set_formation_offset(in Vector offset);

    FORMATION_RTYPE add_formation_follower(IObjRW? follower);

    FORMATION_RTYPE remove_formation_follower(IObjRW? follower);

    int get_formation_follower_count();

    FORMATION_RTYPE set_follow_leader(IObjRW? leader);

    FORMATION_RTYPE set_follow_offset(in Vector offset);

    FORMATION_RTYPE add_follow_follower(IObjRW? follower);

    FORMATION_RTYPE remove_follow_follower(IObjRW? follower);

    int fire_weapons(global::System.ReadOnlySpan<ushort> guns, uint count, in Vector target, int client);

    int jettison_cargo(ushort id, uint count, uint client);

    int tractor_objects(ushort tractor, StdVector<IObjRW?> objects, int client);

    int tractor_single(ushort tractor, IObjRW? @object, int client);

    int set_gun_target(ushort gun, IObjRW? target, ushort sub_obj, int client);

    int set_target(IObjRW? target, ushort sub_obj, int client);

    int toggle_item(ushort id, bool on, int client);

    int toggle_cruise(bool on, bool disrupted, int client);

    int toggle_thrusters(bool on, int client);

    int use_item(ushort id, uint count, int client);

    int request_event(uint type, uint target, uint param, uint unknown, IObjAffect.RequestCB? callback);

    int request_cancel(uint type, uint target, uint unknown);

    int go_tradelane(IObjInspect? entrance, IObjInspect? exit, bool instant, float position);

    int stop_tradelane();

    int request_dock_cancel(uint target, uint unknown);

    int instant_dock(uint target);

    int send_message(uint message);
}
