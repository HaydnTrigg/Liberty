
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Ideas_cpp;

public partial class BaseIdea
{
    public void set_target_object(uint id)
    {
        mgr.pathfindManager.target = id;
    }
}

public partial class MoveIdea
{
    public MoveIdea()
    {
        target.set(null);
        position = new Vector(0.0f, 0.0f, 0.0f);
        direction = new Vector(0.0f, 0.0f, 0.0f);
        mode = 0;
        cruise = 0;
        target_type = 0;
        turn_rate = MathConstants.Pi;
        arrive_distance = 200.0f;
        throttle = 1.0f;
        engine_kill_on_turn = true;
        approach = new Vector(0.0f, 0.0f, 0.0f);
        unknown58 = false;
        max_speed = 0.0f;
        max_turn_speed = 0.0f;
    }

    public override bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        bool ok = base.init(o, s, m);
        if (ok)
        {
            max_turn_speed = o.get_angular_speed_XY(0.0f, 1.0f);
            max_speed = o.get_speed(1.0f, IObject.ThrustEquipType.ThrustEquipType_Normal);
            stopper.init(owner, state, mgr);
        }
        return ok;
    }

    public override int update(float dt)
    {
        int result = 0;
        if (owner == null)
        {
            return 3;
        }

        float dist_sq = 1.7014117e38f;
        ref readonly Vector center = ref state.info.get_center();
        Vector pos = state.info.get_orientation() * approach + center;
        switch (target_type)
        {
            case 1:
            {
                float distance = TurnHelper.get_distance(state.info, target.get());
                dist_sq = distance * distance;
                break;
            }

            case 2:
                dist_sq = (pos - position).MagnitudeSquared();
                break;
        }
        if (dist_sq < arrive_distance * arrive_distance)
        {
            stop();
            return 1;
        }

        PathfindManager.Goal avoid = mgr.pathfindManager.goal;
        Vector dest = new Vector(0.0f, 0.0f, 0.0f);
        bool avoiding = (avoid.type & 2) != 0;
        if (avoiding)
        {
            dest = avoid.point;
        }
        else
        {
            switch (target_type)
            {
                case 1:
                    dest = TurnHelper.get_center(target.get());
                    break;

                case 2:
                    dest = position;
                    break;

                case 3:
                    dest = direction * 10000.0f + pos;
                    break;
            }
        }

        float stop_sq = (float)((CRUISE_STOP_TIME * 300.0) * (CRUISE_STOP_TIME * 300.0));
        if (mode == 2 && cruise != 2 && dist_sq < stop_sq)
        {
            mode = 0;
        }

        float stop_distance = 0.0f;
        switch (cruise)
        {
            case 0:
                stop_distance = TurnHelper.get_stop_distance(owner, state.info.get_speed());
                break;

            case 1:
                stop_distance = TurnHelper.get_distance_travelled(owner, -1.0f, state.info.get_speed(), 0.0f,
                    mode == 1 ? 3 : 1);
                break;
        }
        stop_distance *= 0.8f;

        int m = mode;
        if (avoiding && (avoid.kind == 1 || avoid.throttle < 1.0f))
        {
            m = 0;
        }
        float range = stop_distance + arrive_distance;
        bool close = dist_sq < range * range;

        switch (m)
        {
            case 0:
                if (close && state.info.get_speed() > 0.1f)
                {
                    switch (cruise)
                    {
                        case 0:
                            state.thrust.set_throttle(0.0f, 0);
                            state.thrust.set_engine(true);
                            break;

                        case 1:
                            stopper.update(dt);
                            break;
                    }
                }
                else if (TurnHelper.get_angle(owner, dest) < turn_rate)
                {
                    float t = throttle;
                    if (avoid.type != 0)
                    {
                        if (avoid.throttle < t)
                        {
                            t = avoid.throttle;
                        }
                    }
                    else
                    {
                        float a = TurnHelper.get_approach_throttle(owner, dest, max_turn_speed, max_speed);
                        if (a < t)
                        {
                            t = a;
                        }
                    }
                    if (!state.thrust.set_throttle(t, 0))
                    {
                        result = 2;
                    }
                }
                else
                {
                    state.thrust.set_throttle(0.0f, 0);
                    state.thrust.set_engine(!engine_kill_on_turn);
                }
                break;

            case 1:
                if (close && state.info.get_speed() > 0.1)
                {
                    state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
                }
                else
                {
                    state.thrust.set_nudge_vec(normalized(dest - pos) * throttle);
                }
                break;

            case 2:
                if (close && state.info.get_speed() > 0.1)
                {
                    state.thrust.engage_cruise(false);
                    switch (cruise)
                    {
                        case 0:
                            state.thrust.set_throttle(0.0f, 2);
                            break;

                        case 1:
                            stopper.update(dt);
                            break;
                    }
                }
                else if (TurnHelper.get_angle(owner, dest) < turn_rate)
                {
                    state.thrust.set_throttle(throttle, 2);
                }
                else
                {
                    state.thrust.engage_cruise(false);
                }
                break;
        }
        return result;
    }

    public override void stop()
    {
        state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
        if (mode != 1 && cruise >= 0 && cruise <= 1)
        {
            state.thrust.set_throttle(0.0f, 0);
            state.thrust.set_throttle(0.0f, 2);
        }
        set_target_object(0);
        mgr.pathfindManager.goal_position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public override ushort get_type()
    {
        return 6;
    }

    public void set_target(IObjRW? obj)
    {
        PathfindManager? pathfind = mgr.pathfindManager;
        if (obj != null)
        {
            target_type = 1;
            target.set(obj);
            set_target_object(target.get().get_id());
            pathfind.goal_position = target.get().get_position();
        }
        else
        {
            target_type = 0;
            target.set(null);
            set_target_object(0);
            pathfind.goal_position = new Vector(0.0f, 0.0f, 0.0f);
        }
    }

    public void set_target_position(in Vector pos)
    {
        target_type = 2;
        position = pos;
        mgr.pathfindManager.goal_position = position;
    }

    public void set_direction(in Vector dir)
    {
        target_type = 3;
        direction = dir;
        direction.Normalize();
    }

    public void set_direction(in Matrix3 orient)
    {
        set_direction(-orient.GetK());
    }

    public void set_mode(int m)
    {
        if (mode != m)
        {
            if (mode == 2)
            {
                state.thrust.set_throttle(0.0f, 2);
            }
            else if (mode == 0 && m != 2)
            {
                state.thrust.set_throttle(0.0f, 0);
            }
            else if (mode == 1)
            {
                state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
            }
        }
        mode = m;
    }

    public void set_unknown58(bool on)
    {
        unknown58 = on;
    }

    public void set_speed_limit(float speed)
    {
        int type = 1;
        if (mode == 1)
        {
            type = 3;
        }
        else if (mode == 2)
        {
            type = 4;
        }
        throttle = TurnHelper.get_projected_throttle(owner, speed, type);
    }

    public void set_engine_kill_on_turn(bool on)
    {
        engine_kill_on_turn = on;
    }

    public void set_approach(in Vector offset)
    {
        approach = offset;
    }

    public void set_arrive_distance(float distance)
    {
        arrive_distance = distance;
    }

    public void set_turn_rate(float rate)
    {
        turn_rate = rate;
    }

    public void set_throttle(float t)
    {
        throttle = t;
    }

    public void set_cruise(int c)
    {
        cruise = c;
    }
}

