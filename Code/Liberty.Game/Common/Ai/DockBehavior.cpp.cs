
namespace Liberty.Game.Common;
using static Liberty.Game.Common.DockBehavior_cpp;

public partial class PaceKeeper
{
    public PaceKeeper()
    {
        near_distance = far_distance = 0.0f;
        @object.set(null);
    }

    public void init(PilotState? state, IObjRW? obj, float near_dist, float far_dist, float ratio)
    {
        near_distance = near_dist;
        far_distance = far_dist;
        @object.set(obj);
        zone = 0;
        last_zone = 0;
        if (@object.get() is IObjRW o)
        {
            if (ratio > 0.0)
            {
                speed_ratio = ratio;
            }
            else
            {
                speed_ratio = TurnHelper.get_speed(state.ship.get(), 1.0f, 4) / TurnHelper.get_speed(o, 1.0f, 1);
            }
            if (speed_ratio < 1.0f)
            {
                speed_ratio = 1.0f;
            }
        }
    }

    public uint get_object_id()
    {
        IObjRW? o = @object.get();
        return o != null ? o.get_id() : 0;
    }

    public float get_far_distance(bool cruise)
    {
        return cruise ? far_distance * speed_ratio : far_distance;
    }

    public float get_near_distance(bool cruise)
    {
        return cruise ? near_distance * speed_ratio : near_distance;
    }

    public void update(PilotState? state, in Vector pos)
    {
        IObjRW? o = @object.get();
        if (o == null)
        {
            return;
        }

        last_zone = zone;
        Vector d = o.get_position() - pos;
        float clearance = TurnHelper.get_clearance(state.info, pos);
        zone = 0;
        if (clearance > d.Magnitude())
        {
            zone = 1;
        }

        float distance = TurnHelper.get_distance(state.info, @object.get());
        bool cruise = false;
        @object.get().is_cruise_active(ref cruise);
        if (distance <= get_near_distance(cruise) - 50.0f)
        {
            zone |= 2;
        }
        else if (distance <= get_near_distance(cruise) + 50.0f)
        {
            zone |= last_zone;
        }
        if (distance <= get_far_distance(cruise) - 50.0f)
        {
            zone |= 4;
        }
        else if (distance <= get_far_distance(cruise) + 50.0f)
        {
            zone |= last_zone;
        }
    }

    public float get_speed(IObjRW? self, PilotState? state, int thrust_type, float throttle)
    {
        float speed = 0.0f;
        if (@object.get() != null)
        {
            float t = thrust_type == 1 ? throttle : 1.0f;
            float own = TurnHelper.get_speed(self, t, thrust_type);
            if ((zone & 3) == 0)
            {
                if ((zone & 4) != 0)
                {
                    float f = 1.0f - (TurnHelper.get_distance(state.info, @object.get()) - near_distance) /
                        (far_distance - near_distance);
                    speed = TurnHelper.get_speed(@object.get(), 1.0f, thrust_type) * f * f;
                    if (speed < 10.0f)
                    {
                        speed = 0.0f;
                    }
                }
            }
            else
            {
                speed = TurnHelper.get_speed(@object.get(), 1.0f, thrust_type);
            }
            if (speed > own)
            {
                speed = own;
            }
        }
        return speed;
    }

    public void report(PilotState? state, IBehaviorManager? mgr, in Vector pos)
    {
        IObjRW? o = @object.get();
        if (o == null)
        {
            return;
        }

        if ((last_zone & 4) != 0 && (last_zone & 2) == 0 && (zone & 2) != 0)
        {
            mgr.pace_event(state.info.ship.get_id(), o.get_id(), 1, pos);
        }
        else if ((last_zone & 4) == 0 && (zone & 4) != 0)
        {
            mgr.pace_event(state.info.ship.get_id(), o.get_id(), 2, pos);
        }
        else if ((last_zone & 4) != 0 && (zone & 4) == 0)
        {
            mgr.pace_event(state.info.ship.get_id(), o.get_id(), 3, pos);
        }
    }
}

public partial class DockBehavior
{
    public DockBehavior(int type) : base(type)
    {
        dock_state = 0;
        dock_flags = 0;
        disabled = false;
    }

