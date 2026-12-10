
namespace Liberty.Game.Common;
using static Liberty.Game.Common.BehaviorClasses_cpp;

public partial class BuzzBehavior
{
    public BuzzBehavior(int type) : base(type)
    {
        afterburner_delay = 1.5f;
        buzz_state = HEAD_TOWARD;
        head_toward_style = 0;
        pass_by_style = 0;
        pass_by_timer = 0.0f;
        head_away_timer = 0.0f;
        roll_throttle = 0.0f;
        engine_throttle = 1.0f;
        turn_throttle = 1.0f;
        unknown328 = 1.5f;
        head_toward_distance = 500.0f;
        pass_by_distance = 100.0f;
        unknown330 = 5.0f;
        pass_by_time = 3.0f;
        head_away_time = 6.0f;
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            unknown300 = 300.0f;
            unknown304 = false;
            move.init(owner, state, m);
            move.set_cruise(2);
            move.set_turn_rate(MathConstants.Pi);
            move.set_mode(0);
            move.set_arrive_distance(0.0f);
            face.init(owner, state, m);
            afterburner.init(owner, state, m);
            dodge.init(owner, state, m);
            break_away.init(owner, state, m);
        }
        return ok;
    }

    public override void activate()
    {
        base.activate();
        set_avoidance(true, 3);
        fly_along_distance = 300.0f;
        fly_along_timer = 0.0f;
        unknown304 = false;
        unknown2F4 = RandomVector(1.0f);
        fly_along_time = 5.0f;
        aligned_timer = 0.0f;
        buzz_state = HEAD_TOWARD;
        pass_by_timer = 0.0f;
        head_away_timer = 0.0f;

        Pub.AI.Personality.BuzzHeadTowardUseStruct head = state.personality.buzz_head_toward;
        Pub.AI.Personality.BuzzPassByUseStruct pass = state.personality.buzz_pass_by;

        float total = head.buzz_head_toward_style_weight[1];
        total += head.buzz_head_toward_style_weight[2];
        total += head.buzz_head_toward_style_weight[0];
        float r = CRuntime.rand() * total * (1.0f / 32768.0f);
        if (r < head.buzz_head_toward_style_weight[1])
        {
            head_toward_style = 1;
        }
        else if (r < head.buzz_head_toward_style_weight[2] + head.buzz_head_toward_style_weight[1])
        {
            head_toward_style = 2;
        }
        else
        {
            head_toward_style = 0;
        }

        total = pass.buzz_pass_by_style_weight[0];
        total += pass.buzz_pass_by_style_weight[2];
        total += pass.buzz_pass_by_style_weight[1];
        r = CRuntime.rand() * total * (1.0f / 32768.0f);
        if (r < pass.buzz_pass_by_style_weight[0])
        {
            pass_by_style = 1;
        }
        else if (r < pass.buzz_pass_by_style_weight[2] + pass.buzz_pass_by_style_weight[0])
        {
            pass_by_style = 2;
        }
        else
        {
            pass_by_style = 0;
        }

        head_toward_distance = head.buzz_min_distance_to_head_toward;
        r = CRuntime.rand() * (1.0f / 32768.0f);
        float spread = r * 2.0f - 1.0f;
        head_toward_distance *= spread * head.buzz_min_distance_to_head_toward_variance_percent + 1.0f;
        head_away_time = head.buzz_max_time_to_head_away;
        pass_by_distance = pass.buzz_distance_to_pass_by;
        pass_by_time = pass.buzz_pass_by_time;
        engine_throttle = head.buzz_head_toward_engine_throttle;
        turn_throttle = head.buzz_head_toward_turn_throttle;

        dodge.set_throttle(engine_throttle);
        dodge.set_cone_angle(head.buzz_dodge_cone_angle);
        dodge.set_cone_angle_variance(head.buzz_dodge_cone_angle_variance_percent);
        dodge.set_waggle_axis_cone_angle(head.buzz_dodge_waggle_axis_cone_angle);
        dodge.set_roll_angle(head.buzz_dodge_roll_angle);
        dodge.set_turn_throttle(head.buzz_dodge_turn_throttle);
        ((DirectionPicker)dodge).set_weights(head.buzz_dodge_direction_weight[0], head.buzz_dodge_direction_weight[1],
            head.buzz_dodge_direction_weight[2], head.buzz_dodge_direction_weight[3]);
        dodge.set_roll_throttle(head.buzz_head_toward_roll_throttle);
        dodge.set_roll_flip(head.buzz_head_toward_roll_flip_direction);
        dodge.set_slide_throttle(head.buzz_slide_throttle);
        ((DirectionPicker)break_away).set_weights(pass.buzz_break_direction_weight[0], pass.buzz_break_direction_weight[1],
            pass.buzz_break_direction_weight[2], pass.buzz_break_direction_weight[3]);
        roll_throttle = pass.buzz_pass_by_roll_throttle;
    }

    public override void deactivate()
    {
        face.stop();
        move.stop();
        afterburner.stop();
        dodge.stop();
        break_away.stop();
        base.deactivate();
    }

    public override int evaluate(float arg0)
    {
        int s = 2;
        if (head_away_timer >= head_away_time)
        {
            head_away_timer = 0.0f;
        }
        else if (!state.formation.is_following())
        {
            IObjRW? target = state.targets.get_target();
            if (target != null && (TurnHelper.get_dock_flags(target) & (OBJ_FIGHTER | OBJ_FREIGHTER)) != 0)
            {
                s = 1;
            }
        }
        return set_status(s);
    }

    protected void head_away()
    {
        IObjRW? target = state.targets.get_target();
        face.set_target_object(target.get_id());
        face.set_throttle(turn_throttle);
        face.face_object(target);
        if (state.surroundings.roll_active())
        {
            face.set_up(new Vector(0.0f, 0.0f, 1.0f));
        }
        face.update(dt);
        if (TurnHelper.is_facing(state.info, target, 0.0f))
        {
            afterburner.update(dt);
            move.set_throttle(1.0f);
        }
        else
        {
            afterburner.stop();
            move.set_throttle(engine_throttle);
        }
        move.set_target_object(target.get_id());
        move.set_direction(-state.info.get_orientation().GetK());
        move.update(dt);
    }

    public override int update()
    {
        ShipInfo target_info = new ShipInfo(owner, state.targets.get_target());
        if (owner == null || target_info.ship == null)
        {
            return result = 3;
        }

        Pub.AI.Personality.BuzzHeadTowardUseStruct head = state.personality.buzz_head_toward;
        Pub.AI.Personality.FormationUseStruct formation = state.personality.formation;
        int r = 1;
        if (buzz_state != HEAD_AWAY && TurnHelper.is_closing(state.info, target_info, 0.0f) &&
            TurnHelper.get_distance(state.info, target_info) < fly_along_distance)
        {
            ref readonly Matrix3 orient = ref target_info.get_orientation();
            face.face_orientation(orient);
            face.set_tolerance(MathConstants.Pi / 8);
            face.set_throttle(1.0f);
            if (face.update(dt) == 1)
            {
                if (aligned_timer > afterburner_delay)
                {
                    afterburner.update(dt);
                }
                aligned_timer += dt;
            }
            else
            {
                aligned_timer = 0.0f;
            }
            move.set_direction(orient);
            move.set_throttle(1.0f);
            move.update(dt);
            fly_along_timer += dt;
            r = fly_along_timer > fly_along_time ? 0 : 1;
        }
        else
        {
            fly_along_timer = 0.0f;
            Vector target_pos = target_info.get_center();

            if (buzz_state == HEAD_TOWARD)
            {
                if (!TurnHelper.is_within(state.info, target_info, head_toward_distance))
                {
                    afterburner.stop();
                    face.stop();
                    move.stop();
                    buzz_state = PASS_BY;
                    if (formation.break_apart_formation_on_buzz_head_toward)
                    {
                        state.formation.break_formation(formation.break_formation_on_buzz_head_toward_time);
                    }
                    if (formation.regroup_formation_on_buzz_head_toward)
                    {
                        state.formation.regroup();
                    }
                }
                else
                {
                    switch (head_toward_style)
                    {
                        case 0:
                            if (head.buzz_head_toward_roll_throttle == 0.0f)
                            {
                                afterburner.update(dt);
                                move.set_throttle(1.0f);
                                move.set_direction(-state.info.get_orientation().GetK());
                                move.update(dt);
                                face.face_direction(state.info.get_center() - target_pos);
                                face.set_throttle(1.0f);
                                if (state.surroundings.roll_active())
                                {
                                    face.set_up(new Vector(0.0f, 0.0f, 1.0f));
                                }
                                face.update(dt);
                            }
                            else
                            {
                                afterburner.update(dt);
                                dodge.set_style(3);
                                dodge.set_interval_time(head.buzz_dodge_interval_time);
                                dodge.set_interval_variance(head.buzz_dodge_interval_time_variance_percent);
                                dodge.update(dt);
                            }
                            break;

                        case 1:
                            afterburner.update(dt);
                            dodge.set_style(2);
                            dodge.set_interval_time(head.buzz_slide_interval_time);
                            dodge.set_interval_variance(head.buzz_slide_interval_time_variance_percent);
                            dodge.update(dt);
                            break;

                        case 2:
                            afterburner.update(dt);
                            dodge.set_style(0);
                            dodge.set_interval_time(head.buzz_dodge_interval_time);
                            dodge.set_interval_variance(head.buzz_dodge_interval_time_variance_percent);
                            dodge.update(dt);
                            break;
                    }
                    head_away_timer += dt;
                    r = head_away_timer < head_away_time ? 1 : 2;
                }
            }

            if (buzz_state == PASS_BY)
            {
                if (TurnHelper.is_within(state.info, target_info, pass_by_distance))
                {
                    face.stop();
                    move.stop();
                    if (state.surroundings.afterburner_active())
                    {
                        afterburner.update(dt);
                    }
                    else
                    {
                        afterburner.stop();
                    }
                    buzz_state = HEAD_AWAY;
                    if (formation.break_apart_formation_on_buzz_pass_by)
                    {
                        state.formation.break_formation(formation.break_formation_on_buzz_pass_by_time);
                    }
                    if (formation.regroup_formation_on_buzz_pass_by)
                    {
                        state.formation.regroup();
                    }
                    if (state.personality.buzz_pass_by.buzz_drop_bomb_on_pass_by)
                    {
                        state.maneuvers.drop_mines();
                    }
                }
                else if (!TurnHelper.is_within(state.info, target_info, head_toward_distance))
                {
                    engine_throttle = 1.0f;
                    turn_throttle = 1.0f;
                    head_away();
                    engine_throttle = head.buzz_head_toward_engine_throttle;
                    turn_throttle = head.buzz_head_toward_turn_throttle;
                    r = 0;
                }
                else
                {
                    float angle = TurnHelper.get_angle(state.info.get_orientation(), state.info.get_center(),
                        target_info.get_center());
                    switch (head_toward_style)
                    {
                        case 0:
                            if (angle < MathConstants.Pi / 8 && head.buzz_head_toward_roll_throttle != 0.0f)
                            {
                                dodge.set_style(3);
                                dodge.set_interval_time(head.buzz_dodge_interval_time);
                                dodge.set_interval_variance(head.buzz_dodge_interval_time_variance_percent);
                                dodge.update(dt);
                            }
                            else
                            {
                                head_away();
                            }
                            break;

                        case 1:
                            if (angle < MathConstants.Pi / 16)
                            {
                                dodge.set_style(2);
                                dodge.set_interval_time(head.buzz_slide_interval_time);
                                dodge.set_interval_variance(head.buzz_slide_interval_time_variance_percent);
                                dodge.update(dt);
                            }
                            else
                            {
                                head_away();
                            }
                            break;

                        case 2:
                            if (angle < MathConstants.Pi / 2)
                            {
                                dodge.set_style(0);
                                dodge.set_interval_time(head.buzz_dodge_interval_time);
                                dodge.set_interval_variance(head.buzz_dodge_interval_time_variance_percent);
                                dodge.set_direction(target_info.get_center() - state.info.get_center());
                                dodge.update(dt);
                            }
                            else
                            {
                                head_away();
                            }
                            break;
                    }
                    r = 0;
                }
            }

            if (buzz_state == HEAD_AWAY)
            {
                pass_by_timer += dt;
                if (pass_by_timer < pass_by_time)
                {
                    switch (pass_by_style)
                    {
                        case 0:
                            break_away.set_turn_throttle(state.personality.buzz_pass_by.buzz_break_turn_throttle);
                            break_away.set_style(1);
                            break_away.set_target(target_info.ship);
                            break_away.update(dt);
                            break;

                        case 1:
                            face.set_target_object(0);
                            face.turn(new Vector(0.0f, 0.0f, roll_throttle));
                            face.update(dt);
                            move.set_target_object(0);
                            move.set_throttle(1.0f);
                            move.set_direction(-state.info.get_orientation().GetK());
                            move.update(dt);
                            break;

                        case 2:
                            state.thrust.set_engine(false);
                            face.face_object(target_info.ship);
                            face.set_throttle(1.0f);
                            face.update(dt);
                            break;
                    }
                    r = 0;
                }
                else
                {
                    pass_by_timer = 0.0f;
                    head_away_timer = 0.0f;
                    buzz_state = HEAD_TOWARD;
                    r = 2;
                }
            }
        }

        if (state.surroundings.evade_break_active())
        {
            r = 2;
        }
        return result = r;
    }
}