public partial class MatchThrottle2Idea
{
    public MatchThrottle2Idea()
    {
        target.set(null);
        offset = new Vector(0.0f, 0.0f, 0.0f);
        correction_scale = 0.0f;
        throttle_correction = 0.0f;
        keep_throttle = false;
        match_nudge = false;
        use_afterburner = false;
        catching_up = false;
        match_cruise = true;
        cruise_to_catch_up = true;
        angle = MathConstants.Pi / 4;
        overshoot_distance = -200.0f;
        overshoot_correction = -0.5f;
        unknown48 = 0.05f;
        correction_dead_zone = 5.0f;
        catch_up_distance = 500.0f;
    }

    public override bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        bool ok = base.init(o, s, m);
        if (ok)
        {
            float cruise_speed = TurnHelper.get_speed(o, 1.0f, 4);
            cruise_correction_scale = TurnHelper.get_time_to_accelerate(owner, 0.0f, cruise_speed, 0.0f, 4) + 300.0f;
            float speed = TurnHelper.get_speed(owner, 1.0f, 1);
            engine_correction_scale = TurnHelper.get_time_to_accelerate(owner, 0.0f, speed, 0.0f, 1) + 50.0f;
        }
        return ok;
    }

    public override void update_cruise(float arg0)
    {
        if (target.get() == null || owner == null)
        {
            return;
        }
        if (match_cruise)
        {
            bool cruising = false;
            target.get().is_cruise_active(ref cruising);
            Vector v = target.get().get_velocity();
            bool own_cruise = state.thrust.cruise_on;
            if (cruising)
            {
                if (v.MagnitudeSquared() > 900.0f && !own_cruise)
                {
                    state.thrust.engage_cruise(true);
                }
            }
            else if (own_cruise && !catching_up)
            {
                state.thrust.engage_cruise(true);
            }
        }
        else
        {
            state.thrust.engage_cruise(false);
        }
    }

    public override int update(float dt)
    {
        catching_up = false;
        if (target.get() == null || owner == null)
        {
            return 3;
        }

        IObjRW? obj = target.get();
        Vector rel = state.info.get_center() - obj.get_position();
        float sq = rel.MagnitudeSquared();
        float gap = fast_inv_sqrt(sq) * sq;
        bool cruising = false;
        bool charging = false;
        if (match_cruise)
        {
            target.get().is_cruise_active(ref cruising, ref charging);
        }
        float speed = target.get().get_velocity().Magnitude();
        float own_speed = owner.get_velocity().Magnitude();
        float throttle = TurnHelper.get_projected_throttle(owner, speed, cruising && !charging ? 4 : 1);

        Vector to = default;
        if (distance > 0.0f)
        {
            Vector p = TurnHelper.get_center(target.get());
            float range = distance;
            if (gap < range * 0.95)
            {
                to = new Vector(0.0f, 0.0f, 0.0f);
            }
            else
            {
                range = state.info.get_radius() + TurnHelper.get_radius(target.get()) + range;
                to = normalized(state.info.get_center() - p) * range;
                to += p;
                to -= state.info.get_center();
            }
            offset = p;
        }
        else
        {
            to = offset - state.info.get_center();
        }

        Vector heading = TurnHelper.get_heading(target.get());
        float t;
        int type;
        if (Vector.Dot(heading, state.info.get_heading()) > 0.0f || distance > 0.0f)
        {
            float dot = TurnHelper.clamped_dot(heading, normalized(to));
            float closing = dot * to.Magnitude();
            if (cruising)
            {
                type = 4;
                correction_scale = cruise_correction_scale;
            }
            else
            {
                type = 1;
                correction_scale = engine_correction_scale;
            }
            throttle_correction = 0.0f;
            if (global::System.Math.Abs((double)closing) > correction_dead_zone)
            {
                throttle_correction = closing / correction_scale;
                if (speed > 0.01 && own_speed > speed && closing > 0.0f)
                {
                    float time = TurnHelper.get_time_to_accelerate(owner, 0.0f, own_speed, speed, type);
                    correction_scale = TurnHelper.get_distance_travelled(owner, 0.0f, own_speed, time, type);
                    if (closing <= correction_scale && correction_scale > 0.01)
                    {
                        throttle_correction = 0.0f;
                    }
                }
                if (closing < overshoot_distance)
                {
                    throttle_correction = overshoot_correction;
                }
            }
            t = throttle + throttle_correction;
            if (t < 0.0f)
            {
                t = 0.0f;
            }
        }
        else
        {
            t = 1.0f;
        }

        if (cruising)
        {
            type = 2;
            if (throttle > 0.8f && t < 0.8f)
            {
                t = 0.8f;
            }
        }
        else
        {
            type = 0;
        }

        if (TurnHelper.get_angle(owner, offset) > angle && TurnHelper.get_clearance(state.info, offset) > 200.0f)
        {
            state.thrust.set_throttle(type == 2 ? t : 0.0f, type);
        }
        else
        {
            if (cruise_to_catch_up && gap > catch_up_distance)
            {
                catching_up = true;
                t = 1.2f;
                type = 2;
            }
            if (use_afterburner || state.surroundings.afterburner_active())
            {
                if (!state.info.is_player() && type == 0)
                {
                    state.thrust.engage_afterburner(t > 2.0f);
                }
            }
            else
            {
                state.thrust.engage_afterburner(false);
            }
            state.thrust.set_throttle(t, type);
        }

        if ((mgr.pathfindManager.goal.type & 1) == 0 && match_nudge)
        {
            Vector nudge = new Vector(0.0f, 0.0f, 0.0f);
            target.get().get_nudge_vec(ref nudge);
            float n = nudge.Magnitude();
            if (n > 0.1f)
            {
                float s = target.get().get_speed(n, IObject.ThrustEquipType.ThrustEquipType_Nudge);
                float own = owner.get_projected_throttle(s, IObject.ThrustEquipType.ThrustEquipType_Nudge);
                owner.set_nudge_vec(own * normalized(nudge));
            }
            else
            {
                state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
            }
        }
        return 0;
    }

    public override ushort get_type()
    {
        return 6;
    }

    public override void stop()
    {
        state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
        if (!keep_throttle)
        {
            state.thrust.set_throttle(0.0f, 0);
            state.thrust.engage_cruise(false);
        }
        state.thrust.engage_afterburner(false);
        mgr.pathfindManager.goal_position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void set_target(IObjRW? obj, in Vector o)
    {
        target.set(obj);
        offset = o;
        distance = 0.0f;
        mgr.pathfindManager.goal_position = target.get().get_position();
    }

    public void set_target(IObjRW? obj, float d)
    {
        target.set(obj);
        offset = new Vector(0.0f, 0.0f, 0.0f);
        distance = d;
        mgr.pathfindManager.goal_position = target.get().get_position();
    }

    public void set_match_cruise(bool on)
    {
        match_cruise = on;
    }

    public void set_keep_throttle(bool on)
    {
        keep_throttle = on;
    }

    public void set_match_nudge(bool on)
    {
        match_nudge = on;
    }

    public void set_use_afterburner(bool on)
    {
        use_afterburner = on;
    }

    public void set_catch_up_distance(float v)
    {
        catch_up_distance = v;
    }

    public void set_angle(float v)
    {
        angle = v;
    }
}