    public override IObjRW? get_target()
    {
        return target.get();
    }

    public override IObjRW? get_target2()
    {
        return target.get();
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            docked = false;
            disabled = false;
            move.init(owner, state, m);
            move.set_mode(0);
            afterburner.init(owner, state, m);
            face.init(owner, state, m);
            spline.init(owner, state, m);
            formation_offset = default;
            directed = false;
            Vector mount = default;
            if (owner.get_hardpoint("hpmount", ref mount, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Matrix3>()) == 0)
            {
                ref readonly Matrix3 orientation = ref state.info.get_orientation();
                Vector relative = mount - state.info.get_center();
                mount_offset = Matrix3.TransposeMultiply(orientation, relative);
            }
            else
            {
                mount_offset = new Vector(0.0f, 0.0f, 0.0f);
            }
        }
        return ok;
    }

    public override bool set_directive(Pub.AI.BaseOp? directive)
    {
        copy_op(op, (Pub.AI.DirectiveDockOp)directive);
        dock_state = 0;
        dock_flags = 0;
        target.set(state.surroundings.find(op.target));
        if (target.get() != null)
        {
            if (state.surroundings.get_dock_parent(target.get()) is IObjRW parent)
            {
                target.set(parent);
            }
            dock_flags = TurnHelper.get_dock_flags(target.get());
            dock_object = state.surroundings.find(op.directionRing);
            port_fixed = op.useIndex;
            port_radius = -1.0f;
            if (port_fixed)
            {
                dock_index = port = op.index;
                get_dock_points();
            }
            else
            {
                terminal = TERMINAL_NONE;
                port = -1;
            }
            pace.init(state, state.surroundings.find(op.paceObject), op.paceNearDistance, op.paceFarDistance, op.paceSpeedRatio);
            finished = false;
            directed = true;
        }
        else
        {
            finished = true;
            directed = false;
        }
        return true;
    }

    public bool get_directive(Pub.AI.DirectiveDockOp @out)
    {
        copy_op(@out, op);
        return directed;
    }

    public override int evaluate(float arg0)
    {
        return set_status(directed ? 1 : 2);
    }

    protected bool can_dock_with(IObjRW? obj)
    {
        uint type = 0;
        obj.get_type(ref type);
        if ((type & DOCKABLE_TYPES) != 0)
        {
            if ((type & (OBJ_JUMP_HOLE | OBJ_TRADELANE_RING | OBJ_JUMP_GATE)) != 0)
            {
                return true;
            }
            if ((type & (OBJ_DOCKING_RING | OBJ_STATION)) == 0)
            {
                return false;
            }
            return obj.has_dock_hardpoints();
        }
        if ((type & (OBJ_MOON | OBJ_PLANET)) != 0)
        {
            uint @base = 0;
            obj.get_base(ref @base);
            if (@base != 0 && state.surroundings.get_dock_parent(obj) != null)
            {
                return true;
            }
        }
        return false;
    }

    public override int check(float arg0)
    {
        if (docked)
        {
            return 1;
        }

        IObjRW? t = null;
        owner.get_target(ref t);
        if (t != null && can_dock_with(t))
        {
            if (is_alive(t) && t.get_velocity().MagnitudeSquared() < DOCK_TARGET_SPEED_SQUARED)
            {
                return 1;
            }
        }
        return 2;
    }

    public override void activate()
    {
        left_lane = false;
        requested = false;
        disabled = false;
        approach = null;
        base.activate();
        if (target.get() == null)
        {
            set_dock_state(13);
            return;
        }

        dock_index = -1;
        straight_in = false;
        arrive_distance = TurnHelper.get_stop_distance(owner, TurnHelper.get_speed(owner, 1.0f, 1)) * 1.4f;
        set_avoidance(true, 3);
        if ((dock_flags & OBJ_TRADELANE_RING) != 0)
        {
            IObjInspect? start = dock_object;
            owner.get_lane_start(target.get(), ref start, ref approach_point.pos, ref dock_dir);
            dock_object = (IObjRW?)start;
            approach_point.orient = LookMatrixYup(dock_dir);
            move.set_target_object(target.get().get_id());
        }
        else if ((dock_flags & OBJ_JUMP_GATE) != 0)
        {
            dock_index = 0;
            get_dock_points();
        }

        if (owner.is_player() &&
            !((target.get().get_position() - owner.get_position()).MagnitudeSquared() < RANGE_SQUARED))
        {
            owner.request_dock_cancel(0, 0);
            set_dock_state(13);
        }
        else
        {
            set_dock_state(1);
        }
        move.set_approach(new Vector(0.0f, 0.0f, 0.0f));
        move.set_turn_rate(MathConstants.Pi);
        max_speed = MAX_DOCK_SPEED;
    }

    protected uint get_target_id()
    {
        return target.get() != null ? target.get().get_id() : 0;
    }

    protected void release_port()
    {
        terminal = TERMINAL_NONE;
        port = -1;
        port_fixed = false;
        uint id = get_target_id();
        owner.request_cancel(0, id, 0);
    }

    public override void deactivate()
    {
        if (dock_state != 0)
        {
            mgr.lock_maneuvers(false);
            if (approach != null)
            {
                approach.deactivate();
                approach.finish();
                approach = null;
            }
            if ((dock_flags & OBJ_TRADELANE_RING) != 0)
            {
                move.set_cruise(2);
                if (docked && !left_lane)
                {
                    CShip.cast(owner.cobject()).request_exit_tradelane();
                }
                if (requested)
                {
                    uint id = get_target_id();
                    owner.request_cancel(2, id, 0);
                }
            }
            else
            {
                move.set_cruise(state.info.is_player() && dock_state == 1 ? 2 : 0);
                if (!finished)
                {
                    release_port();
                }
            }
            requested = false;
            docked = false;
            afterburner.stop();
            face.stop();
            move.stop();
            set_avoidance(true, 3);
            state.maneuvers.enable_avoidance(true);
            base.deactivate();
            dock_state = 0;
        }
        else if (port_fixed)
        {
            release_port();
        }
    }

    public override int update()
    {
        if (finished)
        {
            return result = 2;
        }
        if (owner == null || target.get() == null)
        {
            return result = 3;
        }

        if (owner.is_player() && (dock_flags & OBJ_TRADELANE_RING) != 0)
        {
            if (!is_alive(target.get()))
            {
                if (!disabled)
                {
                    disabled = true;
                    owner.request_dock_cancel(1, 0);
                }
            }
            else
            {
                disabled = false;
            }
        }
        if (target.get().get_velocity().MagnitudeSquared() > DOCK_TARGET_SPEED_SQUARED)
        {
            face.stop();
            move.set_cruise(0);
            move.stop();
            return result = 1;
        }
        pace.update(state, target.get().get_position());
        pace.report(state, mgr, target.get().get_position());
        return update_docking();
    }

    protected void set_dock_state(int new_state)
    {
        if (new_state != 1 && dock_state == 1)
        {
            approach.deactivate();
            approach.finish();
            approach = null;
            state.thrust.engage_cruise(false);
            afterburner.stop();
        }
        max_speed = MAX_DOCK_SPEED;
        dock_state = new_state;

        switch (new_state)
        {
            case 1:
                approach = (GotoBehavior?)mgr.behaviors[2];
                direct_approach(this);
                approach.activate();
                approach.wait_for_facing = false;
                break;

            case 2:
                set_avoidance(true, 3);
                if ((dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) != 0)
                {
                    Vector rel = state.info.get_center() - approach_point.pos;
                    Vector side = target.get().get_orientation().GetI() * TurnHelper.get_radius(target.get()) * 2.0f / 3.0f;
                    if (Vector.Dot(rel, side) <= 0.0f)
                    {
                        side = -side;
                    }
                    side += target.get().get_orientation().GetJ() * random_range(-WANDER, WANDER);
                    enter.pos = dock_dir * (ENTRY_DISTANCE - APPROACH_DISTANCE) + approach_point.pos + side;
                    if ((dock_flags & OBJ_TRADELANE_RING) != 0)
                    {
                        approach_distance = TurnHelper.get_radius(target.get()) * 0.5f;
                    }
                    else if ((dock_flags & OBJ_JUMP_GATE) != 0)
                    {
                        approach_distance = TurnHelper.get_radius(target.get()) * (1.0f / 3.0f);
                    }
                }
                move.set_mode(0);
                move.set_arrive_distance(ENTRY_DISTANCE);
                move.set_target_position(enter.pos);
                face.face_position(enter.pos);
                move.set_cruise(0);
                break;

            case 4:
                move.set_cruise(0);
                move.stop();
                face.stop();
                break;

            case 6:
                if ((dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) != 0)
                {
                    face.set_tolerance(MathConstants.Pi / 8.0f);
                    face.face_position(approach_point.pos);
                    move.set_target_position(approach_point.pos);
                    move.set_arrive_distance(10.0f);
                    move.set_cruise(2);
                    max_speed = 10.0f;
                }
                else if ((dock_flags & OBJ_JUMP_HOLE) == 0)
                {
                    face.face_orientation(enter.orient);
                    move.set_target_position(enter.pos);
                    move.set_arrive_distance(ENTER_ARRIVE_DISTANCE);
                    move.set_mode(1);
                    max_speed = DOCK_SPEED;
                    move.set_approach(mount_offset);
                }
                break;

            case 7:
                set_avoidance(false, 3);
                move.set_cruise(2);
                move.set_approach(mount_offset);
                if (straight_in)
                {
                    face.face_position(dock_pos);
                    move.set_mode(0);
                    move.set_target_position(dock_pos);
                    move.set_arrive_distance(DOCK_ARRIVE_DISTANCE);
                }
                else
                {
                    face.face_orientation(approach_point.orient);
                    move.set_target_position(approach_point.pos);
                    move.set_arrive_distance(APPROACH_ARRIVE_DISTANCE);
                    move.set_mode(1);
                    max_speed = DOCK_SPEED;
                }
                break;

            case 8:
                start_spline();
                set_avoidance(false, 3);
                spline.set_cruise(2);
                break;

            case 9:
                set_avoidance(false, 3);
                move.set_target_position(dock_pos);
                move.set_approach(mount_offset);
                move.set_arrive_distance((float)(port_radius * 0.6));
                if ((dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) != 0)
                {
                    face.face_direction(dock_dir);
                    move.set_cruise(2);
                }
                else if ((dock_flags & OBJ_JUMP_HOLE) != 0)
                {
                    move.set_mode(0);
                    move.set_engine_kill_on_turn(false);
                    move.set_turn_rate(MathConstants.Pi / 9.0f);
                    move.set_cruise(2);
                    face.face_position(dock_pos);
                }
                else
                {
                    mgr.lock_maneuvers(true);
                    move.set_cruise(0);
                    if (straight_in)
                    {
                        face.face_position(dock_pos);
                        move.set_mode(0);
                    }
                    else
                    {
                        face.face_orientation(dock_orient);
                        move.set_mode(1);
                        max_speed = DOCK_SPEED;
                        if ((dock_flags & OBJ_DOCKING_RING) == 0)
                        {
                            state.maneuvers.enable_avoidance(false);
                        }
                    }
                }
                break;

            case 11:
                wait_time = 0.0f;
                break;

            case 13:
                finished = true;
                deactivate();
                directed = false;
                mgr.set_behavior_result(7, 2);
                break;

            case 12:
                finished = true;
                deactivate();
                directed = false;
                mgr.set_behavior_result(7, 0);
                break;
        }
    }

    protected bool in_corridor()
    {
        float along = Vector.Dot(state.info.get_center() - approach_point.pos, dock_dir);
        if (!(along < 0.0f))
        {
            return false;
        }
        if (along > APPROACH_DISTANCE)
        {
            return in_cylinder(state.info.get_center(), approach_point.pos, -dock_dir, GOTO_RANGE, approach_distance);
        }
        return true;
    }

    protected bool is_target_reachable()
    {
        float range = (float)(GOTO_RANGE * 1.05);
        switch (dock_state)
        {
            case 8:
                if (!requested && !port_fixed)
                {
                    return false;
                }
                return TurnHelper.is_reachable(state.info, target.get(), range);

            case 3:
            case 6:
                if ((dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) != 0 && !in_corridor())
                {
                    return false;
                }
                return TurnHelper.is_reachable(state.info, target.get(), range);

            case 2:
                return TurnHelper.is_reachable(state.info, target.get(), range);
        }
        return true;
    }

    protected void update_speed()
    {
        float speed = max_speed;
        float distance = MAX_DOCK_SPEED;
        SpeedLimit limit = new SpeedLimit();
        if (state.formation.get_speed_limit(limit))
        {
            speed = limit.speed < speed ? limit.speed : speed;
            distance = limit.distance < distance ? limit.distance : distance;
        }
        if (pace.@object.get() != null)
        {
            float pace_speed = pace.get_speed(owner, state, 1, 1.0f);
            speed = pace_speed < speed ? pace_speed : speed;
        }
        move.set_speed_limit(speed);
        face.set_speed_limit(distance);
        spline.set_speed_limit(speed);
    }

    protected int update_docking()
    {
        int r = 1;
        update_speed();
        if (dock_state == 1)
        {
            approach.set_dt(dt);
            if (approach.update() == 2)
            {
                set_dock_state((dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) != 0 ? 2 : 3);
            }
        }
        else if ((dock_state == 12 || is_alive(target.get())) && (pace.@object.get() == null || (pace.zone & 2) != 0))
        {
            if (!is_target_reachable())
            {
                deactivate();
                activate();
            }
            else
            {
                switch (dock_state)
                {
                    case 2:
                    {
                        if (dock_object == null && !owner.is_player() && (dock_flags & OBJ_TRADELANE_RING) != 0)
                        {
                            set_dock_state(12);
                            break;
                        }
                        bool ready = (dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) != 0 && in_corridor();
                        if (!ready)
                        {
                            face.update(dt);
                            ready = move.update(dt) == 1;
                        }
                        if (ready)
                        {
                            set_dock_state((dock_flags & (OBJ_JUMP_HOLE | OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) != 0 ? 3 : 6);
                        }
                        break;
                    }

                    case 3:
                    {
                        int type = 0;
                        uint param = 0;
                        if ((dock_flags & OBJ_TRADELANE_RING) != 0)
                        {
                            dock_pos = approach_point.pos;
                            param = dock_object.get_id();
                            type = 2;
                        }
                        if (!port_fixed)
                        {
                            set_dock_state(4);
                            requested = true;
                            owner.request_event((uint)type, target.get().get_id(), param, 0, this);
                            break;
                        }
                        set_dock_state(6);
                        break;
                    }

                    case 6:
                    {
                        if ((dock_flags & OBJ_JUMP_HOLE) == 0)
                        {
                            int moved = move.update(dt);
                            int faced = face.update(dt);
                            if ((dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) != 0 && faced == 1)
                            {
                                set_dock_state(8);
                                break;
                            }
                            if (moved == 1)
                            {
                                set_dock_state(straight_in ? 9 : 7);
                            }
                            break;
                        }
                        set_dock_state(9);
                        break;
                    }

                    case 8:
                        if (spline.update(dt) == 1)
                        {
                            spline.stop();
                            set_dock_state(9);
                            break;
                        }
                        if (spline.get_progress() >= MathConstants.Pi / 16.0f)
                        {
                            start_spline();
                        }
                        break;

                    case 7:
                        face.update(dt);
                        if (move.update(dt) == 1)
                        {
                            set_dock_state(9);
                        }
                        r = 0;
                        break;

                    case 10:
                        r = 0;
                        break;

                    case 9:
                    {
                        r = 0;
                        face.update(dt);
                        int moved = move.update(dt);
                        if ((dock_flags & OBJ_TRADELANE_RING) != 0)
                        {
                            if (moved != 1 && !TurnHelper.is_clear(dock_dir * -25.0f + dock_pos, owner, 0))
                            {
                                break;
                            }
                            move.stop();
                            face.stop();
                            owner.set_target(null, SUBOBJ_ID_NONE, -1);
                            if (owner.go_tradelane(target.get(), dock_object, false, 0.0f) == 0)
                            {
                                mgr.notify_followers(owner, 0, 0.0f);
                                move.set_cruise(2);
                                set_dock_state(10);
                                docked = true;
                                requested = true;
                            }
                            else
                            {
                                set_dock_state(13);
                            }
                            break;
                        }
                        if (moved != 1)
                        {
                            break;
                        }
                        if (terminal == TERMINAL_MOOR_SMALL || terminal == TERMINAL_MOOR_MEDIUM || terminal == TERMINAL_MOOR_LARGE)
                        {
                            move.stop();
                            face.stop();
                            owner.set_target(null, SUBOBJ_ID_NONE, -1);
                            set_dock_state(12);
                        }
                        else
                        {
                            set_dock_state(11);
                        }
                        break;
                    }

                    case 11:
                    {
                        wait_time += dt;
                        float delay = !SinglePlayer() && owner.is_player() ? 10.0f : 3.0f;
                        if (delay < wait_time)
                        {
                            deactivate();
                            activate();
                        }
                        break;
                    }

                    case 12:
                    case 13:
                        r = 2;
                        break;
                }
            }
        }
        else
        {
            move.set_cruise(0);
            move.stop();
            face.stop();
            r = 1;
        }
        return result = r;
    }

    public void set_formation_offset(in Vector offset)
    {
        formation_offset = offset;
    }

    protected void get_dock_points()
    {
        if (dock_index < -1 || target.get() == null)
        {
            return;
        }

        Transform dock = Transform.Identity, approach_hp = Transform.Identity, enter_hp = Transform.Identity;
        target.get().get_dock_hardpoints(dock_index, ref terminal, ref dock, ref approach_hp, ref enter_hp, ref port_radius);
        dock_pos = dock.Translation;
        dock_orient = dock.Orientation;
        approach_point.pos = approach_hp.Translation;
        approach_point.orient = approach_hp.Orientation;
        enter.pos = enter_hp.Translation;
        enter.orient = enter_hp.Orientation;
        straight_in = false;
        if ((dock_flags & (OBJ_CAPITAL | OBJ_STATION)) == 0)
        {
            Vector @in = approach_point.pos - enter.pos;
            Vector @out = dock_pos - approach_point.pos;
            Vector out_dir = normalized(@out);
            Vector in_dir = normalized(@in);
            if ((float)global::System.Math.Acos(TurnHelper.clamped_dot(in_dir, out_dir)) < MathConstants.Pi / 32.0f)
            {
                Vector back = -(dock_orient.GetK() + approach_point.orient.GetK() + enter.orient.GetK());
                if (TurnHelper.clamped_dot(@out, back) > 0.9999f)
                {
                    straight_in = true;
                }
            }
        }
        if ((dock_flags & OBJ_JUMP_GATE) != 0)
        {
            dock_dir = normalized(dock_pos - approach_point.pos);
        }
    }

    public virtual bool response(uint type, uint result, uint param)
    {
        bool keep = false;
        if (type == 0)
        {
            if (result != 3)
            {
                dock_index = (int)param;
                if (target.get() != null && param != unchecked((uint)-1))
                {
                    get_dock_points();
                    set_dock_state((dock_flags & (OBJ_JUMP_HOLE | OBJ_JUMP_GATE)) != 0 ? 6 : 2);
                }
                else
                {
                    set_dock_state(13);
                    requested = false;
                }
            }
            else
            {
                keep = true;
            }
        }
        else if (type == 2)
        {
            if (result == 4)
            {
                if (param != unchecked((uint)-1))
                {
                    port_radius = 16.0f;
                    set_dock_state(6);
                }
                else
                {
                    set_dock_state(13);
                    requested = false;
                }
            }
            else if (result == 1)
            {
                set_dock_state(13);
                requested = false;
            }
        }
        return keep;
    }

    public override void notify(BehaviorEvent @event)
    {
        if (@event.type == 4)
        {
            TradelaneEvent e = (TradelaneEvent)@event.data;
            if (!e.enter && owner.get_id() == e.ship && target.get() != null && target.get().get_id() == e.target)
            {
                left_lane = true;
                set_dock_state(12);
            }
        }
        else if (@event.type == 3)
        {
            ObjectGoneEvent? e = (ObjectGoneEvent?)@event.data;
            if (e != null && e.ship == state.info.get_id())
            {
                set_dock_state(12);
            }
        }
    }

    public override void update_direction(in Vector dir)
    {
        if (approach != null)
        {
            if (dir.MagnitudeSquared() == 0.0f)
            {
                direct_approach(this);
            }
            else
            {
                approach.update_direction(dir);
            }
        }
    }

    public override void update_throttle(float throttle)
    {
        if (approach != null)
        {
            approach.update_throttle(throttle);
        }
    }

    public override void update_cruise(bool cruise)
    {
        if (approach != null)
        {
            approach.update_cruise(cruise);
        }
    }

    public override void update_afterburner(bool on)
    {
        if (approach != null)
        {
            base.update_afterburner(on);
        }
    }

    public override void update_slide_strafe_burst(StrafeDir dir)
    {
        if (approach != null)
        {
            base.update_slide_strafe_burst(dir);
        }
    }

    protected void start_spline()
    {
        Vector offset = new Vector(0.0f, 0.0f, 0.0f);
        if (state.formation.get_leader() == null)
        {
            owner.get_formation_offset(ref offset);
            offset = state.info.get_orientation() * offset;
        }
        path.points[1] = state.info.get_center() + offset;
        path.points[2] = approach_point.pos + formation_offset + offset;
        float @in = (path.points[2] - path.points[1]).Magnitude() * SPLINE_TANGENT_IN;
        float @out = (path.points[2] - path.points[1]).Magnitude() * SPLINE_TANGENT_OUT;
        path.points[0] = -state.info.get_heading() * @in + path.points[1] + offset;
        path.points[3] = dock_dir * @out + path.points[2] + offset;
        path.calculate_arclength();
        spline.start(path);
    }
}