public partial class FreeFlightBehavior
{
    public FreeFlightBehavior(int type) : base(type)
    {
        throttle_set = true;
    }

    public override void activate()
    {
        activate_Own();
        directed = true;
        first_update = true;
        unknown3FC = false;
        move.set_turn_rate(MathConstants.Pi);
        arrive_distance = 0.0f;
        move.set_arrive_distance(0.0f);
        move.set_unknown58(false);
        move.set_cruise(2);
        set_avoidance(state.thrust.get_auto_avoidance(), 3);
        goto_mode = 1;
        turning = true;
        turn = new Vector(0.0f, 0.0f, 0.0f);
        owner.get_throttle(ref throttle);
        owner.is_cruise_active(ref cruise);
        if (throttle < 0.0f)
        {
            throttle = 1.0f;
            brake_reverse = true;
        }
        else
        {
            brake_reverse = false;
        }
        target_position = new Vector(1000000.0f, 1000000.0f, 1000000.0f);
    }

    public override void deactivate()
    {
        deactivate_Own();
    }

    public override bool set_directive(Pub.AI.BaseOp? arg0)
    {
        finished = false;
        directed = true;
        turn = new Vector(0.0f, 0.0f, 0.0f);
        throttle = 0.0f;
        cruise = false;
        return true;
    }

    public override void update_engage_engine(bool engage)
    {
        engine_engaged = engage;
        cruise = false;
    }
}

public partial class FleeBehavior
{
    public FleeBehavior(int type) : base(type)
    {
        started = false;
        with_leader = false;
        destination = 0;
        reason = 4;
    }

    public override int evaluate(float arg0)
    {
        with_leader = false;
        int s = 2;
        if (state.personality.job.flee_when_leader_flees_style)
        {
            IObjRW? leader = state.formation.get_formation_leader();
            if (leader != null && GetBehaviorManager(leader).behaviorID == 4)
            {
                with_leader = true;
                started = true;
                reason = 1;
            }
        }
        if (started)
        {
            return set_status(0);
        }

        go = (GotoBehavior?)mgr.behaviors[2];
        dock = (DockBehavior?)mgr.behaviors[7];
        formation = mgr.behaviors[10];

        float shield = 0.0f;
        float max_shield = 0.0f;
        bool shield_up = false;
        state.ship.get().get_shield_status(ref shield, ref max_shield, ref shield_up);
        bool flee = (state.info.get_hit_points() + shield) / (state.info.get_max_hit_points() + max_shield) <
            state.personality.job.flee_when_hull_damaged_percent;
        if (flee)
        {
            reason = 2;
        }
        if (state.targets.threat > state.personality.get_toughness_ratio(state.personality.job.flee_scene_threat_style))
        {
            flee = true;
            reason = 0;
        }
        if (state.personality.job.flee_no_weapons_style && !state.maneuvers.has_weapons())
        {
            flee = true;
            reason = 3;
        }
        if (flee)
        {
            s = 0;
        }
        return set_status(s);
    }

    public override int update()
    {
        if (!started)
        {
            started = true;
            float range = 500.0f;
            int type = 0;
            uint obj = 0;
            Vector pos = default;
            if (!mgr.request_flee_destination(state.info.get_id(), reason, ref type, ref pos, ref obj, ref range))
            {
                type = 3;
                ref readonly Vector center = ref state.info.get_center();
                pos = new Vector(center.X + 10000.0f, center.Y, center.Z);
                range = 500.0f;
            }
            destination = type;
            switch (type)
            {
                case 1:
                case 3:
                {
                    Pub.AI.DirectiveGotoOp op = new Pub.AI.DirectiveGotoOp();
                    if (type == 3)
                    {
                        op.gotoType = 1;
                        op.position = pos;
                    }
                    else
                    {
                        op.gotoType = 0;
                        op.target = obj;
                    }
                    op.range = range;
                    resume = false;
                    IDirectiveInfo? current = mgr.get_current_directive();
                    if (current != null && current.behavior == BEHAVIOR_GOTO && go.get_directive(saved_goto))
                    {
                        resume = true;
                    }
                    go.set_directive(op);
                    go.activate();
                    break;
                }

                case 2:
                {
                    Pub.AI.DirectiveDockOp op = new Pub.AI.DirectiveDockOp();
                    op.target = obj;
                    resume = false;
                    IDirectiveInfo? current = mgr.get_current_directive();
                    if (current != null && current.behavior == BEHAVIOR_DOCK && dock.get_directive(saved_dock))
                    {
                        resume = true;
                    }
                    dock.set_directive(op);
                    dock.activate();
                    break;
                }

                default:
                    COMMON_ERROR("Common/Ai/BehaviorClasses.cpp", 644, "FleeBehavior::perform() has uninitialized flee type from callback. Come get Joel W");
                    break;
            }
        }

        if (with_leader)
        {
            formation.activate();
            formation.set_dt(dt);
            formation.update();
        }
        else
        {
            int r;
            switch (destination)
            {
                case 1:
                case 3:
                    go.set_dt(dt);
                    r = go.update();
                    break;

                case 2:
                    dock.set_dt(dt);
                    r = dock.update();
                    break;

                default:
                    r = 2;
                    break;
            }
            if (r == 2 || r == 3)
            {
                started = false;
                mgr.set_behavior_result(4, 0);
                return result = 2;
            }
        }
        return result = 1;
    }

    public override void activate()
    {
        go = (GotoBehavior?)mgr.behaviors[2];
        dock = (DockBehavior?)mgr.behaviors[7];
        formation = mgr.behaviors[10];
        if (started)
        {
            if (with_leader)
            {
                formation.activate();
            }
            else if (destination == 1 || destination == 3)
            {
                go.activate();
            }
            else if (destination == 2)
            {
                dock.activate();
            }
        }
    }

    public override void deactivate()
    {
        go = (GotoBehavior?)mgr.behaviors[2];
        dock = (DockBehavior?)mgr.behaviors[7];
        formation = mgr.behaviors[10];
        if (with_leader)
        {
            formation.deactivate();
            return;
        }
        switch (destination)
        {
            case 1:
            case 3:
                if (go != null)
                {
                    go.deactivate();
                    IDirectiveInfo? current = mgr.get_current_directive();
                    if (current != null && current.behavior == BEHAVIOR_GOTO && resume)
                    {
                        go.set_directive(saved_goto);
                    }
                }
                break;

            case 2:
                if (dock != null)
                {
                    dock.deactivate();
                    dock.finish();
                    IDirectiveInfo? current = mgr.get_current_directive();
                    if (current != null && current.behavior == BEHAVIOR_DOCK && resume)
                    {
                        dock.set_directive(saved_dock);
                    }
                }
                break;
        }
    }

    public override void notify(BehaviorEvent @event)
    {
        go = (GotoBehavior?)mgr.behaviors[2];
        dock = (DockBehavior?)mgr.behaviors[7];
        formation = mgr.behaviors[10];
        if (with_leader)
        {
            if (formation != null)
            {
                formation.notify(@event);
            }
            return;
        }
        switch (destination)
        {
            case 1:
            case 3:
                if (go != null)
                {
                    go.notify(@event);
                }
                break;

            case 2:
                if (dock != null)
                {
                    dock.notify(@event);
                }
                break;

            default:
                COMMON_ERROR("Common/Ai/BehaviorClasses.cpp", 778, "FleeBehavior::event_handler() has failed because of uninitialized values. Come get Joel W");
                break;
        }
    }
}