public partial class FaceIdea
{
    public FaceIdea()
    {
        target.set(null);
        direction = new Vector(0.0f, 0.0f, 0.0f);
        orientation = default;
        tolerance = MathConstants.Pi / 32;
        ease_angle = 0.61f;
        unknown9C = MathConstants.Pi / 16;
        face_mode = 0;
        use_up = false;
        speed_limit = TurnHelper.get_projected_turn_throttle(owner, 1.0f);
        max_throttle = 1.0f;
        angle = MathConstants.Pi;
        unknownBC = 0.98f;
    }

    public override bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        bool ok = base.init(o, s, m);
        if (ok)
        {
            float speed = TurnHelper.get_turn_speed(o, 1.0f, 0.0f);
            ease_angle = TurnHelper.get_angular_distance_travelled(owner, 0.0f, 0.0f, speed, TURN_TIME_LIMIT);
            unknown9C = MathConstants.Pi / 16;
            has_up = false;
        }
        return ok;
    }

    public override int update(float dt)
    {
        if (owner == null)
        {
            return 3;
        }

        PathfindManager.Goal avoid = mgr.pathfindManager.goal;
        Vector throttle = new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 target_orient = new Matrix3();
        switch (face_mode)
        {
            case 0:
                return 3;

            case 1:
            {
                if (target.get() == null)
                {
                    return 2;
                }
                Vector w = target.get().get_angular_velocity();
                Vector to = TurnHelper.get_center(target.get()) - state.info.get_center();
                if (use_up && w.MagnitudeSquared() < 0.01)
                {
                    Vector up = TurnHelper.get_orientation(target.get()).GetJ();
                    target_orient = TurnHelper.get_orientation(state.info.get_orientation(), to, in up);
                }
                else if (state.thrust.get_level_status())
                {
                    target_orient = TurnHelper.get_level_orientation(state.info.get_orientation(), to,
                        mgr.get_ship_up_direction());
                }
                else
                {
                    target_orient = TurnHelper.get_orientation(state.info.get_orientation(), to,
                        in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
                }
                break;
            }

            case 2:
            {
                Vector to = position - state.info.get_center();
                if (use_up)
                {
                    Vector up = up_orientation.GetJ();
                    target_orient = TurnHelper.get_orientation(state.info.get_orientation(), to, in up);
                }
                else if (state.thrust.get_level_status())
                {
                    target_orient = TurnHelper.get_level_orientation(state.info.get_orientation(), to,
                        mgr.get_ship_up_direction());
                }
                else
                {
                    target_orient = TurnHelper.get_orientation(state.info.get_orientation(), to,
                        in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
                }
                break;
            }

            case 3:
                if (state.thrust.get_level_status())
                {
                    target_orient = TurnHelper.get_level_orientation(state.info.get_orientation(), direction,
                        mgr.get_ship_up_direction());
                }
                else
                {
                    target_orient = TurnHelper.get_orientation(state.info.get_orientation(), direction,
                        in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
                }
                break;

            case 4:
                target_orient = orientation;
                break;

            case 5:
                target_orient = state.info.get_orientation();
                if (state.info.is_player() && !(mgr.get_camera_level_status() && state.thrust.get_level_status()))
                {
                    throttle = TurnHelper.rotate(state.info.get_orientation(), turn_throttle.X, turn_throttle.Y,
                        turn_throttle.Z);
                }
                else
                {
                    throttle = turn_throttle;
                    TurnHelper.add_roll(state.info, mgr.get_ship_up_direction(), ref target_orient, ref throttle, false);
                }
                state.thrust.set_axis_throttle(throttle);
                return 0;
        }

        if ((avoid.type & 2) != 0)
        {
            Vector to = avoid.point - state.info.get_center();
            if (state.thrust.get_level_status())
            {
                target_orient = TurnHelper.get_level_orientation(state.info.get_orientation(), to,
                    mgr.get_ship_up_direction());
            }
            else
            {
                target_orient = TurnHelper.get_orientation(state.info.get_orientation(), to,
                    in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
            }
        }
        if (state.info.is_player())
        {
            mgr.level_ship_up(true);
        }
        throttle = TurnHelper.get_angular_throttle(state.info.get_orientation(), target_orient, ref angle);
        if ((state.info.is_player() && mgr.get_camera_level_status() && state.thrust.get_level_status()) ||
            !state.info.is_player())
        {
            TurnHelper.add_roll(state.info, mgr.get_ship_up_direction(), ref target_orient, ref throttle, true);
        }

        if (target.get() != null && TurnHelper.get_current_speed(target.get()) > 1.0)
        {
            ref readonly Vector center = ref state.info.get_center();
            Vector to = normalized(TurnHelper.get_center(target.get()) - center);
            Vector ahead = normalized(TurnHelper.get_center(target.get()) + target.get().get_velocity() - center);
            float a = (float)global::System.Math.Acos(TurnHelper.clamped_dot(to, ahead));
            throttle = TurnHelper.get_turn_throttle(owner, throttle, target_orient, a, 0.35f, true);
        }
        else
        {
            throttle = TurnHelper.get_turn_throttle(owner, throttle, target_orient, 0.0f, ease_angle, true);
        }
        float m = Vector.Dot(throttle, throttle);
        if (m > max_throttle * max_throttle)
        {
            throttle *= 1.0f / (float)global::System.Math.Sqrt(m);
            throttle = max_throttle * throttle;
        }
        if (has_up)
        {
            throttle += TurnHelper.rotate(state.info.get_orientation(), up.X, up.Y, up.Z);
        }
        has_up = false;
        state.thrust.set_axis_throttle(throttle);
        return angle < tolerance ? 1 : 0;
    }

    public override ushort get_type()
    {
        return 0x10;
    }

    public override void stop()
    {
        state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
    }

    public void face_object(IObjRW? obj)
    {
        if (obj != null)
        {
            face_mode = 1;
            target.set(obj);
        }
        else
        {
            face_mode = 0;
            target.set(null);
        }
    }

    public void face_position(in Vector pos)
    {
        face_mode = 2;
        position = pos;
    }

    public void face_direction(in Vector dir)
    {
        face_mode = 3;
        direction = dir;
    }

    public void face_orientation(in Matrix3 orient)
    {
        face_mode = 4;
        orientation = orient;
    }

    public void turn(in Vector t)
    {
        face_mode = 5;
        turn_throttle = t;
    }

    public void set_speed_limit(float speed)
    {
        speed_limit = speed;
        max_throttle = TurnHelper.get_projected_turn_throttle(owner, speed);
    }

    public void set_up(in Vector u)
    {
        if (u.X == 0.0f && u.Y == 0.0f && u.Z == 0.0f)
        {
            has_up = false;
        }
        else
        {
            has_up = true;
            up = u;
        }
    }

    public void set_tolerance(float a)
    {
        tolerance = a;
    }

    public void set_throttle(float t)
    {
        max_throttle = t;
    }
}

public partial class StopIdea
{
    public override bool init(IObjRW? arg0, PilotState? arg1, IBehaviorManager? arg2)
    {
        return true;
    }

    public override int update(float arg0)
    {
        return 0;
    }

    public override ushort get_type()
    {
        return 2;
    }

    public override void stop()
    {
    }
}

public partial interface DirectionPicker
{
    void set_weights(float left, float right, float up, float down)
    {
        weight[0] = left;
        weight[1] = right;
        weight[2] = up;
        weight[3] = down;
    }

    int pick()
    {
        float w0 = last == 1 ? 0.0f : weight[0];
        float w1 = last == 2 ? 0.0f : weight[1];
        float w2 = last == 3 ? 0.0f : weight[2];
        float w3 = last == 4 ? 0.0f : weight[3];
        float r = CRuntime.rand() * (w3 + w2 + w1 + w0) * (1.0f / 32768.0f);
        if (r < w0)
        {
            last = 1;
        }
        else if (r < w1 + w0)
        {
            last = 2;
        }
        else if (r < w2 + w1 + w0)
        {
            last = 3;
        }
        else
        {
            last = 4;
        }
        return last;
    }
}

public partial class DodgeIdea
{
    public DodgeIdea()
    {
        interval_time = 5.0f;
        interval_variance = 0.0f;
        cone_angle = MathConstants.Pi / 3;
        cone_angle_variance = 0.0f;
        waggle_axis_cone_angle = 0.0f;
        roll_angle = 0.0f;
        distance = 150.0f;
        distance_factor = 0.0f;
        distance_variance = 0.2f;
        timer = 0.0f;
        has_direction = false;
        threat.set(null);
        has_threat = false;
        orientation = default;
        slide_direction = new Vector(0.0f, 0.0f, 0.0f);
        turn_throttle = 1.0f;
        slide_throttle = 1.0f;
        use_axis = false;
        corkscrew_throttle = new Vector(0.1f, 0.0f, 1.0f);
        roll_flip = false;
        unknownD9 = false;
        afterburner = false;
        speed_factor = 1.0f;
        style = 1;
        unknownC4 = 30.0f;
    }

    public override bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        return base.init(o, s, m);
    }

    public override int update(float dt)
    {
        if (owner == null)
        {
            return 3;
        }

        PathfindManager.Goal avoid = mgr.pathfindManager.goal;
        timer -= dt;
        float angle = 0.0f;
        if (timer <= 0.0f)
        {
            float r = CRuntime.rand() * (1.0f / 32768.0f);
            timer = interval_time - interval_variance * interval_time * r;
            distance_factor = CRuntime.rand() * distance_variance * (1.0f / 32768.0f) + 1.0f;
            Vector dir = default;
            if (mgr.pathfindManager.get_zone_direction(ref dir) == 0)
            {
                Matrix3 m = TurnHelper.get_orientation(state.info.get_orientation(), dir,
                    in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
                orientation = TurnHelper.get_random_orientation(m, MathConstants.Pi / 16, 0.0f);
            }
            else
            {
                switch (style)
                {
                    case 2:
                    {
                        Vector random = RandomVector(1.0f);
                        if (Vector.Dot(random, slide_direction) > 0.7f)
                        {
                            slide_direction = -random;
                        }
                        else
                        {
                            slide_direction = random;
                        }
                        break;
                    }

                    case 1:
                    {
                        float cone = (1.0f - CRuntime.rand() * cone_angle_variance * (1.0f / 32768.0f)) * cone_angle;
                        Matrix3 m = new Matrix3();
                        if (has_direction)
                        {
                            m = TurnHelper.get_orientation(state.info.get_orientation(), dodge_direction,
                                in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
                        }
                        else
                        {
                            Vector away = -state.info.get_orientation().GetK();
                            if (threat.get() != null)
                            {
                                Vector heading = TurnHelper.get_heading(threat.get());
                                away = has_threat ? heading : -heading;
                            }
                            m = TurnHelper.get_orientation(state.info.get_orientation(), away,
                                in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
                        }
                        if (state.info.is_player())
                        {
                            Matrix3 level = new Matrix3();
                            if (state.thrust.get_level_status() &&
                                TurnHelper.is_aligned(dodge_direction, ref level, 0.999f,
                                    in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>()))
                            {
                                orientation = TurnHelper.get_random_orientation(level, cone, 0.0f);
                            }
                            else
                            {
                                orientation =
                                    TurnHelper.get_random_orientation(state.info.get_orientation(), cone, roll_angle);
                            }
                        }
                        else
                        {
                            orientation = TurnHelper.get_random_orientation(m, cone, roll_angle);
                        }
                        break;
                    }

                    case 0:
                    {
                        float cone = (1.0f - CRuntime.rand() * cone_angle_variance * (1.0f / 32768.0f)) * cone_angle;
                        float r2 = CRuntime.rand() * (1.0f / 32768.0f);
                        float roll = r2 * waggle_axis_cone_angle * 2.0f - waggle_axis_cone_angle;
                        Vector up = new Vector(0.0f, 1.0f, 0.0f);
                        Vector ahead = has_direction ? dodge_direction : -state.info.get_orientation().GetK();
                        orientation = TurnHelper.get_orientation(state.info.get_orientation(), ahead, in up);
                        switch (((DirectionPicker)this).pick())
                        {
                            case 1:
                                orientation.YRotateRight(cone);
                                orientation.XRotateRight(roll);
                                break;

                            case 2:
                                orientation.YRotateRight(-cone);
                                orientation.XRotateRight(roll);
                                break;

                            case 3:
                                orientation.XRotateRight(cone);
                                orientation.YRotateRight(roll);
                                break;

                            case 4:
                                orientation.XRotateRight(-cone);
                                orientation.YRotateRight(roll);
                                break;
                        }
                        break;
                    }

                    case 3:
                        if (roll_flip)
                        {
                            corkscrew_throttle.Z = -corkscrew_throttle.Z;
                        }
                        break;
                }
            }
        }

        if (avoid.type == 2)
        {
            orientation = TurnHelper.get_orientation(state.info.get_orientation(), avoid.point - state.info.get_center(),
                in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
        }

        float t = throttle;
        if (threat.get() != null && !state.info.is_player())
        {
            float d = TurnHelper.get_distance(state.info, threat.get());
            if (has_threat)
            {
                float speed = TurnHelper.get_speed(threat.get(), 1.0f, 1);
                float hold = distance_factor * distance;
                if (d > hold + 5.0)
                {
                    speed *= speed_factor;
                }
                else if (d < hold - 5.0)
                {
                    speed = TurnHelper.get_speed(owner, 1.0f, 1);
                }
                if (speed < 50.0)
                {
                    speed = 50.0f;
                }
                t = TurnHelper.get_projected_throttle(owner, speed, 1);
            }
        }

        if (state.surroundings.afterburner_active())
        {
            afterburner = true;
            state.thrust.engage_afterburner(true);
            t = 1.0f;
        }
        else
        {
            if (afterburner)
            {
                state.thrust.engage_afterburner(false);
            }
            afterburner = false;
        }
        state.thrust.set_throttle(t, 0);

        switch (style)
        {
            case 2:
                if (avoid.type == 0)
                {
                    if (global::System.Math.Abs((double)Vector.Dot(state.info.get_orientation().GetK(), slide_direction)) < 0.9999f)
                    {
                        Vector side = Vector.Cross(slide_direction, state.info.get_orientation().GetK());
                        state.thrust.ramp_nudge_vec(slide_throttle * normalized(side), dt);
                    }
                    else
                    {
                        state.thrust.set_nudge_vec(state.info.get_orientation().GetI());
                    }
                    Matrix3 level = TurnHelper.get_level_orientation(state.info.get_orientation(),
                        -state.info.get_orientation().GetK(), new Vector(0.0f, 1.0f, 0.0f));
                    Vector turn = TurnHelper.get_angular_throttle(state.info.get_orientation(), level, ref angle);
                    TurnHelper.add_roll(state.info, mgr.get_ship_up_direction(), ref level, ref turn, true);
                    turn = TurnHelper.get_turn_throttle(state.ship.get(), turn, level, 0.0f, MathConstants.Pi / 8, true);
                    if (state.surroundings.roll_active())
                    {
                        turn = TurnHelper.rotate(state.info.get_orientation(), 0.0f, 0.0f, 1.0f);
                    }
                    state.thrust.set_axis_throttle(turn);
                }
                break;

            case 0:
            case 1:
            {
                Vector turn = TurnHelper.get_angular_throttle(state.info.get_orientation(), orientation, ref angle);
                turn = turn * turn_throttle;
                TurnHelper.add_roll(state.info, mgr.get_ship_up_direction(), ref orientation, ref turn, true);
                turn = TurnHelper.get_turn_throttle(state.ship.get(), turn, orientation, 0.0f, MathConstants.Pi / 8, true);
                if (state.surroundings.roll_active())
                {
                    turn = TurnHelper.rotate(state.info.get_orientation(), 0.0f, 0.0f, 1.0f);
                }
                state.thrust.set_axis_throttle(turn);
                break;
            }

            case 3:
                state.thrust.set_axis_throttle(TurnHelper.rotate(state.info.get_orientation(), corkscrew_throttle.X,
                    corkscrew_throttle.Y, corkscrew_throttle.Z));
                break;
        }
        return 0;
    }

    public override ushort get_type()
    {
        return 0x12;
    }

    public override void stop()
    {
        timer = 0.0f;
        state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
        state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
        state.thrust.engage_afterburner(false);
        distance_factor = 0.0f;
    }

    public void set_waggle_axis_cone_angle(float a)
    {
        waggle_axis_cone_angle = a;
    }

    public void set_direction(in Vector dir)
    {
        dodge_direction = dir;
        has_direction = true;
    }

    public void set_threat(IObjRW? obj)
    {
        threat.set(obj);
        has_threat = true;
    }

    public void set_turn_throttle(float t)
    {
        turn_throttle = t;
    }

    public void set_style(int s)
    {
        style = s;
    }

    public void set_slide_throttle(float t)
    {
        slide_throttle = t;
    }

    public void set_corkscrew_turn_throttle(float t)
    {
        corkscrew_throttle.X = t;
    }

    public void set_roll_throttle(float t)
    {
        corkscrew_throttle.Z = t;
    }

    public void set_roll_flip(bool flip)
    {
        roll_flip = flip;
    }

    public void set_interval_time(float time)
    {
        interval_time = time;
    }

    public void set_interval_variance(float percent)
    {
        interval_variance = percent;
    }

    public void set_cone_angle(float a)
    {
        cone_angle = a;
    }

    public void set_cone_angle_variance(float percent)
    {
        cone_angle_variance = percent;
    }

    public void set_roll_angle(float a)
    {
        roll_angle = a;
    }

    public void set_distance(float d)
    {
        distance = d;
    }

    public void set_throttle(float t)
    {
        throttle = t;
    }
}

public partial class BreakAwayIdea
{
    public BreakAwayIdea()
    {
        target.set(null);
        throttle = 1.0f;
        turn_throttle = 1.0f;
        roll_throttle = 1.0f;
        interval_time = 100000.0f;
        timer = 100000.0f;
        style = 0;
        unknown44 = false;
        reverse_time = 0.0f;
        reverse_timer = 0.0f;
        reversing = false;
        afterburner_delay = 0.0f;
        afterburner_timer = 0.0f;
        is_threat = true;
        break_distance = 350.0f;
        unknown3C = true;
        attempt_reverse_time = 4.0f;
        max_reverse_time = 6.0f;
        reverse_distance = 100.0f;
    }

    public override bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        return base.init(o, s, m);
    }

    public override int update(float dt)
    {
        if (owner == null)
        {
            return 3;
        }

        Vector dir = default;
        if (mgr.pathfindManager.get_zone_direction(ref dir) == 0)
        {
            Matrix3 m = TurnHelper.get_orientation(state.info.get_orientation(), dir,
                in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
            Matrix3 zone = TurnHelper.get_random_orientation(m, MathConstants.Pi / 16, 0.0f);
            float angle = 0.0f;
            Vector turn = TurnHelper.get_angular_throttle(state.info.get_orientation(), zone, ref angle);
            if (angle > MathConstants.Pi / 16)
            {
                TurnHelper.add_roll(state.info, mgr.get_ship_up_direction(), ref zone, ref turn, true);
                state.thrust.set_axis_throttle(turn);
            }
            else
            {
                state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
            }
            state.thrust.set_throttle(1.0f, 0);
            return 0;
        }

        timer += dt;
        if (timer >= interval_time)
        {
            Vector up = new Vector(0.0f, 1.0f, 0.0f);
            orientation = TurnHelper.get_orientation(state.info.get_orientation(), -state.info.get_orientation().GetK(),
                in up);
            switch (((DirectionPicker)this).pick())
            {
                case 1:
                    orientation.YRotateRight(2.0f * MathConstants.Pi / 3.0f);
                    break;

                case 2:
                    orientation.YRotateRight(-(2.0f * MathConstants.Pi / 3.0f));
                    break;

                case 3:
                    orientation.XRotateRight(2.0f * MathConstants.Pi / 3.0f);
                    break;

                case 4:
                    orientation.XRotateRight(-2.0f * MathConstants.Pi / 3.0f);
                    break;
            }
            timer = 0.0f;
        }

        switch (style)
        {
            case 0:
            {
                state.thrust.set_axis_throttle(TurnHelper.rotate(state.info.get_orientation(), 0.0f, 0.0f, roll_throttle));
                state.thrust.set_throttle(throttle, 0);
                afterburner_timer += dt;
                if (afterburner_timer >= afterburner_delay)
                {
                    state.thrust.engage_afterburner(true);
                }
                if (target.get() == null)
                {
                    return 0;
                }
                if (!TurnHelper.is_reachable(state.info, target.get(), break_distance))
                {
                    return 1;
                }
                break;
            }

            case 1:
            {
                state.thrust.set_throttle(throttle, 0);
                Vector away = -owner.get_orientation().GetK();
                if (target.get() != null)
                {
                    away = is_threat ? -target.get().get_orientation().GetK() : target.get().get_orientation().GetK();
                }
                if (Vector.Dot(state.info.get_heading(), away) > 0.0f)
                {
                    Vector turn = TurnHelper.get_angular_throttle(state.info.get_orientation(), orientation,
                        ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>());
                    turn *= turn_throttle;
                    turn = TurnHelper.get_turn_throttle(owner, turn, orientation, 0.0f, 1.0f, true);
                    TurnHelper.add_roll(state.info, mgr.get_ship_up_direction(), ref orientation, ref turn, false);
                    state.thrust.set_axis_throttle(turn);
                    return 0;
                }
                state.thrust.set_axis_throttle(TurnHelper.rotate(state.info.get_orientation(), 0.0f, 0.0f, roll_throttle));
                afterburner_timer += dt;
                if (afterburner_timer >= afterburner_delay)
                {
                    state.thrust.engage_afterburner(true);
                }
                if (!TurnHelper.is_reachable(state.info, target.get(), break_distance))
                {
                    return 1;
                }
                break;
            }

            case 2:
                if (reverse_time < attempt_reverse_time)
                {
                    switch (reverse())
                    {
                        case 0:
                            reverse_timer += dt;
                            if (reverse_timer > max_reverse_time)
                            {
                                reverse_timer = 0.0f;
                                return 1;
                            }
                            break;

                        case 1:
                            reverse_time = 0.0f;
                            reverse_timer = 0.0f;
                            return 1;

                        case 2:
                            reversing = false;
                            reverse_time += dt;
                            break;
                    }
                }
                else
                {
                    reverse_time = 0.0f;
                    reverse_timer = 0.0f;
                    reversing = false;
                }
                break;
        }
        return 0;
    }

    public int reverse()
    {
        if (target.get() == null)
        {
            return 2;
        }
        bool clear = false;
        if (!reversing)
        {
            clear = TurnHelper.is_clear(target.get().get_position(), owner, -0.9999f);
            if (clear)
            {
                state.thrust.set_nudge_vec(new Vector(1.0f, 0.0f, 0.0f));
            }
            else
            {
                state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
            }
        }
        state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
        float d = TurnHelper.get_distance(state.info, target.get());
        if (reversing ||
            (d < reverse_distance && TurnHelper.is_clear(target.get().get_position(), owner, -0.707f) && !clear))
        {
            reversing = true;
            state.thrust.set_throttle(-1.0f, 0);
            if (target.get() != null && TurnHelper.is_facing(state.info, target.get(), 0.0f))
            {
                reversing = false;
                return 1;
            }
            return 0;
        }
        reversing = false;
        return 2;
    }

    public void set_reverse_distance(float d)
    {
        reverse_distance = d;
    }

    public void set_afterburner_delay(float delay)
    {
        afterburner_delay = delay;
    }

    public override ushort get_type()
    {
        return 0x52;
    }

    public override void stop()
    {
        timer = 100000.0f;
        afterburner_timer = 0.0f;
        state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
        if (!state.info.is_player())
        {
            state.thrust.engage_afterburner(false);
        }
    }

    public void set_target(IObjRW? obj)
    {
        target.set(obj);
        is_threat = false;
    }

    public void set_threat(IObjRW? obj)
    {
        target.set(obj);
        is_threat = true;
    }

    public void set_interval_time(float time)
    {
        interval_time = time;
    }

    public void set_turn_throttle(float t)
    {
        turn_throttle = t;
    }

    public void set_roll_throttle(float t)
    {
        roll_throttle = t;
    }

    public void set_style(int s)
    {
        style = s;
    }

    public void set_throttle(float t)
    {
        throttle = t;
    }

    public void set_attempt_reverse_time(float time)
    {
        attempt_reverse_time = time;
    }
}

public partial class DodgeMissileIdea
{
    public DodgeMissileIdea()
    {
    }

    public override bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        return base.init(o, s, m);
    }

    public override int update(float arg0)
    {
        if (owner == null)
        {
            return 3;
        }
        if (missile.get() == null)
        {
            return 1;
        }

        Vector dir = default;
        if (mgr.pathfindManager.get_zone_direction(ref dir) == 0)
        {
            Matrix3 m = TurnHelper.get_orientation(state.info.get_orientation(), dir,
                in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
            Matrix3 zone = TurnHelper.get_random_orientation(m, MathConstants.Pi / 16, 0.0f);
            float angle = 0.0f;
            Vector turn = TurnHelper.get_angular_throttle(state.info.get_orientation(), zone, ref angle);
            if (angle > MathConstants.Pi / 16)
            {
                TurnHelper.add_roll(state.info, mgr.get_ship_up_direction(), ref zone, ref turn, true);
                state.thrust.set_axis_throttle(turn);
            }
            else
            {
                state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
            }
            state.thrust.set_throttle(1.0f, 0);
            return 0;
        }

        switch (style)
        {
            case 0:
                state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
                state.thrust.set_throttle(1.0f, 0);
                state.thrust.engage_afterburner(true);
                break;

            case 1:
            {
                Vector away = normalized(missile.get().get_position() - state.info.get_center());
                Vector side = default;
                if (global::System.Math.Abs((double)Vector.Dot(away, state.info.get_orientation().GetK())) < EVADE_DOT_LIMIT)
                {
                    side = Vector.Cross(away, state.info.get_orientation().GetK());
                }
                else
                {
                    side = Vector.Cross(away, state.info.get_orientation().GetJ());
                }
                side = normalized(side);
                Vector up = state.info.get_orientation().GetJ();
                Matrix3 target = TurnHelper.get_orientation(state.info.get_orientation(), side, in up);
                Vector turn = TurnHelper.get_angular_throttle(state.info.get_orientation(), target,
                    ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>());
                TurnHelper.add_roll(state.info, mgr.get_ship_up_direction(), ref target, ref turn, true);
                state.thrust.set_axis_throttle(turn);
                state.thrust.set_throttle(1.0f, 0);
                state.thrust.engage_afterburner(true);
                break;
            }

            case 2:
            {
                Vector away = normalized(missile.get().get_position() - state.info.get_center());
                if (global::System.Math.Abs((double)Vector.Dot(away, state.info.get_orientation().GetK())) > EVADE_DOT_LIMIT)
                {
                    state.thrust.set_nudge_vec(normalized(Vector.Cross(away, state.info.get_orientation().GetJ())));
                }
                break;
            }
        }
        return 0;
    }

    public override ushort get_type()
    {
        return 0x56;
    }

    public override void stop()
    {
        state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
        state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
        state.thrust.engage_afterburner(false);
    }

    public void set_missile(IObjRW? m)
    {
        missile.set(m);
    }

    public void set_style(int s)
    {
        style = s;
    }
}

public partial class IdleIdea
{
    public IdleIdea()
    {
    }

    public override bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        return base.init(o, s, m);
    }

    public override int update(float arg0)
    {
        if (owner == null)
        {
            return 3;
        }
        state.thrust.set_throttle(0.0f, 2);
        state.thrust.set_throttle(0.0f, 0);
        state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
        state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
        state.thrust.set_strafe_dir((StrafeDir)0);
        state.thrust.engage_afterburner(false);
        return 0;
    }

    public override ushort get_type()
    {
        return 0x12;
    }

    public override void stop()
    {
    }
}

public partial class SplineMoveIdea
{
    public SplineMoveIdea()
    {
        cruise_engine = false;
        end_cruise = 0;
        search_step = 10.0f;
        arrive_distance = 50.0f;
        throttle = 1.0f;
    }

    public override bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        bool ok = base.init(o, s, m);
        if (ok)
        {
            move.init(o, s, m);
            face.init(o, s, m);
            spline = null;
            set_target_object(0);
            t = 0.0f;
        }
        return ok;
    }

    public override int update(float dt)
    {
        if (!initialized || spline == null || owner == null)
        {
            return 3;
        }

        SpeedLimit limit = new SpeedLimit();
        if (state.formation.get_speed_limit(limit))
        {
            move.set_throttle(limit.throttle);
        }

        Vector pos = state.info.get_center();
        float t0 = spline.get_t_from_point(pos, t, search_step / length);
        t = t0;
        Vector v = owner.get_velocity();
        Vector dir = v.Magnitude() < 1.0f ? state.info.get_heading() : normalized(v);
        Vector look = dir * stop_distance + pos;
        float t1 = spline.get_t_from_point(look, t0, search_step / length);

        float th = 1.0f;
        Vector next = default;
        if (!cruise_engine)
        {
            next = spline.calculate_spline_vector((state.info.get_radius() + 50.0f) / length + t1);
            Vector d = next - look;
            float f;
            if (d.Magnitude() < 0.9999f)
            {
                f = 1.0f;
            }
            else
            {
                f = TurnHelper.clamped_dot(normalized(d), dir);
                if (f < 0.1f)
                {
                    f = 0.1f;
                }
            }
            float speed = TurnHelper.get_coast_speed(owner, f * stop_distance);
            th = TurnHelper.get_projected_throttle(owner, speed, 1);
        }
        else
        {
            next = spline.calculate_spline_vector((state.info.get_radius() + 200.0f) / length + t1);
            move.set_mode(2);
        }
        if (th >= limit.throttle)
        {
            th = limit.throttle;
        }
        if (th > throttle)
        {
            th = throttle;
        }
        move.set_throttle(th);
        move.set_turn_rate(MathConstants.Pi);
        move.set_target_position(spline.points[2]);
        move.mgr.pathfindManager.dock_id = 0x30038010;
        int r = move.update(dt);
        if (t1 < 1.0)
        {
            face.face_position(next);
        }
        else
        {
            face.face_direction(spline.points[3] - spline.points[2]);
        }
        face.update(dt);
        if (r == 1 || t0 > 1.0)
        {
            Vector d = normalized(spline.points[3] - spline.points[2]);
            float back = -arrive_distance - 1.0f;
            if (TurnHelper.is_clear(new Vector(d.X * back, d.Y * back, d.Z * back) + spline.points[2], owner, 0.0f))
            {
                move.set_cruise(end_cruise);
                stop();
                return 1;
            }
        }
        return 0;
    }

    public override ushort get_type()
    {
        return 0x16;
    }

    public override void stop()
    {
        set_target_object(0);
        move.stop();
        face.stop();
        state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
        t = 0.0f;
    }

    public void start(ICRSplineSegment? s)
    {
        move.set_arrive_distance(arrive_distance);
        spline = s;
        move.set_cruise(2);
        move.set_engine_kill_on_turn(false);
        speed = TurnHelper.get_speed(owner, 1.0f, 1);
        stop_distance = TurnHelper.get_stop_distance(owner, speed);
        length = spline.get_spline_length();
    }

    public float get_progress()
    {
        return face.angle;
    }

    public void set_cruise(int cruise)
    {
        end_cruise = cruise;
    }

    public void set_cruise_engine(bool on)
    {
        cruise_engine = on;
        move.set_mode(on ? 2 : 0);
    }

    public void set_throttle(float th)
    {
        throttle = th;
    }

    public void set_speed_limit(float speed)
    {
        throttle = TurnHelper.get_projected_throttle(owner, speed, 1);
    }
}

public partial class AfterburnerIdea
{
    public AfterburnerIdea()
    {
    }

    public override bool init(IObjRW? o, PilotState? s, IBehaviorManager? m)
    {
        return base.init(o, s, m);
    }

    public override int update(float arg0)
    {
        if (owner == null)
        {
            return 3;
        }
        state.thrust.engage_afterburner(true);
        state.thrust.set_throttle(1.0f, 0);
        return 0;
    }

    public override ushort get_type()
    {
        return 2;
    }

    public override void stop()
    {
        state.thrust.engage_afterburner(false);
    }
}

internal static partial class Ideas_cpp
{
    internal const float TURN_TIME_LIMIT = 1000.0f;
    internal const float CRUISE_STOP_TIME = 3.0f;
    internal const float EVADE_DOT_LIMIT = 0.7f;
}