internal static partial class DockBehavior_cpp
{
    internal const float MAX_DOCK_SPEED = 1000.0f;
    internal const float ENTRY_DISTANCE = 64.0f;
    internal const float DOCK_TARGET_SPEED_SQUARED = 0.3f;
    internal const float APPROACH_DISTANCE = 200.0f;
    internal const float RANGE = 10000.0f;
    internal const float RANGE_SQUARED = 100000000.0f;
    internal const float WANDER = 128.0f;
    internal const float SPLINE_TANGENT_IN = 0.5f;
    internal const float SPLINE_TANGENT_OUT = 2.5f;
    internal const float GOTO_RANGE = 1000.0f;
    internal const float DOCK_SPEED = 18.0f;
    internal const float ENTER_ARRIVE_DISTANCE = 10.0f;
    internal const float APPROACH_ARRIVE_DISTANCE = 15.0f;
    internal const float DOCK_ARRIVE_DISTANCE = 25.0f;

    internal static bool is_alive(IObjRW? obj)
    {
        float hit_pts = 1.0f;
        obj.get_status(ref hit_pts);
        return hit_pts > 0.0f;
    }

    internal static bool in_cylinder(in Vector point, in Vector origin, in Vector dir, float length, float radius)
    {
        Vector rel = point - origin;
        float d = Vector.Dot(dir, rel);
        return length >= d && (rel - dir * d).MagnitudeSquared() <= radius * radius;
    }

    internal static void direct_approach(DockBehavior dock)
    {
        Pub.AI.DirectiveGotoOp go = new Pub.AI.DirectiveGotoOp();
        go.range = GOTO_RANGE;
        go.keepMoving = true;
        go.paceObject = dock.pace.get_object_id();
        go.paceNearDistance = dock.pace.get_near_distance(false);
        go.paceFarDistance = dock.pace.get_far_distance(false);
        if ((dock.dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) != 0)
        {
            go.gotoType = 1;
            go.position = dock.approach_point.pos;
        }
        else
        {
            go.gotoType = 0;
            go.target = dock.target.get().get_id();
        }
        dock.approach.set_directive(go);
    }
}