public partial class EvadeBehavior
{
    public EvadeBehavior(int type) : base(type)
    {
        threat.set(null);
        forced = false;
        dodge_more = false;
        mode = NONE;
        no_dodge = false;
        no_break = false;
        dodge_ahead_cos = 0.0f;
        break_time = 3.0f;
        threat_ahead_cos = 0.707f;
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            dodge.init(owner, state, m);
            dodge.set_cone_angle(MathConstants.Pi / 2);
            dodge.set_distance(50.0f);
            dodge.set_interval_time(6.0f);
            break_away.init(owner, state, m);
            dodge_missile.init(owner, state, m);
            face.init(owner, state, m);
            afterburner.init(owner, state, m);
            dodge_time = 10.0f;
            timer = 0.0f;
        }
        return ok;
    }

    public override int evaluate(float arg0)
    {
        int s = 2;
        if (state.personality.job.force_attack_formation && state.surroundings.evade_break_active())
        {
            forced = true;
            timer = dodge_time;
            s = 0;
        }
        if (state.surroundings.is_missile_near())
        {
            return set_status(0);
        }
        if (state.formation.is_following())
        {
            return set_status(2);
        }

        threat.set(state.surroundings.find_threat(state.personality.evade_dodge.evade_activate_range));
        if (threat.get() != null)
        {
            IObjRW? target = null;
            threat.get().get_target(ref target);
            if (target != null)
            {
                if (TurnHelper.get_current_speed(threat.get()) > 1.0f &&
                    TurnHelper.is_clear(threat.get().get_position(), owner, threat_ahead_cos) &&
                    target.get_id() == state.info.get_id())
                {
                    return set_status(1);
                }
                IObjRW?[] followers = new IObjRW?[16];
                int count = owner.get_formation_followers(followers, 16);
                for (int i = 0; i < count; i++)
                {
                    if (followers[i] != null && TurnHelper.is_clear(threat.get().get_position(), followers[i], threat_ahead_cos) &&
                        target.get_id() == followers[i].get_id())
                    {
                        return set_status(1);
                    }
                }
            }
        }
        return set_status(s);
    }

    public override void frame_update()
    {
        forced = false;
        if (state.personality.job.force_attack_formation)
        {
            forced = state.surroundings.evade_break_active();
        }
        if (forced)
        {
            timer = dodge_time;
        }
        if (!dodge_more)
        {
            dodge_more = state.surroundings.evade_dodge_more_active();
        }
    }

    public override int update()
    {
        if (!state.info.is_player() &&
            (threat.get() == null || !TurnHelper.is_clear(threat.get().get_position(), owner, threat_ahead_cos)))
        {
            return result = 2;
        }

        int old_mode = mode;
        if (state.surroundings.is_missile_near())
        {
            mode = MISSILE;
        }
        else if (state.surroundings.brake_reverse_active())
        {
            mode = FORMATION;
        }
        else if (!no_dodge && timer < dodge_time)
        {
            mode = DODGE;
        }
        else if (!no_break && break_time + dodge_time > timer)
        {
            mode = BREAK;
        }
        else
        {
            return result = 2;
        }

        if (old_mode != mode)
        {
            Pub.AI.Personality.FormationUseStruct formation = state.personality.formation;
            if (mode == DODGE)
            {
                if (formation.break_apart_formation_on_evade_dodge)
                {
                    state.formation.break_formation(formation.break_formation_on_evade_dodge_time);
                }
                if (formation.regroup_formation_on_evade_dodge)
                {
                    state.formation.regroup();
                }
            }
            if (mode == BREAK)
            {
                if (formation.break_apart_formation_on_evade_break)
                {
                    state.formation.break_formation(formation.break_formation_on_evade_break_time);
                }
                if (formation.regroup_formation_on_evade_break)
                {
                    state.formation.regroup();
                }
            }
            deactivate();
        }

        timer += dt;
        switch (mode)
        {
            case MISSILE:
            {
                int style = -1;
                if (state.surroundings.is_missile_break_time())
                {
                    style = 1;
                }
                else if (state.surroundings.is_missile_slide_time())
                {
                    style = 2;
                }
                else if (state.surroundings.is_missile_afterburn_time())
                {
                    style = 0;
                }
                if (style >= 0)
                {
                    dodge_missile.set_missile(state.surroundings.missile.get());
                    dodge_missile.set_style(style);
                    dodge_missile.update(dt);
                }
                return result = 1;
            }

            case FORMATION:
                if (threat.get() != null && !TurnHelper.is_clear(threat.get().get_position(), owner, 0.7f))
                {
                    return result = 2;
                }
                break_away.set_style(2);
                return result = break_away.update(dt) != 0 ? 2 : 0;

            case DODGE:
                if (threat.get() != null && !TurnHelper.is_clear(threat.get().get_position(), owner, dodge_ahead_cos))
                {
                    state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
                    state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
                    state.thrust.set_throttle(1.0f, 0);
                    return result = 0;
                }
                if (dodge_more)
                {
                    Pub.AI.Personality.EvadeDodgeUseStruct evade = state.personality.evade_dodge;
                    dodge.set_cone_angle((MathConstants.Pi / 2 < evade.evade_dodge_cone_angle * 3.0f) ? MathConstants.Pi / 2 : evade.evade_dodge_cone_angle * 3.0f);
                    dodge.set_waggle_axis_cone_angle((MathConstants.Pi / 2 < evade.evade_dodge_waggle_axis_cone_angle * 3.0f) ? MathConstants.Pi / 2 : evade.evade_dodge_waggle_axis_cone_angle * 3.0f);
                    float interval = evade.evade_dodge_interval_time;
                    dodge.set_interval_time(interval > 1.0f ? interval * 0.5f : interval * 2.0f);
                    dodge.set_turn_throttle(1.0f);
                    dodge.set_slide_throttle(1.0f);
                }
                dodge.update(dt);
                if (TurnHelper.is_reachable(state.info, threat.get(), 50.0f))
                {
                    afterburner.update(dt);
                }
                else
                {
                    afterburner.stop();
                }
                return result = 0;

            case BREAK:
                return result = break_away.update(dt) != 0 ? 2 : 0;
        }
        return result = 2;
    }

    public override void activate()
    {
        base.activate();
        mode = NONE;
        set_avoidance(true, 3);
        timer = 0.0f;
        dodge.set_threat(threat.get());
        break_away.set_threat(threat.get());
        if (state.info.is_player())
        {
            float throttle = 1.0f;
            owner.get_throttle(ref throttle);
            dodge.set_throttle(throttle);
            break_away.set_throttle(throttle);
        }

        Pub.AI.Personality.EvadeDodgeUseStruct evade = state.personality.evade_dodge;
        Pub.AI.Personality.EvadeBreakUseStruct evade_break = state.personality.evade_break;
        dodge.set_cone_angle(evade.evade_dodge_cone_angle);
        dodge.set_cone_angle_variance(evade.evade_dodge_cone_angle_variance_percent);
        dodge.set_waggle_axis_cone_angle(evade.evade_dodge_waggle_axis_cone_angle);
        dodge.set_roll_angle(evade.evade_dodge_roll_angle);
        dodge.set_interval_time(evade.evade_dodge_interval_time);
        dodge.set_interval_variance(evade.evade_dodge_interval_time_variance_percent);
        dodge.set_distance(evade.evade_dodge_distance);
        dodge_time = evade.evade_dodge_time;
        break_time = evade_break.evade_break_time;
        dodge.set_turn_throttle(evade.evade_dodge_turn_throttle);
        dodge.set_slide_throttle(evade.evade_dodge_slide_throttle);
        dodge.set_corkscrew_turn_throttle(evade.evade_dodge_corkscrew_turn_throttle);
        dodge.set_roll_throttle(evade.evade_dodge_corkscrew_roll_throttle);
        dodge.set_roll_flip(evade.evade_dodge_corkscrew_roll_flip_direction);
        ((DirectionPicker)dodge).set_weights(evade.evade_dodge_direction_weight[0], evade.evade_dodge_direction_weight[1],
            evade.evade_dodge_direction_weight[2], evade.evade_dodge_direction_weight[3]);
        int dodge_style = pick_dodge_style();
        dodge.set_style(dodge_style);
        if (dodge_style == 2)
        {
            dodge_ahead_cos = (float)(-global::System.Math.Cos(MathConstants.Pi / 3));
        }

        float total = evade_break.evade_break_style_weight[1];
        total += evade_break.evade_break_style_weight[0];
        total += evade_break.evade_break_style_weight[2];
        float r = CRuntime.rand() * total * (1.0f / 32768.0f);
        int break_style;
        if (r < evade_break.evade_break_style_weight[2])
        {
            break_style = 2;
        }
        else if (r < evade_break.evade_break_style_weight[1] + evade_break.evade_break_style_weight[2])
        {
            break_style = 0;
        }
        else
        {
            break_style = 1;
        }
        break_away.set_style(break_style);
        break_away.set_attempt_reverse_time(evade_break.evade_break_attempt_reverse_time);
        break_away.set_reverse_distance(evade_break.evade_break_reverse_distance);
        break_away.set_turn_throttle(evade_break.evade_break_turn_throttle);
        break_away.set_roll_throttle(evade_break.evade_break_roll_throttle);
        break_away.set_interval_time(evade_break.evade_break_interval_time);
        ((DirectionPicker)break_away).set_weights(evade_break.evade_break_direction_weight[0], evade_break.evade_break_direction_weight[1],
            evade_break.evade_break_direction_weight[2], evade_break.evade_break_direction_weight[3]);
        float spread = evade_break.evade_break_afterburner_delay;
        spread *= evade_break.evade_break_afterburner_delay_variance_percent;
        float jitter = CRuntime.rand() * spread * (1.0f / 32768.0f);
        break_away.set_afterburner_delay(evade_break.evade_break_afterburner_delay - jitter);
        if (state.info.is_player())
        {
            dodge.set_direction(-state.info.get_orientation().GetK());
        }
    }

    public override void deactivate()
    {
        dodge_more = false;
        dodge.stop();
        break_away.stop();
        dodge_missile.stop();
        afterburner.stop();
        base.deactivate();
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        if (op != null)
        {
            threat.set(state.surroundings.find(((Pub.AI.DirectiveEvadeOp)op).target));
        }
        else
        {
            threat.set(state.surroundings.find_threat(state.personality.evade_dodge.evade_activate_range));
        }
        directed = true;
        return true;
    }

    protected int pick_dodge_style()
    {
        float[] weight = state.personality.evade_dodge.evade_dodge_style_weight;
        float total = weight[0];
        total += weight[1];
        total += weight[2];
        total += weight[3];
        float r = CRuntime.rand() * total * (1.0f / 32768.0f);
        float sum = weight[0];
        if (r < sum)
        {
            return 0;
        }
        sum += weight[1];
        if (r < sum)
        {
            return 1;
        }
        sum += weight[2];
        if (r < sum)
        {
            return 2;
        }
        return 3;
    }
}

public partial class DrasticEvadeBehavior
{
    public DrasticEvadeBehavior(int type) : base(type)
    {
        evade_type = 0;
        time = 4.0f;
        nudge = new Vector(0.0f, 0.0f, 0.0f);
    }

    public override int evaluate(float arg0)
    {
        return set_status(directed ? 0 : 2);
    }

    public override void activate()
    {
        base.activate();
        timer = 0.0f;
    }

    public override void deactivate()
    {
        base.deactivate();
        directed = true;
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        Pub.AI.DirectiveDrasticEvadeOp evade = (Pub.AI.DirectiveDrasticEvadeOp)op;
        evade_type = evade.evadeType;
        if (evade_type == 0)
        {
            nudge = evade.nudge;
        }
        time = evade.time;
        directed = true;
        return true;
    }

    public override int update()
    {
        switch (evade_type)
        {
            case 0:
                timer += dt;
                if (timer < time)
                {
                    owner.set_nudge_vec(new Vector(nudge.X, nudge.Y, 0.0f));
                    return result = 1;
                }
                owner.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
                return result = 2;

            case 1:
                timer += dt;
                if (timer < time)
                {
                    state.thrust.set_throttle(-1.0f, 0);
                    return result = 1;
                }
                state.thrust.set_throttle(0.0f, 0);
                return result = 2;
        }
        return result = 3;
    }
}

public partial class FaceBehavior
{
    public FaceBehavior(int type) : base(type)
    {
        face_type = 0;
        target.set(null);
        engine_kill = false;
        engine_kill_timer = 0.0f;
        turn_speed = 0.0f;
        turning = false;
        kill_engine = true;
        unknown1D0 = 0.9f;
        turn = new Vector(0.0f, 0.0f, 0.0f);
        throttle_changed = false;
        afterburner_timer = 0.0f;
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            face.init(o, s, m);
            afterburner.init(o, s, m);
            turn_speed = TurnHelper.get_turn_speed(owner, 0.0f, 1.0f);
        }
        return ok;
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        if (op != null)
        {
            Pub.AI.DirectiveFaceOp face_op = (Pub.AI.DirectiveFaceOp)op;
            kill_engine = face_op.engineKill;
            face_type = face_op.faceType;
            switch (face_type)
            {
                case 1:
                    target.set(state.surroundings.find(face_op.target));
                    if (target.get() == null)
                    {
                        break;
                    }
                    directed = true;
                    return true;

                case 3:
                    orientation = face_op.orientation;
                    directed = true;
                    return true;

                case 2:
                    position = face_op.position;
                    directed = true;
                    return true;

                case 4:
                    directed = true;
                    return true;
            }
        }
        directed = false;
        return false;
    }

    public override int evaluate(float arg0)
    {
        int s = 2;
        if (directed && face_type == 1 && target.get() != null)
        {
            return set_status(1);
        }
        uint obstacle = 0;
        if (state.formation.is_following() || mgr.pathfindManager.get_obstacle(ref obstacle))
        {
            return set_status(s);
        }
        target.set(state.surroundings.find_threat(state.personality.engine_kill.engine_kill_max_target_distance));
        if (target.get() != null)
        {
            uint type = 0;
            target.get().get_type(ref type);
            if ((type & (OBJ_FIGHTER | OBJ_FREIGHTER)) != 0)
            {
                if (state.info.get_velocity().MagnitudeSquared() > 2500.0f)
                {
                    s = !state.surroundings.engine_kill_face_active() ? 1 : 0;
                }
            }
        }
        return set_status(s);
    }

    public override int check(float arg0)
    {
        if (PlayerTrailAvailable)
        {
            IObjRW? t = null;
            owner.get_target(ref t);
            state.targets.set_target(t, SUBOBJ_ID_NONE);
            return 1;
        }
        return 2;
    }

    public override int update()
    {
        if (throttle_changed)
        {
            throttle_changed = false;
            return result = 2;
        }

        int r = 3;
        if (!state.info.is_player())
        {
            Pub.AI.Personality.EngineKillUseStruct kill = state.personality.engine_kill;
            if (target.get() != null && kill.engine_kill_use_afterburner != 0.0f &&
                afterburner_timer < kill.engine_kill_afterburner_time &&
                TurnHelper.get_angle(owner, target.get()) > MathConstants.Pi / 2.0)
            {
                afterburner_timer += dt;
                afterburner.update(dt);
                face.turn(new Vector(0.0f, 0.0f, 0.0f));
                face.update(dt);
                return result = 0;
            }
            afterburner.stop();
            if (engine_kill)
            {
                if (engine_kill_timer < kill.engine_kill_face_time)
                {
                    r = 0;
                    engine_kill_timer += dt;
                }
                else
                {
                    engine_kill_timer = 0.0f;
                    target.set(null);
                    r = 2;
                }
            }
            else if (target.get() != null)
            {
                face_type = 1;
                if (TurnHelper.get_angle(target.get(), owner) > MathConstants.Pi / 16.0)
                {
                    if (engine_kill_timer < kill.engine_kill_search_time)
                    {
                        r = 0;
                        engine_kill_timer += dt;
                    }
                    else
                    {
                        r = 3;
                    }
                }
                else
                {
                    engine_kill = true;
                    engine_kill_timer = 0.0f;
                    r = 1;
                    if (TurnHelper.get_distance(state.info, target.get()) > kill.engine_kill_max_target_distance)
                    {
                        r = 2;
                    }
                }
            }
        }

        switch (face_type)
        {
            case 1:
                if (turning)
                {
                    face.turn(turn);
                }
                else
                {
                    face.face_object(target.get());
                    if (target.get() == null)
                    {
                        return result = 3;
                    }
                }
                break;

            case 3:
                face.face_orientation(orientation);
                break;

            case 4:
                face.face_direction(-state.info.get_orientation().GetK());
                break;

            case 2:
                if (turning)
                {
                    if (turn.MagnitudeSquared() > 0.0f)
                    {
                        face.turn(turn);
                    }
                    else
                    {
                        face.face_direction(-state.info.get_orientation().GetK());
                    }
                }
                else
                {
                    Vector to = position - state.info.get_center();
                    if (state.thrust.get_level_status() || !TurnHelper.is_aligned(to, ref orientation, 0.999f, global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>()))
                    {
                        orientation = TurnHelper.get_orientation(state.info.get_orientation(), to, global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
                    }
                    face.face_orientation(orientation);
                }
                break;
        }
        state.thrust.set_engine(!kill_engine);
        face.update(dt);
        return result = !state.info.is_player() ? r : 1;
    }

    public override void activate()
    {
        base.activate();
        engine_kill = false;
        engine_kill_timer = 0.0f;
        set_avoidance(false, 3);
        state.thrust.set_engine(!kill_engine);
        turning = false;
        turn = new Vector(0.0f, 0.0f, 0.0f);
        afterburner_timer = 0.0f;
    }

    public override void deactivate()
    {
        if (!directed)
        {
            target.set(null);
        }
        face.stop();
        afterburner.stop();
        base.deactivate();
    }

    public override void update_direction(in Vector dir)
    {
        if (face_type == 2 || (face_type == 1 && dir.MagnitudeSquared() > 0.0f))
        {
            turning = true;
            turn_input(mgr, dir, ref turn);
            turn.Z = dir.Z;
        }
        else
        {
            turning = false;
        }
    }

    public override void update_throttle(float arg0)
    {
        throttle_changed = true;
    }
}

