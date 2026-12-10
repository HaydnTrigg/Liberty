
namespace Liberty.Game.Common;
using static Liberty.Game.Common.GotoBehavior_cpp;

public partial class GotoBehavior
{
    public GotoBehavior(int type) : base(type)
    {
        engine_engaged = true;
        turning = false;
        turn = new Vector(0.0f, 0.0f, 0.0f);
        cruise = false;
        throttle = 0.0f;
        throttle_set = false;
        brake_reverse = false;
        unknown2F0 = 1.5f;
        goto_mode = 3;
        target_position = new Vector(0.0f, 0.0f, 0.0f);
        target.set(null);
        unknown369 = false;
        no_stop = false;
        cruise_engaged = false;
        force_cruise = false;
        no_cruise = false;
        arrive_distance = 200.0f;
        speed = -1.0f;
        directive_throttle = 1.0f;
        first_update = true;
        wait_for_facing = true;
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            unknown367 = true;
            move.init(owner, state, m);
            move.set_unknown58(unknown367);
            face.init(owner, state, m);
            spline.init(owner, state, m);
        }
        return ok;
    }

    public override void activate()
    {
        base.activate();
        unknown369 = false;
        int error = owner.is_cruise_active(ref cruise_engaged);
        move.set_mode(cruise_engaged && error == 0 ? 2 : 0);
        first_update = true;
        wait_for_facing = true;
        move.set_turn_rate(MathConstants.Pi);
        throttle = directive_throttle;
        turning = false;
        brake_reverse = false;
        set_avoidance(true, 3);
        if (state.info.is_player())
        {
            update_cruise(true);
        }
    }

    public override void deactivate()
    {
        face.stop();
        if (state.info.is_player() && goto_mode == 0)
        {
            move.set_cruise(2);
        }
        move.stop();
        state.thrust.set_strafe_dir((StrafeDir)0);
        base.deactivate();
    }

    public override int evaluate(float arg0)
    {
        if (!directed)
        {
            return set_status(2);
        }
        return set_status(1);
    }

    public override int check(float arg0)
    {
        IObjRW? t = null;
        owner.get_target(ref t);
        if (t == null)
        {
            return 1;
        }

        bool lane = false;
        owner.is_using_tradelane(ref lane);
        if (lane)
        {
            return 2;
        }
        t.is_using_tradelane(ref lane);
        if (lane)
        {
            return 2;
        }

        uint type = 0;
        if (t.get_type(ref type) == 0 && (type & OBJ_SHIPS) != 0)
        {
            int behavior = t.get_behavior_id();
            if (behavior == BEHAVIOR_GUIDE || behavior == BEHAVIOR_FOLLOW || behavior == BEHAVIOR_LAUNCH)
            {
                return 2;
            }
        }
        if ((type & OBJ_LOOT) != 0)
        {
            return 1;
        }
        if (t.get_velocity().MagnitudeSquared() > MAX_TARGET_SPEED_SQUARED)
        {
            return 2;
        }
        return 1;
    }

    public override int update()
    {
        if (finished)
        {
            return result = 2;
        }
        if (owner == null || !directed)
        {
            return result = 3;
        }

        bool cruising = false;
        int r = 3;
        owner.is_cruise_active(ref cruising);
        destination = state.info.get_center();
        float t = directive_throttle;
        float distance = 0.0f;
        if (state.info.is_player())
        {
            t = cruise && !no_cruise ? 1.0f : throttle;
        }

        switch (goto_mode)
        {
            case 0:
                if (target.get() == null)
                {
                    if (state.info.is_player())
                    {
                        owner.request_dock_cancel(3, 0);
                    }
                    cruise_engaged = false;
                    finished = true;
                    deactivate();
                    directed = false;
                    mgr.set_behavior_result(2, 2);
                    return result = 3;
                }
                if (state.info.is_player() && target.get().get_velocity().MagnitudeSquared() > MAX_TARGET_SPEED_SQUARED)
                {
                    owner.request_dock_cancel(2, 0);
                    cruise_engaged = false;
                    finished = true;
                    deactivate();
                    directed = false;
                    mgr.set_behavior_result(2, 2);
                    return result = 3;
                }
                destination = TurnHelper.get_center(target.get());
                distance = TurnHelper.get_distance(state.info, target.get());
                if (turning)
                {
                    Vector heading = -state.info.get_orientation().GetK();

                    face.turn(turn);
                    move.set_direction(heading);
                    if (distance < arrive_distance)
                    {
                        cruise_engaged = false;
                        finished = true;
                        deactivate();
                        directed = false;
                        mgr.set_behavior_result(2, 0);
                        return result = 2;
                    }
                }
                else
                {
                    move.set_target(target.get());
                    face.face_object(target.get());
                }
                break;

            case 1:
                distance = TurnHelper.get_clearance(state.info, target_position);
                if (turning)
                {
                    Vector heading = -state.info.get_orientation().GetK();
                    Vector ahead = heading * CRUISE_DISTANCE + state.info.get_center();

                    if (turn.MagnitudeSquared() > 0.0f)
                    {
                        face.turn(turn);
                    }
                    else
                    {
                        face.face_position(ahead);
                    }
                    move.set_cruise(2);
                    move.set_direction(heading);
                    no_stop = true;
                    if (distance < arrive_distance)
                    {
                        cruise_engaged = false;
                        finished = true;
                        deactivate();
                        directed = false;
                        mgr.set_behavior_result(2, 0);
                        return result = 2;
                    }
                }
                else
                {
                    face.face_position(target_position);
                    move.set_target_position(target_position);
                }
                destination = target_position;
                break;

            case 3:
                r = 3;
                break;
        }

        pace.update(state, destination);
        pace.report(state, mgr, destination);

        if (goto_mode == 1 || goto_mode == 0)
        {
            move.set_cruise(no_stop ? 2 : 0);
            if (first_update)
            {
                far_target = distance > CRUISE_DISTANCE;
                first_update = false;
            }

            bool use_cruise = state.info.is_player() ? cruise && far_target : far_target;
            if (use_cruise && mgr.pathfindManager != null)
            {
                use_cruise = mgr.pathfindManager.is_clear();
            }
            if (force_cruise)
            {
                use_cruise = true;
            }
            if (no_cruise)
            {
                use_cruise = false;
            }

            SpeedLimit limit = new SpeedLimit();
            if (state.formation.get_speed_limit(limit))
            {
                move.set_turn_rate(MathConstants.Pi);
                if (limit.throttle < t)
                {
                    t = limit.throttle;
                }
                move.set_throttle(t);
                face.set_speed_limit(limit.distance);
                if (!limit.followers_in_place)
                {
                    use_cruise = false;
                }
            }
            else
            {
                face.set_throttle(1.0f);
            }

            bool pace_cruise = false;
            if (pace.@object.get() != null)
            {
                pace.@object.get().is_cruise_active(ref pace_cruise);
            }
            if (!force_cruise && pace.@object.get() != null && !pace_cruise && !state.formation.is_follower(pace.get_object_id()))
            {
                use_cruise = false;
            }

            if (use_cruise != cruise_engaged)
            {
                if (use_cruise)
                {
                    move.set_mode(2);
                    cruise_engaged = true;
                }
                else
                {
                    move.set_arrive_distance(arrive_distance);
                    move.set_mode(0);
                    cruise_engaged = false;
                }
            }

            if (pace.@object.get() != null)
            {
                float speed = pace.get_speed(owner, state, cruise_engaged ? 4 : 1, directive_throttle);
                if (cruise_engaged && pace_cruise)
                {
                    if (TurnHelper.get_speed(owner, t, 4) > speed)
                    {
                        t = TurnHelper.get_projected_throttle(owner, speed, 4);
                    }
                }
                else if (TurnHelper.get_speed(owner, t, 1) > speed)
                {
                    t = TurnHelper.get_projected_throttle(owner, speed, 1);
                }
            }

            int face_result = face.update(dt);
            int move_result = 0;
            if (state.info.is_player())
            {
                if (brake_reverse)
                {
                    state.thrust.set_throttle(-1.0f, 0);
                }
                else if (engine_engaged)
                {
                    move.set_throttle(t);
                    move_result = move.update(dt);
                }
                else
                {
                    state.thrust.set_engine(false);
                }
            }
            else
            {
                move.set_throttle(t);
                move_result = move.update(dt);
            }

            switch (move_result)
            {
                case 0:
                    r = 1;
                    break;

                case 1:
                {
                    bool face_done = face_result == 1 || !wait_for_facing;
                    if (owner.is_player() && !use_cruise && !face_done)
                    {
                        r = 1;
                    }
                    else if (pace.@object.get() != null && (pace.zone & 2) == 0 && !no_stop)
                    {
                        r = 1;
                    }
                    else
                    {
                        r = 2;
                    }
                    break;
                }

                case 2:
                case 3:
                    r = 3;
                    break;
            }
        }
        else if (goto_mode == 2)
        {
            destination = path.points[2];
            spline.set_throttle(t);
            if (pace.@object.get() != null)
            {
                float speed = pace.get_speed(owner, state, 1, directive_throttle);
                if (TurnHelper.get_speed(owner, t, 1) > speed)
                {
                    spline.set_speed_limit(speed);
                }
            }

            switch (spline.update(dt))
            {
                case 0:
                    r = 1;
                    break;

                case 1:
                    r = pace.@object.get() != null && (pace.zone & 2) == 0 && !no_stop ? 1 : 2;
                    break;

                default:
                    r = 3;
                    break;
            }
        }

        if (r == 2 || r == 3)
        {
            cruise_engaged = false;
            finished = true;
            deactivate();
            directed = false;
            mgr.set_behavior_result(2, r == 2 ? 0 : 2);
        }
        return result = r;
    }

    public override bool set_directive(Pub.AI.BaseOp? directive)
    {
        Pub.AI.DirectiveGotoOp go = (Pub.AI.DirectiveGotoOp)directive;

        copy_op(op, go);
        finished = false;
        goto_mode = go.gotoType;
        switch (goto_mode)
        {
            case 0:
                target.set(state.surroundings.find(go.target));
                move.set_arrive_distance(arrive_distance);
                move.set_target(target.get());
                face.face_object(target.get());
                break;

            case 1:
                target_position = go.position;
                move.set_target_position(target_position);
                face.face_position(target_position);
                break;

            case 2:
                path.points[0] = go.spline.points[2];
                path.points[1] = go.spline.points[0];
                path.points[2] = go.spline.points[1];
                path.points[3] = go.spline.points[3];
                path.calculate_arclength();
                spline.start(path);
                spline.set_cruise_engine(go.forceCruise);
                destination = path.points[2];
                break;

            default:
                directed = false;
                return false;
        }

        arrive_distance = go.range;
        move.set_arrive_distance(go.range);
        speed = go.thrust;
        if (go.thrust <= 0.00001)
        {
            directive_throttle = 1.0f;
        }
        else
        {
            directive_throttle = TurnHelper.get_projected_throttle(owner, go.thrust, 1);
        }
        unknown367 = go.unknown59;
        move.set_unknown58(unknown367);
        no_stop = go.keepMoving;
        move.set_cruise(no_stop ? 2 : 0);
        spline.set_cruise(no_stop ? 2 : 0);
        set_avoidance(!go.noAvoidance, 3);
        force_cruise = go.forceCruise;
        no_cruise = go.noCruise;

        IObjRW? escort = null;
        float far_distance = 0.0f;
        float near_distance = 0.0f;
        float ratio = 0.0f;
        if (go.paceObject != 0)
        {
            escort = state.surroundings.find(go.paceObject);
            near_distance = go.paceNearDistance;
            far_distance = go.paceFarDistance;
            ratio = go.paceSpeedRatio;
        }
        pace.init(state, escort, near_distance, far_distance, ratio);
        directed = true;
        turning = false;
        return true;
    }

    public bool get_directive(Pub.AI.DirectiveGotoOp @out)
    {
        copy_op(@out, op);
        return directed;
    }

    public override void update_direction(in Vector dir)
    {
        if (goto_mode == 1 || (goto_mode == 0 && dir.MagnitudeSquared() > 0.0f))
        {
            turning = true;
            turn_input(mgr, dir, ref turn);
            turn.Z = -dir.Z;
        }
        else
        {
            turning = false;
        }
    }

    public override void update_throttle(float t)
    {
        throttle_set = true;
        throttle = t;
        engine_engaged = true;
    }

    public override void update_cruise(bool on)
    {
        if (on)
        {
            throttle = directive_throttle;
        }
        else
        {
            if (cruise)
            {
                throttle = directive_throttle;
            }
            state.thrust.engage_cruise(false);
        }
        cruise = on;
        engine_engaged = true;
    }

    public override void update_brake_reverse(bool brake)
    {
        brake_reverse = brake;
    }
}

internal static partial class GotoBehavior_cpp
{
    internal const float MAX_TARGET_SPEED_SQUARED = 25.0f;
    internal const float CRUISE_DISTANCE = 1750.0f;
}