public partial class StrafeBehavior
{
    public StrafeBehavior(int type) : base(type)
    {
        unknown060 = 2;
        strafe_state = 2;
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            face.init(o, s, m);
            move.init(o, s, m);
            afterburner.init(o, s, m);
            unknown060 = 2;
            strafe_state = 2;
            unknown064 = false;
            unknown06C = 0;
            unknown068 = 999;
        }
        return ok;
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        if (op != null && state.surroundings.find(((Pub.AI.DirectiveStrafeOp)op).target) != null)
        {
            directed = true;
            return true;
        }
        directed = false;
        return false;
    }

    public override int evaluate(float arg0)
    {
        int s = 2;
        if (state.formation.is_following())
        {
            return set_status(s);
        }
        IObjRW? target = state.targets.get_target();
        if (target != null && can_strafe(target))
        {
            s = 1;
            unknown060 = 1;
        }
        return set_status(s);
    }

    protected void set_strafe_state(int new_state, IObjRW? target)
    {
        switch (new_state)
        {
            case 0:
            {
                strafe_pos = TurnHelper.get_center(target);
                Vector pos = default;
                if (state.info.get_subtarget() != SUBOBJ_ID_NONE &&
                    state.ship.get().get_sub_obj_center_of_mass(state.info.get_subtarget(), ref pos) == 0)
                {
                    Vector dir = target.get_center_of_mass() - pos;
                    dir.Normalize();
                    if (Vector.Dot(dir, state.info.get_heading()) > 0.2)
                    {
                        strafe_pos = pos;
                    }
                }
                move.set_cruise(2);
                move.set_arrive_distance(1.0f);
                move.set_target_position(strafe_pos);
                face.face_position(strafe_pos);
                break;
            }

            case 1:
            {
                Vector pos = state.ship.get().get_position();
                Vector target_pos = target.get_position();
                float radius = TurnHelper.get_radius(target);
                float distance = (pos - target_pos).Magnitude();
                Vector dir = target_pos - pos;
                dir.Normalize();
                if (distance < radius)
                {
                    run_away_dir = random_sphere_constrained_2(dir, 0.0f, MathConstants.Pi / 20);
                }
                else
                {
                    run_away_dir = Vector.Cross(dir, new Vector(0.0f, 1.0f, 0.0f));
                    run_away_dir.Normalize();
                    run_away_dir = random_sphere_constrained_2(run_away_dir, 0.0f, MathConstants.Pi / 9);
                }
                run_away_dir.Y = 0.0f;
                run_away_dir.Normalize();
                strafe_pos = run_away_dir * run_away_distance + pos;
                move.set_target_position(strafe_pos);
                face.face_position(strafe_pos);
                move.set_arrive_distance((float)(state.info.get_radius() * 5.0));
                break;
            }
        }
        strafe_state = new_state;
    }

    public override int update()
    {
        int r = 3;
        IObjRW? target = state.targets.get_target();
        if (target != null)
        {
            move.set_target_object(target.get_id());
            if (!can_strafe(target))
            {
                return result = 3;
            }

            r = 1;
            ref readonly Vector center = ref state.info.get_center();
            switch (strafe_state)
            {
                case 1:
                {
                    Vector dir = target.get_position() - center;
                    float sq = dir.MagnitudeSquared();
                    float distance = fast_inv_sqrt(sq) * sq;
                    dir /= distance;
                    if (Vector.Dot(dir, -state.info.get_transform().Orientation.GetK()) < 0.0)
                    {
                        float limit = TurnHelper.get_radius(target) + run_away_distance;
                        if (distance > limit)
                        {
                            set_strafe_state(0, target);
                        }
                    }
                    break;
                }

                case 0:
                {
                    move.set_throttle(TurnHelper.get_angle(owner, target) < MathConstants.Pi / 8.0 ? attack_throttle : turn_throttle);
                    Vector nose = new Vector(0.0f, 0.0f, (float)(front * 1.2));
                    Vector from = state.info.get_transform().RotateTranslate(nose);
                    Vector to = from + -state.info.get_transform().Orientation.GetK() * 10000.0f;
                    PhySys.RayHit[] hit = Arrays.New<PhySys.RayHit>(1);
                    float sq;
                    if (PhySys.FindRayCollisions(state.manager.db.get_system().get_id(), from, to, hit) > 0)
                    {
                        sq = (from - hit[0].position).MagnitudeSquared();
                    }
                    else
                    {
                        sq = (center - target.get_position()).MagnitudeSquared();
                    }
                    if (fast_inv_sqrt(sq) * sq < turn_distance)
                    {
                        set_strafe_state(1, target);
                    }
                    r = 0;
                    break;
                }

                case 2:
                    set_strafe_state(0, target);
                    break;
            }
            move.update(dt);
            face.update(dt);
        }
        return result = r;
    }

    public override void activate()
    {
        base.activate();
        set_avoidance(true, 3);
        float time = 0.1f;
        float angle;
        do
        {
            angle = TurnHelper.get_angular_distance_travelled(owner, 1.0f, 0.0f, 0.0f, time);
            time += 0.1f;
            if (time > 10.0)
            {
                break;
            }
        }
        while (angle <= MathConstants.Pi / 2.0);
        turn_distance = (float)(TurnHelper.get_speed(owner, 1.0f, 1) * (time + 1.0));
        Vector lo = default, hi = default;
        state.ship.get().get_archetype_extents(ref lo, ref hi);
        front = lo.Z;
        run_away_dir = -state.info.get_orientation().GetK();
        unknown064 = false;
        run_away_distance = state.personality.strafe.strafe_run_away_distance;
        attack_throttle = state.personality.strafe.strafe_attack_throttle;
        turn_throttle = state.personality.strafe.strafe_turn_throttle;
        strafe_state = 2;
    }

    public override void deactivate()
    {
        move.set_target_object(0);
        move.stop();
        face.stop();
        afterburner.stop();
        base.deactivate();
    }
}

public partial class TrailBehavior
{
    public TrailBehavior(int type) : base(type)
    {
        trail_offset = 0.0f;
        trail_distance = 50.0f;
        unknown224 = (MathConstants.Pi / 16) * (MathConstants.Pi / 16);
        unknown228 = 400.0f;
        sights_time = 4.0f;
        turning = false;
        turn = new Vector(0.0f, 0.0f, 0.0f);
        break_time = 2.5f;
        min_no_lock_time = 3.0f;
        unknown200 = 5.0f;
        break_roll_throttle = 0.0f;
        break_afterburner = false;
        max_turn_throttle = 1.0f;
        target_id = 0;
        lock_cos = (float)global::System.Math.Cos(MathConstants.Pi / 6.0);
        target.set(null);
        was_locked = false;
        facing = false;
        unknown240 = 20.0f;
        catch_up_distance = 1500.0f;
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            has_directive = false;
            face.init(owner, state, m);
            match.init(owner, state, m);
            match.set_angle(MathConstants.Pi);
            match.set_catch_up_distance(catch_up_distance);
            if (!owner.is_player())
            {
                match.set_use_afterburner(true);
            }
            move.init(owner, state, m);
            move.set_mode(1);
            afterburner.init(owner, state, m);
        }
        return ok;
    }

    public override void activate()
    {
        base.activate();
        set_avoidance(true, 3);
        IObjRW? t = state.targets.get_target();
        if (t == null)
        {
            t = target.get();
        }
        locked = false;
        break_timer = 0.0f;
        lock_timer = 0.0f;
        if (state.info.is_player())
        {
            bool cruise = false;
            owner.is_cruise_active(ref cruise);
            match.set_match_cruise(cruise);
        }
        turning = false;
        turn = new Vector(0.0f, 0.0f, 0.0f);
        sights_timer = 0.0f;
        if (t != null)
        {
            move.set_target_object(t.get_id());
            face.set_target_object(t.get_id());
            target_id = t.get_id();
        }
        else
        {
            move.set_target_object(0);
            target_id = 0;
        }
        Pub.AI.Personality.TrailUseStruct trail = state.personality.trail;
        lock_cos = (float)global::System.Math.Cos(trail.trail_lock_cone_angle);
        break_time = trail.trail_break_time;
        min_no_lock_time = trail.trail_min_no_lock_time;
        break_roll_throttle = trail.trail_break_roll_throttle;
        break_afterburner = trail.trail_break_afterburner;
        max_turn_throttle = trail.trail_max_turn_throttle;
        face.set_throttle(max_turn_throttle);
        was_locked = false;
        facing = false;
    }

    public override void deactivate()
    {
        has_directive = false;
        target.set(null);
        face.stop();
        match.set_keep_throttle(true);
        match.stop();
        move.stop();
        afterburner.stop();
        base.deactivate();
    }

    public override int evaluate(float arg0)
    {
        int s = 2;
        if (!state.formation.is_following())
        {
            IObjRW? t = state.targets.get_target();
            if (t != null && TurnHelper.get_current_speed(state.targets.get_target()) >= 20.0f)
            {
                uint type = 0;
                t.get_type(ref type);
                if ((type & (OBJ_CRUISER | OBJ_TRANSPORT | OBJ_CAPITAL)) != 0)
                {
                    return set_status(s);
                }
                if ((state.info.get_type() & OBJ_SHIPS) != 0)
                {
                    s = 1;
                }
                if (TurnHelper.get_angle(t, owner) < MathConstants.Pi / 2)
                {
                    return set_status(2);
                }
            }
            if (has_directive)
            {
                s = 1;
            }
        }
        return set_status(s);
    }

    public override int check(float arg0)
    {
        if (PlayerTrailAvailable)
        {
            IObjRW? t = null;
            owner.get_target(ref t);
            if (t != null)
            {
                bool in_lane = false;
                owner.is_using_tradelane(ref in_lane);
                if (!in_lane && can_trail(t))
                {
                    uint flags = TurnHelper.get_dock_flags(t);
                    if ((flags & OBJ_SHIPS) != 0 && (flags & DOCKABLE_TYPES) == 0)
                    {
                        state.targets.set_target(t, SUBOBJ_ID_NONE);
                        return 1;
                    }
                }
            }
        }
        return 2;
    }

    public override void frame_update()
    {
        if (facing)
        {
            match.update_cruise(dt);
        }
    }

    public override int update()
    {
        if (owner == null)
        {
            return result = 3;
        }
        if (state.surroundings.evade_break_active())
        {
            return result = 2;
        }

        IObjRW? t = null;
        bool from_targets = false;
        if (has_directive && target.get() != null)
        {
            t = target.get();
        }
        else if (state.targets.get_target() != null)
        {
            t = state.targets.get_target();
            if (!state.info.is_player() && t != null && TurnHelper.get_current_speed(state.targets.get_target()) < 20.0f)
            {
                return result = 3;
            }
            from_targets = true;
        }
        if (t == null)
        {
            return result = 2;
        }

        match.set_target_object(t.get_id());
        face.set_target_object(t.get_id());
        move.set_target_object(t.get_id());
        if (t.get_id() != target_id)
        {
            activate();
        }
        target_id = t.get_id();

        if (from_targets && !state.info.is_player())
        {
            Vector dir = normalized(TurnHelper.get_center(t) - state.info.get_center());
            float dot = TurnHelper.clamped_dot(dir, -state.info.get_orientation().GetK());
            if (was_locked && !locked && lock_timer < unknown200 + min_no_lock_time)
            {
                if (lock_timer > min_no_lock_time)
                {
                    lock_timer += dt;
                    was_locked = false;
                    face.turn(new Vector(0.0f, 0.0f, break_roll_throttle));
                    face.update(dt);
                    return result = 1;
                }
                lock_timer += dt;
            }
            else
            {
                lock_timer = 0.0f;
            }

            if (locked && dot < lock_cos && break_timer < break_time)
            {
                break_timer += dt;
                face.turn(new Vector(0.0f, 0.0f, break_roll_throttle));
                if (break_afterburner)
                {
                    afterburner.update(dt);
                }
                face.update(dt);
                move.set_mode(0);
                move.set_throttle(1.0f);
                move.set_direction(state.info.get_orientation());
                move.set_turn_rate(MathConstants.Pi);
                move.update(dt);
                return result = 0;
            }

            afterburner.stop();
            break_timer = 0.0f;
            locked = dot > lock_cos;
            if (locked)
            {
                was_locked = true;
                bool before = sights_timer < sights_time;
                sights_timer += dt;
                if (sights_timer > sights_time && before)
                {
                    if (state.manager.contentCallback is Pub.AI.ContentCallback callback)
                    {
                        callback.ship_in_sights_event(t.get_id());
                    }
                }
            }
            else
            {
                sights_timer = 0.0f;
            }
        }

        if (!state.info.is_player())
        {
            trail_distance = state.personality.trail.trail_distance;
        }
        trail_offset = TurnHelper.get_radius(t) + trail_distance;
        unknown220 = TurnHelper.get_radius(t) + trail_offset;
        Matrix3 orient = TurnHelper.get_orientation(t);
        Vector pos = orient * new Vector(0.0f, 0.0f, trail_offset) + TurnHelper.get_center(t);
        facing = TurnHelper.is_facing(state.info, t, 0.0f);
        if (facing)
        {
            match.set_target(t, pos);
            match.update(dt);
        }
        else
        {
            move.set_mode(0);
            move.set_throttle(1.0f);
            move.set_target(t);
            move.set_turn_rate(MathConstants.Pi);
            move.set_arrive_distance(trail_distance);
            move.update(dt);
        }
        face.face_object(t);
        if (state.surroundings.roll_active())
        {
            face.set_up(new Vector(0.0f, 0.0f, 1.0f));
        }
        face.update(dt);
        return result = 1;
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        if (op != null)
        {
            Pub.AI.DirectiveTrailOp trail = (Pub.AI.DirectiveTrailOp)op;
            trail_distance = trail.distance;
            if (state.surroundings.find(trail.target) is IObjRW obj)
            {
                target.set(obj);
                has_directive = true;
                directed = true;
                return true;
            }
        }
        directed = false;
        return false;
    }

    public override void update_direction(in Vector dir)
    {
        turning = true;
        turn_input(mgr, dir, ref turn);
        if (dir.Z > 0.0f)
        {
            trail_distance = dir.Z;
        }
    }

    public override void update_cruise(bool cruise)
    {
        match.set_match_cruise(cruise);
    }
}

public partial class BaseFollowerBehavior
{
    public BaseFollowerBehavior(int type) : base(type)
    {
        in_lane = false;
        left_lane = false;
        finished = false;
        keep_throttle = false;
        dock = null;
        docking = false;
        go = null;
        going = false;
        catch_up = false;
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            leader.set(null);
            face.init(owner, state, m);
            match.init(owner, state, m);
            match.set_match_nudge(true);
            match.set_use_afterburner(true);
            move.init(owner, state, m);
            break_away.init(owner, state, m);
            afterburner.init(owner, state, m);
        }
        return ok;
    }

    public override void activate()
    {
        base.activate();
        finished = false;
        unknown288 = 0;
        in_lane = false;
        left_lane = false;
        state.thrust.set_strafe_dir((StrafeDir)0);
        state.thrust.engage_afterburner(false);
        set_avoidance(true, 3);
        docking = false;
        dock = (DockBehavior?)mgr.behaviors[7];
        going = false;
        if (state.info.is_player())
        {
            catch_up = true;
        }
        go = (GotoBehavior?)mgr.behaviors[2];
    }

    public override void deactivate()
    {
        unknown29C = 0;
        if (in_lane && owner.is_player())
        {
            if (CShip.cast(owner.cobject()) is CShip ship)
            {
                ship.request_exit_tradelane();
            }
        }
        in_lane = false;
        face.stop();
        match.stop();
        move.stop();
        break_away.stop();
        afterburner.stop();
        if (docking && dock != null)
        {
            dock.deactivate();
        }
        if (going && go != null)
        {
            go.deactivate();
        }
        docking = false;
        going = false;
        go = null;
        dock = null;
        base.deactivate();
    }

    public override void frame_update()
    {
        if (!docking && !in_lane)
        {
            match.update_cruise(dt);
        }
    }

    public override int update()
    {
        if (owner == null)
        {
            return result = 3;
        }
        if (finished)
        {
            return result = 0;
        }
        leader.set(state.formation.get_formation_leader());
        if (state.info.is_player() && !can_follow(owner, leader.get()))
        {
            return result = 3;
        }

        int dock_target = 0;
        if (state.formation.get_leader_dock(ref dock_target))
        {
            match.stop();
            face.stop();
            return result = 1;
        }
        if (leader.get() == null)
        {
            return result = 2;
        }

        if (catch_up)
        {
            if (!TurnHelper.is_reachable(state.info, leader.get(), 200.0f) &&
                leader.get().get_velocity().MagnitudeSquared() < 100.0f)
            {
                if (!going)
                {
                    Pub.AI.DirectiveGotoOp op = new Pub.AI.DirectiveGotoOp();
                    op.gotoType = 0;
                    op.target = leader.get().get_id();
                    op.range = 100.0f;
                    go.set_directive(op);
                    go.activate();
                    going = true;
                }
                go.set_dt(dt);
                int s = go.update();
                if (s == 1 || s == 0)
                {
                    return result = s;
                }
                catch_up = false;
            }
            else
            {
                catch_up = false;
            }
        }
        else if (going)
        {
            going = false;
            go.deactivate();
        }

        if (docking && dock != null)
        {
            dock.set_dt(dt);
            int s = dock.update();
            if (s == 1 || s == 0)
            {
                return result = s;
            }
            docking = false;
            dock.deactivate();
        }

        FormationInfo lane = new FormationInfo();
        state.formation.get_formation_info(lane);
        if (in_lane)
        {
            if (lane.in_lane || !left_lane)
            {
                return result = 0;
            }
            left_lane = false;
            in_lane = false;
        }
        else if ((lane.in_lane ? state.surroundings.find(lane.ring) : null) is IObjRW ring)
        {
            float radius = 0.0f;
            Vector pos = default;
            ring.get_physical_radius(ref radius, ref pos);
            if (lane.instant || (state.info.get_center() - pos).Magnitude() < radius)
            {
                IObjRW? next_ring = state.surroundings.find(lane.next_ring);
                if (owner.go_tradelane(ring, next_ring, lane.instant, lane.position) == 0)
                {
                    in_lane = true;
                    return result = 0;
                }
            }
            else
            {
                Pub.AI.DirectiveDockOp op = new Pub.AI.DirectiveDockOp();
                op.target = lane.ring;
                op.directionRing = lane.next_ring;
                dock.set_directive(op);
                dock.set_formation_offset(get_leader_offset());
                dock.activate();
                docking = true;
            }
            return result = 1;
        }

        int request = 0;
        if (state.formation.get_leader_gate(ref request))
        {
            state.formation.set_leader_gate(0);
            finished = true;
            return result = 0;
        }
        if (state.formation.is_exiting() && state.personality.job.force_attack_formation)
        {
            exit_formation(dt);
            return result = 1;
        }
        fly_to_leader();
        return result = 1;
    }

    protected void exit_formation(float t)
    {
        Pub.AI.Personality.FormationUseStruct formation = state.personality.formation;
        switch (formation.formation_exit_mode)
        {
            case 1:
                afterburner.update(t);
                goto case 0;

            case 0:
                face.face_direction(state.info.get_center() - TurnHelper.get_center(leader.get()));
                face.set_throttle(formation.formation_exit_top_turn_break_away_throttle);
                face.update(t);
                move.set_direction(-state.info.get_orientation().GetK());
                move.update(t);
                break;

            case 2:
                state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
                state.thrust.set_throttle(-1.0f, 0);
                break;

            case 3:
                break_away.set_roll_throttle(formation.formation_exit_roll_outrun_throttle);
                break_away.set_style(0);
                break_away.update(t);
                break;
        }
    }

    public override void notify(BehaviorEvent @event)
    {
        if (docking && dock != null)
        {
            dock.notify(@event);
        }
        if (@event.type == 4)
        {
            TradelaneEvent lane_event = (TradelaneEvent)@event.data;
            IObjRW? l = state.formation.get_formation_leader();
            uint id = l != null ? l.get_id() : 0;
            if (!lane_event.enter && id == lane_event.ship && lane_event.exitLane)
            {
                bool lane = false;
                owner.is_using_tradelane(ref lane);
                if (lane)
                {
                    CShip.cast(owner.cobject()).request_exit_tradelane();
                }
                else if (docking && dock != null)
                {
                    docking = false;
                    dock.deactivate();
                }
            }
            if (state.info.get_id() == lane_event.ship && !lane_event.enter)
            {
                left_lane = true;
                if (!docking)
                {
                    const uint target = 0;
                    owner.request_cancel(2, target, 0);
                }
            }
        }
    }

    public override void update_afterburner(bool arg0)
    {
    }

    public override void update_slide_strafe_burst(StrafeDir arg0)
    {
        state.thrust.set_strafe_dir((StrafeDir)0);
    }

    public override bool allow_head_tracking()
    {
        return false;
    }

    public override void object_destroyed(uint id)
    {
        if (leader.get() != null && leader.get().get_id() == id)
        {
            leader.set(null);
        }
    }
}

public partial class FormationBehavior
{
    public FormationBehavior(int type) : base(type)
    {
        left_lane = false;
        in_lane = false;
        turning = false;
        distance = 200.0f;
        cruise_distance = 500.0f;
    }

    public override int evaluate(float arg0)
    {
        int s = 2;
        if (finished)
        {
            s = 1;
        }
        if (state.formation.get_follow_leader() == null)
        {
            leader.set(state.formation.get_leader());
        }
        else
        {
            leader.set(null);
        }
        if (leader.get() != null)
        {
            s = 1;
        }
        return set_status(s);
    }

    public override int check(float arg0)
    {
        IObjRW? t = null;
        owner.get_target(ref t);
        CShip? ship = CShip.cast(owner.cobject());
        uint group = ship != null ? ship.groupID : 0;
        if (t != null)
        {
            bool lane = false;
            owner.is_using_tradelane(ref lane);
            if (!lane && can_follow(owner, t) && (TurnHelper.get_dock_flags(t) & OBJ_SHIPS) != 0)
            {
                CShip? target_ship = CShip.cast(t.cobject());
                if (ship == null || target_ship == null || !target_ship.player || (group != 0 && target_ship.groupID == group))
                {
                    Vector d = t.get_position() - state.info.get_center();
                    if (d.MagnitudeSquared() <= 25000000.0f)
                    {
                        float attitude = 0.0f;
                        t.get_attitude_towards(ref attitude, owner);
                        if (attitude > Reputation.HOSTILE_REPUTATION)
                        {
                            return 1;
                        }
                    }
                }
            }
        }
        return 2;
    }

    public override void activate()
    {
        base.activate();
        owner.get_formation_offset(ref offset);
        if (state.info.is_player())
        {
            keep_throttle = true;
            match.set_keep_throttle(true);
            move.set_cruise(2);
        }
        turning = false;
    }

    public override void deactivate()
    {
        base.deactivate();
        if (state.info.is_player())
        {
            state.formation.leave();
            uint id = owner.get_id();
            owner.request_cancel(1, id, unchecked((uint)-1));
        }
    }

    public override bool set_directive(Pub.AI.BaseOp? arg0)
    {
        directed = true;
        return true;
    }

    public override void fly_to_leader()
    {
        leader.set(state.formation.get_leader());
        if (leader.get() == null)
        {
            return;
        }
        Matrix3 orient = TurnHelper.get_orientation(leader.get());
        Vector center = TurnHelper.get_center(leader.get());
        owner.get_formation_offset(ref offset);
        Vector leader_offset = new Vector(0.0f, 0.0f, 0.0f);
        leader.get().get_formation_offset(ref leader_offset);
        Vector origin = center - orient * leader_offset;
        Vector pos = orient * offset + origin;
        Vector leader_heading = TurnHelper.get_heading(leader.get());
        bool cruise = false;
        bool charging = false;
        owner.is_cruise_active(ref cruise, ref charging);
        float ahead = cruise && !charging ? cruise_distance : distance;
        float look = 0.0f;
        if (Vector.Dot(leader_heading, state.info.get_heading()) > 0.0f)
        {
            look = state.info.get_radius() + ahead;
            if (look < 0.0f)
            {
                look = 0.0f;
            }
        }
        Vector o = offset;
        o.Z -= look;
        face.face_position(orient * o + origin);
        if (state.surroundings.roll_active())
        {
            face.set_up(new Vector(0.0f, 0.0f, 1.0f));
        }
        if (turning)
        {
            face.turn(turn);
            move.set_direction(-state.info.get_orientation().GetK());
        }
        face.update(dt);
        match.set_target(leader.get(), pos);
        match.update(dt);
    }

    public override Vector get_leader_offset()
    {
        Vector o = new Vector(0.0f, 0.0f, 0.0f);
        owner.get_formation_offset(ref o);
        return TurnHelper.get_orientation(leader.get()) * o;
    }

    public override void update_direction(in Vector dir)
    {
        if (dir.MagnitudeSquared() > 0.0f)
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
}

public partial class FollowBehavior
{
    public FollowBehavior(int type) : base(type)
    {
        in_lane = false;
        left_lane = false;
        distance = 150.0f;
        offset = new Vector(0.0f, 0.0f, 0.0f);
        finished = false;
        unknown2AC = 150.0f;
        lead_time = 2.0f;
        max_range = 400.0f;
        range_margin = 100.0f;
        in_range = true;
    }

    public override int evaluate(float arg0)
    {
        if (directed && leader.get() != null)
        {
            return set_status(TurnHelper.is_reachable(state.info, leader.get(), max_range) ? 1 : 0);
        }
        return set_status(2);
    }

    public override int check(float arg0)
    {
        IObjRW? t = null;
        owner.get_target(ref t);
        if (t != null)
        {
            bool lane = false;
            owner.is_using_tradelane(ref lane);
            if (!lane && (TurnHelper.get_dock_flags(t) & OBJ_SHIPS) != 0)
            {
                return 1;
            }
        }
        return 2;
    }

    public override void activate()
    {
        base.activate();
        if (leader.get() != null)
        {
            leader.get().add_follow_follower(owner);
            state.formation.set_follow_leader(leader.get());
        }
    }

    public override void deactivate()
    {
        base.deactivate();
        if (leader.get() != null)
        {
            leader.get().remove_follow_follower(owner);
            state.formation.set_follow_leader(null);
        }
    }

    public override void fly_to_leader()
    {
        if (leader.get() == null)
        {
            return;
        }
        Matrix3 orient = TurnHelper.get_orientation(leader.get());
        float range = distance;
        Vector center = TurnHelper.get_center(leader.get());
        Vector pos = default;
        bool behind = false;
        if (offset.Equal(new Vector(0.0f, 0.0f, 0.0f), 0.0f))
        {
            Transform follow = Transform.Identity;
            if (leader.get().generate_follow_offset(owner, ref follow))
            {
                pos = follow.Translation;
                orient = follow.Orientation;
                range = 50.0f;
            }
            else
            {
                pos = orient * offset + center;
                behind = true;
            }
        }
        else
        {
            pos = orient * offset + center;
        }

        if (TurnHelper.is_reachable(state.info, leader.get(), range_margin + distance))
        {
            if (!in_range)
            {
                in_range = true;
                mgr.follow_event(state.info.get_id(), leader.get().get_id(), 1, range_margin + distance);
            }
        }
        else if (in_range)
        {
            in_range = false;
            mgr.follow_event(state.info.get_id(), leader.get().get_id(), 2, distance);
        }

        bool update_match = true;
        if (behind)
        {
            match.set_target(leader.get(), range);
            face.face_object(leader.get());
        }
        else
        {
            match.set_target(leader.get(), pos);
            if (TurnHelper.get_distance(state.info, leader.get()) < offset_length + 100.0f)
            {
                float speed = TurnHelper.get_current_speed(leader.get());
                if (speed < 1.0f)
                {
                    speed = 1.0f;
                    update_match = false;
                    match.set_keep_throttle(false);
                    match.stop();
                    match.set_keep_throttle(keep_throttle);
                }
                float along = TurnHelper.project(state.info.get_center() - pos, orient.GetK()).Magnitude();
                Vector ahead = -orient.GetK() * (speed * lead_time + state.info.get_radius() + along);
                face.face_position(pos + ahead);
            }
            else
            {
                face.face_position(pos);
            }
        }
        if (update_match)
        {
            match.update(dt);
        }
        face.update(dt);
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        if (op != null)
        {
            Pub.AI.DirectiveFollowOp follow = (Pub.AI.DirectiveFollowOp)op;
            leader.set(state.surroundings.find(follow.target));
            if (leader.get() != null)
            {
                offset = follow.offset;
                offset_length = offset.Magnitude();
                distance = follow.distance;
                owner.set_follow_offset(offset);
                state.formation.set_follow_leader(leader.get());
                directed = true;
                return true;
            }
            max_range = follow.maxRange;
        }
        directed = false;
        return false;
    }

    public override Vector get_leader_offset()
    {
        return TurnHelper.get_orientation(leader.get()) * offset;
    }
}

public partial class IdleBehavior
{
    public IdleBehavior(int type) : base(type)
    {
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            idle.init(owner, state, m);
        }
        return ok;
    }

    public override void activate()
    {
        base.activate();
    }

    public override void deactivate()
    {
        idle.stop();
        base.deactivate();
    }

    public override int evaluate(float arg0)
    {
        return set_status(1);
    }

    public override int update()
    {
        if (owner == null)
        {
            return result = 3;
        }
        idle.update(dt);
        return result = 1;
    }

    public override bool set_directive(Pub.AI.BaseOp? arg0)
    {
        directed = true;
        return true;
    }
}

public partial class LaunchBehavior
{
    public LaunchBehavior(int type) : base(type)
    {
        launch_state = 0;
        throttle_out = false;
        turn_round = false;
        port = 0;
        timer = 0.0f;
        wait_time = 3.5f;
        speed_limit = 15.0f;
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            move.init(owner, state, m);
            move.set_mode(0);
            face.init(owner, state, m);
            max_time = state.info.is_player() ? 15.0f : 60.0f;
        }
        return ok;
    }

    public override void activate()
    {
        base.activate();
        system = db.get_system().get_id();
        dock_flags = TurnHelper.get_dock_flags(@base.get());
        state.maneuvers.enable_avoidance(false);
        launch_state = 1;
        aligned = false;
        wait_timer = 0.0f;
        timer = 0.0f;
        set_avoidance(false, 3);
    }

    public override void deactivate()
    {
        move.stop();
        face.stop();
        base.deactivate();
        state.maneuvers.enable_avoidance(true);
        set_avoidance(true, 3);
        finished = true;
        directed = false;
        mgr.set_behavior_result(8, 0);
    }

    public override int evaluate(float arg0)
    {
        int s = directed ? 0 : 2;
        if (result == 2 || result == 3)
        {
            s = 2;
        }
        return set_status(s);
    }

    public override int update()
    {
        if (owner == null || @base.get() == null)
        {
            return result = 3;
        }
        if (system != db.get_system().get_id())
        {
            return result = 2;
        }
        if (timer > max_time)
        {
            return result = 3;
        }

        timer += dt;
        switch (launch_state)
        {
            case 1:
                if (wait_timer > wait_time)
                {
                    launch_state = 2;
                }
                wait_timer += dt;
                break;

            case 2:
            {
                Transform first = Transform.Identity, second = Transform.Identity, third = Transform.Identity;
                @base.get().get_dock_hardpoints(port, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<TERMINAL_TYPE>(), ref first, ref second, ref third, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>());
                inner.pos = first.Translation;
                inner.orient = first.Orientation;
                middle.pos = second.Translation;
                middle.orient = second.Orientation;
                outer.pos = third.Translation;
                outer.orient = third.Orientation;

                Vector pos = default;
                Matrix3 orient = new Matrix3();
                if (owner.get_hardpoint("hpmount", ref pos, ref orient) == 0)
                {
                    approach = Matrix3.TransposeMultiply(state.info.get_orientation(), pos - state.info.get_center());
                    move.set_approach(approach);
                }
                launch_state = 3;
                goto case 3;
            }

            case 3:
                if (port >= 0)
                {
                    read_dock_path();
                    launch_state = 4;
                }
                else if (port == -1)
                {
                    launch_state = 2;
                }
                else if (port == -2)
                {
                    deactivate();
                    return result = 3;
                }
                break;

            case 4:
                if (aligned)
                {
                    move.set_arrive_distance(25.0f);
                    move.set_mode(0);
                    launch_state = 5;
                }
                else
                {
                    face.face_orientation(middle.orient);
                    face.update(dt);
                    move.set_target_position(middle.pos);
                    move.set_arrive_distance(5.0f);
                    move.set_mode(1);
                    move.set_speed_limit(speed_limit);
                    move.set_cruise(2);
                    if (move.update(dt) == 1)
                    {
                        move.set_arrive_distance(15.0f);
                        launch_state = 5;
                    }
                }
                break;

            case 5:
            {
                face.face_orientation(outer.orient);
                face.update(dt);
                move.set_target_position(outer.pos);
                move.set_cruise(2);
                int r = move.update(dt);
                Vector @out = outer.pos - middle.pos;
                Vector from = state.info.get_center() - outer.pos;
                if (r == 1 || Vector.Dot(from, @out) > 0.0f)
                {
                    move.stop();
                    state.maneuvers.enable_avoidance(true);
                    if (throttle_out)
                    {
                        state.thrust.set_throttle(0.5f, 0);
                    }
                    if (turn_round)
                    {
                        outer.orient.YRotateRight(MathConstants.Pi);
                        launch_state = 6;
                        break;
                    }
                    finished = true;
                    directed = false;
                    return result = 2;
                }
                break;
            }

            case 6:
                face.set_tolerance(MathConstants.Pi / 8.0f);
                face.face_orientation(outer.orient);
                if (face.update(dt) == 1)
                {
                    finished = true;
                    directed = false;
                    return result = 2;
                }
                break;
        }
        return result = 0;
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        Pub.AI.DirectiveLaunchOp launch = (Pub.AI.DirectiveLaunchOp)op;
        @base.set(state.surroundings.find(launch.target));
        port = launch.index;
        if (@base.get() != null)
        {
            directed = true;
            result = 1;
            return true;
        }
        directed = false;
        return false;
    }

    public bool read_dock_path()
    {
        if (@base.get() == null)
        {
            return false;
        }

        TERMINAL_TYPE type = TERMINAL_NONE;
        Transform first = Transform.Identity, second = Transform.Identity, third = Transform.Identity;
        @base.get().get_dock_hardpoints(port, ref type, ref first, ref second, ref third, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>());
        inner.pos = first.Translation;
        inner.orient = first.Orientation;
        middle.pos = second.Translation;
        middle.orient = second.Orientation;
        outer.pos = third.Translation;
        outer.orient = third.Orientation;

        Vector dir = normalized(middle.pos - inner.pos);
        Vector @out = normalized(outer.pos - middle.pos);
        float straight = TurnHelper.clamped_dot(dir, @out);
        float facing = TurnHelper.clamped_dot(middle.orient.GetK(), dir);
        Vector sum = normalized(inner.orient.GetK() + middle.orient.GetK() + outer.orient.GetK());
        float along = TurnHelper.clamped_dot(dir, sum);
        aligned = straight > 0.999 && facing > 0.99 && along > 0.9999;

        switch (type)
        {
            case TERMINAL_BERTH:
                throttle_out = true;
                goto case TERMINAL_RING;

            case TERMINAL_RING:
            case TERMINAL_JUMP:
            case TERMINAL_AIRLOCK:
                inner.orient.YRotateRight(MathConstants.Pi);
                middle.orient.YRotateRight(MathConstants.Pi);
                outer.orient.YRotateRight(MathConstants.Pi);
                break;

            case TERMINAL_UNNAMED_2:
            case TERMINAL_MOOR_SMALL:
            case TERMINAL_MOOR_MEDIUM:
            case TERMINAL_MOOR_LARGE:
                aligned = false;
                turn_round = true;
                break;

            default:
                break;
        }
        return true;
    }
}

public partial class CruiseBehavior
{
    public CruiseBehavior(int type) : base(type)
    {
    }

    public override void activate()
    {
        base.activate();
        state.thrust.engage_cruise(true);
    }

    public override void deactivate()
    {
        state.thrust.engage_cruise(false);
        base.deactivate();
    }

    public override int evaluate(float arg0)
    {
        return set_status(1);
    }

    public override int check(float arg0)
    {
        return 1;
    }

    public override int update()
    {
        if (owner == null)
        {
            return result = 3;
        }
        return result = 1;
    }
}

public partial class LootBehavior
{
    public LootBehavior(int type) : base(type)
    {
        unknown170 = 13.0f;
        unknown16C = true;
        loot.clear();
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            move.init(owner, state, m);
            face.init(owner, state, m);
        }
        loot.clear();
        has_tractor = false;
        tractor_range = 0.0f;

        ushort id = SUBOBJ_ID_NONE;
        if (ok && state.ship.get().find_equipment(new global::System.Span<ushort>(ref id), 1, CEquip.TRACTOR_TYPE) == 0)
        {
            has_tractor = true;
            EquipmentVal range = new EquipmentVal();
            if (state.ship.get().get_equipment_val(range, id, (EquipmentValType)5, 0.0f) == 0)
            {
                tractor_range = (float)(range.f * 0.75);
            }
        }
        return ok;
    }

    public override void activate()
    {
        base.activate();
    }

    public override void deactivate()
    {
        loot.clear();
        move.stop();
        face.stop();
        state.tractor.stop();
        base.deactivate();
    }

    public override int evaluate(float arg0)
    {
        if (has_tractor && state.targets.mode == 2)
        {
            if (loot.@object.get() == null)
            {
                find_loot(loot);
            }
            if (loot.@object.get() != null)
            {
                return set_status(0);
            }
        }
        return set_status(2);
    }

    public bool is_free(IObjRW? obj)
    {
        if (CLoot.cast(obj.cobject()).get_units() <= 1)
        {
            ScanList? list = null;
            state.surroundings.get_scanlist(ref list, OBJ_SHIPS);
            if (list == null)
            {
                return false;
            }
            for (int i = 0; i < list.count; i++)
            {
                IObjRW? other = list.list[i].get();
                if (other == state.ship.get())
                {
                    continue;
                }
                uint type = 0;
                other.get_type(ref type);
                if ((type & OBJ_SHIPS) == 0)
                {
                    continue;
                }
                if (CShip.cast(other.cobject()) is CShip ship)
                {
                    IBehaviorManager? manager = ship.get_behavior_interface();
                    if (manager != null && manager.behaviorID == 16 &&
                        obj == ((LootBehavior)manager.behaviors[16]).loot.@object.get())
                    {
                        return false;
                    }
                }
            }
        }
        return true;
    }

    public bool has_room()
    {
        CShip? ship = CShip.cast(state.ship.get().cobject());
        Archetype.Ship? arch = ship.shiparch();
        float room = 0.0f;
        if (arch.holdSize > 0.0)
        {
            room = ship.get_cargo_hold_remaining() / arch.holdSize;
        }
        return room > 0.2;
    }

    public bool find_loot(LootBehavior.Loot found)
    {
        if (state.personality.job.loot_preference == 0)
        {
            return false;
        }
        if (!has_room())
        {
            return false;
        }

        ref readonly Vector pos = ref state.info.get_transform().Translation;
        IObjRW? nearest = null;
        float nearest_distance = 3.402823466e+38f;
        ScanList? list = null;
        state.surroundings.get_scanlist(ref list, OBJ_LOOT);
        if (list == null)
        {
            return false;
        }

        for (int i = 0; i < list.count; i++)
        {
            IObjRW? obj = list.list[i].get();
            uint type = 0;
            obj.get_type(ref type);
            if ((type & OBJ_LOOT) == 0)
            {
                continue;
            }

            CLoot? loot_object = CLoot.cast(obj.cobject());
            if (!loot_object.can_ai_tractor())
            {
                continue;
            }
            Archetype.AClassType kind = loot_object.contents_arch().get_class_type();
            if (kind == Archetype.AClassType.COMMODITY)
            {
                if ((state.personality.job.loot_preference & 1) == 0)
                {
                    continue;
                }
                if (state.personality.job.wanted_good_count > 0)
                {
                    uint good = 0;
                    if (obj.get_good_id(ref good) == 0 && !is_wanted(good))
                    {
                        continue;
                    }
                }
            }
            else if ((kind == Archetype.AClassType.REPAIR_KIT || kind == Archetype.AClassType.SHIELD_BATTERY) &&
                (state.personality.job.loot_preference & 4) == 0)
            {
                continue;
            }

            if (loot_object.get_units() == 0)
            {
                continue;
            }
            if (!is_free(obj))
            {
                continue;
            }

            Vector d = obj.get_transform().Translation - pos;
            float sq = d.MagnitudeSquared();
            float distance = sq * fast_inv_sqrt(sq);
            if (distance < nearest_distance)
            {
                nearest_distance = distance;
                nearest = obj;
            }
        }
        found.@object.set(nearest);
        found.directed = false;
        return nearest != null;
    }

    public override int update()
    {
        if (owner == null)
        {
            return result = 3;
        }

        IObjRW? obj = loot.@object.get();
        if (obj == null)
        {
            return result = 2;
        }
        if (!has_room())
        {
            loot.clear();
            return result = 2;
        }

        if ((state.info.get_type() & (OBJ_FIGHTER | OBJ_FREIGHTER)) == 0)
        {
            Vector d = state.ship.get().get_position() - obj.get_position();
            float sq = d.MagnitudeSquared();
            if (sq * fast_inv_sqrt(sq) < tractor_range)
            {
                move.stop();
                if (state.tractor.tractor_in(obj))
                {
                    loot.clear();
                    return result = 2;
                }
            }
            else
            {
                loot.clear();
                return result = 2;
            }
        }
        else
        {
            move.set_target(obj);
            move.set_unknown58(true);
            move.set_arrive_distance(tractor_range);
            if (move.update(dt) == 1)
            {
                move.stop();
                face.face_object(obj);
                if (face.update(dt) == 1 && state.tractor.tractor_in(obj))
                {
                    loot.clear();
                    return result = 2;
                }
            }
            else
            {
                face.face_object(obj);
                face.update(dt);
            }
        }
        return result = 1;
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        Pub.AI.DirectiveTractorBeamOp tractor = (Pub.AI.DirectiveTractorBeamOp)op;
        loot.@object.set(state.surroundings.find(tractor.target));
        if (loot.@object.get() != null)
        {
            loot.directed = true;
            directed = true;
            return true;
        }
        unknown16C = tractor.unknown10;
        directed = false;
        return false;
    }
}

public partial class InstantTradeLaneBehavior
{
    public InstantTradeLaneBehavior(int type) : base(type)
    {
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            requested = false;
            granted = false;
            in_lane = false;
            ring = null;
            next_ring = null;
            position = 0.0f;
        }
        return ok;
    }

    public override int evaluate(float arg0)
    {
        int s = 2;
        if (owner != null)
        {
            if (in_lane)
            {
                s = 1;
            }
            if (ring != null)
            {
                uint type = 0;
                ring.get_type(ref type);
                if ((type & OBJ_TRADELANE_RING) != 0)
                {
                    s = 1;
                }
            }
        }
        return set_status(s);
    }

    public override void activate()
    {
        if (owner != null)
        {
            set_avoidance(false, 3);
            itl_state = 0;
            base.activate();
            state.thrust.engage_cruise(false);
        }
    }

    public override void deactivate()
    {
        if (owner != null)
        {
            requested = false;
            granted = false;
            finished = true;
            if (in_lane)
            {
                in_lane = false;
                CShip.cast(owner.cobject()).request_exit_tradelane();
            }
            base.deactivate();
            ring = null;
            set_avoidance(false, 3);
        }
    }

    public override int update()
    {
        if (finished)
        {
            return result = 2;
        }
        if (owner == null)
        {
            return result = 3;
        }

        int r = 1;
        switch (itl_state)
        {
            case 0:
                if (next_ring == null)
                {
                    IObjInspect? start = null;
                    if (owner.get_lane_start(ring, ref start, ref lane_pos, ref lane_dir) != 0)
                    {
                        return result = 3;
                    }
                    next_ring = (IObjRW?)start;
                }
                itl_state = 3;
                granted = true;
                requested = false;
                break;

            case 3:
                if (owner.go_tradelane(ring, next_ring, true, position) == 0)
                {
                    mgr.notify_followers(owner, 0, 0.0f);
                    r = 0;
                    in_lane = true;
                    itl_state = 4;
                }
                else
                {
                    itl_state = 6;
                }
                break;

            case 6:
                finished = true;
                deactivate();
                mgr.set_behavior_result(9, 2);
                r = 2;
                break;

            case 5:
                finished = true;
                deactivate();
                mgr.set_behavior_result(9, 0);
                r = 2;
                break;
        }
        return result = r;
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        Pub.AI.DirectiveInstantTradelaneOp lane = (Pub.AI.DirectiveInstantTradelaneOp)op;
        finished = false;
        ring = state.surroundings.find(lane.target);
        next_ring = state.surroundings.find(lane.nextRing);
        position = lane.position;
        if (ring != null)
        {
            directed = true;
            return true;
        }
        directed = false;
        return false;
    }

    public virtual bool response(uint arg0, uint arg1, uint param)
    {
        requested = false;
        if (param != unchecked((uint)-1))
        {
            granted = true;
            itl_state = 3;
            return false;
        }
        itl_state = 6;
        cancel_request();
        if (in_lane)
        {
            in_lane = false;
            itl_state = 6;
        }
        return false;
    }

    public override void notify(BehaviorEvent @event)
    {
        if (@event.type == 4)
        {
            TradelaneEvent lane_event = (TradelaneEvent)@event.data;
            if (!lane_event.enter && owner.get_id() == lane_event.ship)
            {
                itl_state = 5;
                if (ring != null)
                {
                    uint id = ring.get_id();
                    owner.request_cancel(2, id, 0);
                }
            }
        }
    }
}

public partial class GuideBehavior
{
    public GuideBehavior(int type) : base(type)
    {
        max_angle = MathConstants.Pi / 8.0f;
        min_closing = -10.0f;
        max_closing = 10.0f;
        goal_object.set(null);
        period_timer = 0.0f;
        follow_range = 0.0f;
        range = 0.0f;
        period = 10.0f;
        lead = true;
    }

    public override void object_destroyed(uint id)
    {
        if (target.get() != null && target.get().get_id() == id)
        {
            target.set(null);
        }
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        return base.init(o, m, s);
    }

    public override void activate()
    {
        base.activate();
        go = (GotoBehavior?)mgr.behaviors[2];
        follow = (FollowBehavior?)mgr.behaviors[17];
        go.set_directive(goto_op);
        go.activate();
        follow.set_directive(follow_op);
        follow.keep_throttle = true;
        follow.match.set_keep_throttle(true);
        follow.move.set_cruise(2);
        follow.activate();
        goal = goto_op.position;
        arrive_range = goto_op.range;
        period_timer = 0.0f;
        Vector d = TurnHelper.get_center(target.get()) - goal;
        leading = lead;
        closing = 0.0f;
        angle = 0.0f;
        last_distance = d.Magnitude();
    }

    public override void deactivate()
    {
        if (go != null)
        {
            go.deactivate();
            go.finish();
        }
        if (follow != null)
        {
            follow.deactivate();
            follow.finish();
        }
        base.deactivate();
    }

    public override int evaluate(float arg0)
    {
        if (!directed)
        {
            return set_status(2);
        }
        if (target.get() == null)
        {
            mgr.set_behavior_result(14, 1);
            return set_status(2);
        }
        return set_status(TurnHelper.is_reachable(state.info, target.get(), range) ? 1 : 0);
    }

    public override int update()
    {
        if (target.get() == null)
        {
            directed = false;
            return result = 3;
        }
        if (owner == null)
        {
            return result = 3;
        }

        if (goto_op.gotoType == 0 && goal_object.get() == null)
        {
            directed = false;
            mgr.set_behavior_result(14, 1);
            return result = 2;
        }
        if (goto_op.gotoType == 0)
        {
            goal = TurnHelper.get_center(goal_object.get());
        }
        else if (goto_op.gotoType == 1)
        {
            goal = goto_op.position;
        }
        arrive_range = goto_op.range;

        uint ship = state.info.get_id();
        uint guided = target.get().get_id();
        Vector pos = TurnHelper.get_center(target.get());
        float distance = TurnHelper.get_distance(state.info, target.get());
        float clearance = TurnHelper.get_clearance(state.info, goal);
        float goal_distance = TurnHelper.get_distance(pos, goal);
        int go_status = 0;
        bool @checked = false;
        bool leads_me = false;
        bool ahead = goal_distance < clearance;

        if (target.get().get_behavior_id() == BEHAVIOR_FORMATION)
        {
            IObjRW? leader = null;
            target.get().get_formation_leader(ref leader);
            if (leader != null && leader.get_id() == ship)
            {
                leading = false;
                leads_me = true;
            }
        }
        if (state.formation.is_follower(guided))
        {
            leading = false;
        }

        if (period_timer > period)
        {
            period_timer = 0.0f;
            closing = last_distance - goal_distance;
            angle = (float)(
                global::System.Math.Acos(TurnHelper.clamped_dot(-target.get().get_orientation().GetK(), normalized(goal - pos))));
            last_distance = goal_distance;
            @checked = true;
        }
        else
        {
            period_timer += dt;
        }

        if (leading)
        {
            if (@checked)
            {
                if (closing < min_closing)
                {
                    if (!ahead)
                    {
                        mgr.lead_object_event(ship, guided, 8, distance, goal);
                    }
                    leading = false;
                }
                else if (closing > max_closing)
                {
                    if (angle > max_angle)
                    {
                        if (!ahead)
                        {
                            mgr.lead_object_event(ship, guided, 6, distance, goal);
                        }
                        leading = false;
                    }
                    else
                    {
                        mgr.lead_object_event(ship, guided, 5, distance, goal);
                    }
                }
                else if (distance < follow_range)
                {
                    if (!ahead)
                    {
                        mgr.lead_object_event(ship, guided, 7, distance, goal);
                    }
                    leading = false;
                }
            }
            if (leading)
            {
                follow.set_dt(dt);
                follow.update();
            }
            else
            {
                follow.deactivate();
                go.set_directive(goto_op);
                go.activate();
            }
        }
        else
        {
            if (@checked)
            {
                if (leads_me)
                {
                    mgr.lead_object_event(ship, guided, 4, distance, goal);
                }
                else if (closing < min_closing && !ahead)
                {
                    mgr.lead_object_event(ship, guided, 3, distance, goal);
                }
                else if (closing > max_closing)
                {
                    if (distance < min_range)
                    {
                        if (angle <= max_angle)
                        {
                            mgr.lead_object_event(ship, guided, 1, distance, goal);
                            leading = true;
                        }
                    }
                    else if (ahead)
                    {
                        mgr.lead_object_event(ship, guided, 4, distance, goal);
                    }
                }
                else if (distance >= min_range && !ahead)
                {
                    mgr.lead_object_event(ship, guided, 2, distance, goal);
                    leading = true;
                }
            }
            if (!leading)
            {
                go.set_dt(dt);
                go_status = go.update();
            }
            else
            {
                go.deactivate();
                follow.set_directive(follow_op);
                follow.activate();
            }
        }

        if (go_status == 2 || TurnHelper.get_clearance(state.info, goal) <= arrive_range)
        {
            if (TurnHelper.get_distance(state.info, target.get()) <= goto_op.paceNearDistance)
            {
                directed = false;
                mgr.set_behavior_result(14, 0);
                return result = 2;
            }
        }
        return result = 1;
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        bool ok = true;
        Pub.AI.DirectiveGuideOp guide = (Pub.AI.DirectiveGuideOp)op;
        go = (GotoBehavior?)mgr.behaviors[2];
        follow = (FollowBehavior?)mgr.behaviors[17];
        copy_op(goto_op, guide.gotoOp);
        copy_op(follow_op, guide.followOp);
        goal_object.set(state.surroundings.find(goto_op.target));
        period = guide.period;
        max_angle = guide.maxAngle;
        unknown110 = (float)guide.unknownAC;
        max_closing = guide.maxClosing;
        min_closing = guide.minClosing;
        if (guide.gotoOp.paceObject != 0)
        {
            target.set(state.surroundings.find(guide.gotoOp.paceObject));
            if (target.get() != null)
            {
                min_range = guide.gotoOp.paceNearDistance;
                max_range = guide.gotoOp.paceFarDistance;
                float offset = guide.followOp.offset.Magnitude();
                follow_range = offset > 0.0f ? offset + 100.0f : guide.followOp.distance;
                if (!go.set_directive(goto_op))
                {
                    ok = false;
                }
                if (!follow.set_directive(follow_op))
                {
                    ok = false;
                }
            }
            else
            {
                ok = false;
            }
        }
        range = guide.range;
        lead = guide.lead;
        directed = ok;
        return ok;
    }
}

public partial class LargeShipBehavior
{
    public LargeShipBehavior(int type) : base(type)
    {
        weapon_range = 1500.0f;
        move_timer = 0.0f;
        hold_timer = 0.0f;
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        move.init(owner, state, m);
        move.set_unknown58(true);
        face.init(owner, state, m);
        return ok;
    }

    public override void activate()
    {
        base.activate();
        move.set_turn_rate(MathConstants.Pi);
        set_avoidance(false, 3);
        float average = 0.0f, longest = 0.0f;
        if (state.maneuvers.get_gun_range(ref average, ref longest))
        {
            weapon_range = average;
        }
    }

    public override int evaluate(float arg0)
    {
        int s = 2;
        uint type = 0;
        owner.get_type(ref type);
        if ((type & OBJ_CRUISER) != 0 && state.targets.get_target() != null)
        {
            s = 1;
        }
        return set_status(s);
    }

    public override int update()
    {
        IObjRW? target = state.targets.get_target();
        if (target == null)
        {
            return result = 2;
        }

        ShipInfo info = new ShipInfo(owner, target);
        bool held = false;
        hold_timer -= dt;
        if (hold_timer <= 0.0)
        {
            hold_timer = 0.0f;
            held = true;
        }

        if ((info.get_type() & (OBJ_CAPITAL | OBJ_CRUISER | OBJ_STATION)) != 0)
        {
            Vector center = info.get_center();
            move.set_arrive_distance(LARGE_SHIP_TARGET_DISTANCE);
            move.set_mode(0);
            move.set_throttle(LARGE_SHIP_THROTTLE);
            face.face_position(center);
            move.set_target_position(center);
            hold_timer = LARGE_SHIP_HOLD_TIME;
            return result = 1;
        }

        move_timer -= dt;
        if (move_timer < 0.0f)
        {
            move_timer = LARGE_SHIP_MOVE_INTERVAL;
            Vector pos = state.ship.get().get_position();
            uint own_id = state.ship.get().get_id();
            Vector v;
            v = default;
            int count = 0;
            StdVector<ShipInfo> ships = state.surroundings.get_ships();
            foreach (ShipInfo s in ships)
            {
                float attitude = 0.0f, reverse = 0.0f;
                s.get_attitude(ref attitude, ref reverse);
                if (attitude <= Reputation.HOSTILE_REPUTATION)
                {
                    v += s.get_transform().Translation;
                    count++;
                }
            }

            bool stop = count <= 0 || !held;
            if (!stop)
            {
                v *= 1.0f / count;
                int cluster_count = 0;
                Vector cluster;
                cluster = default;
                foreach (ShipInfo s in ships)
                {
                    if (s.get_id() != own_id &&
                        (s.get_type() == OBJ_CRUISER || s.get_type() == OBJ_TRANSPORT || s.get_type() == OBJ_CAPITAL))
                    {
                        float sq = (s.get_transform().Translation - pos).MagnitudeSquared();
                        if (sq * fast_inv_sqrt(sq) < 1500.0f)
                        {
                            cluster_count++;
                            cluster += s.get_center();
                        }
                    }
                }
                if (cluster_count > 1)
                {
                    Vector away = cluster * (1.0f / cluster_count) - pos;
                    away.Normalize();
                    goal = v - away * 500.0f;
                }
                else
                {
                    goal = v;
                }

                if (pos.Y + 50.0f < goal.Y)
                {
                    goal.Y = pos.Y + 50.0f;
                }
                if (pos.Y - 50.0f > goal.Y)
                {
                    goal.Y = pos.Y - 50.0f;
                }

                float sq2 = (goal - pos).MagnitudeSquared();
                if (sq2 * fast_inv_sqrt(sq2) >= 100.0f)
                {
                    float nearest = 0.0f;
                    Vector dir = goal - pos;
                    foreach (ShipInfo s in ships)
                    {
                        if (s.get_id() != own_id && ((s.get_type() & OBJ_SOLARS) != 0 || s.get_type() == OBJ_CAPITAL))
                        {
                            dir.Normalize();
                            float radius = s.get_radius() + 500.0f;
                            float t = 0.0f;
                            float d_sq = (pos - s.get_center()).MagnitudeSquared();
                            if (d_sq * fast_inv_sqrt(d_sq) < radius)
                            {
                                stop = true;
                            }
                            else if (intersect_sphere(pos, dir, s.get_center(), radius, ref t) == 1 &&
                                (nearest == 0.0 || t < nearest))
                            {
                                nearest = t;
                            }
                        }
                    }
                    if (nearest != 0.0f)
                    {
                        goal = dir * nearest + pos;
                    }

                    if (!stop)
                    {
                        move.set_arrive_distance(LARGE_SHIP_ARRIVE_DISTANCE);
                        move.set_mode(0);
                        move.set_throttle(LARGE_SHIP_THROTTLE);
                        face.face_position(goal);
                        move.set_target_position(goal);
                        hold_timer = LARGE_SHIP_HOLD_TIME;
                    }
                }
            }
            if (stop)
            {
                move.stop();
                face.stop();
            }
        }
        face.update(dt);
        move.update(dt);
        return result = 1;
    }

    public override void deactivate()
    {
        face.stop();
        move.stop();
        base.deactivate();
    }
}

public partial class DelayBehavior
{
    public DelayBehavior(int type) : base(type)
    {
    }

    public override bool init(IObjRW? o, IBehaviorManager? m, PilotState? s)
    {
        bool ok = base.init(o, m, s);
        if (ok)
        {
            idle.init(owner, state, m);
            delay = 0.0f;
            elapsed = 0.0f;
        }
        return ok;
    }

    public override void activate()
    {
        base.activate();
        elapsed = 0.0f;
    }

    public override void deactivate()
    {
        idle.stop();
        base.deactivate();
    }

    public override int evaluate(float arg0)
    {
        return set_status(1);
    }

    public override int update()
    {
        if (owner == null)
        {
            return result = 3;
        }
        idle.update(dt);
        elapsed += dt;
        if (elapsed > delay)
        {
            elapsed = -100000000.0f;
            mgr.set_behavior_result(20, 0);
        }
        return result = 1;
    }

    public override bool set_directive(Pub.AI.BaseOp? op)
    {
        Pub.AI.DirectiveDelayOp delay_op = (Pub.AI.DirectiveDelayOp)op;
        elapsed = delay = delay_op.time;
        directed = true;
        return true;
    }
}

internal static partial class BehaviorClasses_cpp
{
    internal static bool can_trail(IObjRW? obj)
    {
        if (obj == null)
        {
            return false;
        }
        uint type = 0;
        if (obj.get_type(ref type) != 0)
        {
            return false;
        }
        if ((type & OBJ_SHIPS) == 0 || (type & OBJ_CAPITAL) != 0)
        {
            return false;
        }
        int behavior = obj.get_behavior_id();
        return behavior != BEHAVIOR_GUIDE && behavior != BEHAVIOR_FOLLOW && behavior != BEHAVIOR_LAUNCH;
    }

    internal static bool can_follow(IObjRW? self, IObjRW? leader)
    {
        if (leader == null)
        {
            return false;
        }
        if (!SinglePlayer())
        {
            CShip? ship = CShip.cast(self.cobject());
            CShip? leader_ship = CShip.cast(leader.cobject());
            if (ship != null && leader_ship != null && ship.player && leader_ship.player &&
                (ship.groupID == 0 || leader_ship.groupID == 0 || ship.groupID != leader_ship.groupID))
            {
                return false;
            }
        }
        uint type = 0;
        if (leader.get_type(ref type) != 0 || (type & OBJ_SHIPS) == 0 || (type & OBJ_CAPITAL) != 0)
        {
            return false;
        }
        int behavior = leader.get_behavior_id();
        if (behavior == BEHAVIOR_FOLLOW || behavior == BEHAVIOR_LAUNCH)
        {
            return false;
        }
        IObjRW? next = null;
        IObjRW? obj = leader;
        do
        {
            obj.get_follow_leader(ref next);
            if (next == null)
            {
                obj.get_formation_leader(ref next);
            }
            if (next == obj)
            {
                break;
            }
            if (next != null && next.get_id() == self.get_id())
            {
                return false;
            }
            obj = next;
        }
        while (next != null);
        return true;
    }

    internal const float LARGE_SHIP_MOVE_INTERVAL = 5.0f;
    internal const float LARGE_SHIP_HOLD_TIME = 30.0f;
    internal const float LARGE_SHIP_THROTTLE = 0.6f;
    internal const float LARGE_SHIP_ARRIVE_DISTANCE = 250.0f;
    internal const float LARGE_SHIP_TARGET_DISTANCE = 500.0f;
}
