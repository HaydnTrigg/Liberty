
namespace Liberty.Game.Common;
using static Liberty.Game.Common.IBehaviorManager_cpp;

public partial class IBehaviorManager
{
    public IBehaviorManager(IObjRW? ship)
    {
        target_time = 0.0f;
        target_period = 1.0f;
        stopped = false;
        stateGraph = null;
        owner.CopyFrom(ship);
        db = null;
        pathfindManager = null;
        update_now = false;
        scan_state = true;
        targeting = true;
        for (int i = 0; i < DIRECTIVE_CALLBACK_COUNT; i++)
        {
            directiveCallbacks[i] = null;
        }
        contentCallback = null;
        behavior_result = 0;
        result_behavior = -1;
        pathfindManager = new PathfindManager(this);
        PilotState state = new PilotState();
        sys = state;
        state.init(ship, this);
        for (int i = 0; i < BEHAVIOR_COUNT; i++)
        {
            behaviors[i] = CREATE_BEHAVIOR(i);
            behaviors[i].init(ship, this, state);
        }
        behaviorID = 0;
        evaluate_time = random_phase(EVALUATE_INTERVAL);
        update_time = random_phase(UPDATE_INTERVAL);
        time = 0.0f;
        target_time = random_phase(target_period);
        target_period = TARGET_INTERVAL;
        default_behavior = ship != null && ship.is_player() ? BEHAVIOR_FREE_FLIGHT : BEHAVIOR_IDLE;
        levelCamera = true;
        direction = new Vector(0.0f, 0.0f, 0.0f);
        unknown130 = false;
        shipUp = new Vector(0.0f, 1.0f, 0.0f);
        cameraUp = new Vector(0.0f, 1.0f, 0.0f);
        userTurningInput = false;
        unknown14C = 0;
        cameraMode = (IBehaviorManager.IBehaviorCameraMode)0;
        disabledManeuvers = 0;
        maneuversLocked = false;
        in_sights = 0;
        turn_sensitivity = 0.75f;
        creationType = 3;
    }

    protected virtual void Destruct()
    {
        behaviorID = -1;
        pathfindManager?.Delete();
        pathfindManager = null;
        GetPilotState(this)?.Delete();
        sys = null;
        for (int i = 0; i < BEHAVIOR_COUNT; i++)
        {
            behaviors[i]?.Delete();
            behaviors[i] = null;
        }

        foreach (IBehaviorManager.FollowerEvent e in events)
        {
            e.Delete();
        }
        owner.Delete();
    }

    public void Delete() => Destruct();

    public void connect(IObjDB? objects)
    {
        db = objects;
        for (int i = 0; i < BEHAVIOR_COUNT && behaviors[i] != null; i++)
        {
            behaviors[i].set_db(db);
        }
        GetPilotState(this).set_db(objects);
        pathfindManager.connect(objects);
    }

    public void refresh_state_graph()
    {
        if (stateGraph != null)
        {
            set_state_graph(stateGraph.id, true);
        }
    }

    public void set_state_graph(int id, bool reset)
    {
        if (stateGraph != null && stateGraph.id == id && !reset)
        {
            return;
        }
        if (owner.get().is_player())
        {
            id = 0;
            targeting = false;
        }
        uint type = 0;
        owner.get().get_type(ref type);
        if ((type & 0xFDFF) != 0)
        {
            targeting = false;
        }
        IStateGraph? graph = Pub.StateGraph.get_state_graph_internal(id);
        if (graph == stateGraph)
        {
            return;
        }
        stateGraph = graph;
        if (graph == null)
        {
            COMMON_WARNING("Common/Ai/IBehaviorManager.cpp", 191, "IBehaviorManager: state graph not found in database!");
            return;
        }
        IDirectiveInfo none = new IDirectiveInfo();
        none.kind = 0;
        set_current_directive(none, null);
    }

    public void set_behavior_result(int behavior, int result)
    {
        behavior_result = result;
        result_behavior = behavior;
    }

    public bool follow_event(uint ship, uint leader, int status, float distance)
    {
        if (GetPilotState(this).targets.mode != 0 && behaviorID == BEHAVIOR_FOLLOW && contentCallback != null)
        {
            contentCallback.follow_event(ship, leader, (Pub.AI.ContentCallback.FollowStatusType)status, distance);
            return true;
        }
        return false;
    }

    public bool pace_event(uint ship, uint @object, int what, in Vector pos)
    {
        if (GetPilotState(this).targets.mode != 0 && (behaviorID == BEHAVIOR_GOTO || behaviorID == BEHAVIOR_DOCK) && contentCallback != null)
        {
            contentCallback.tether_object_event(ship, @object, (Pub.AI.ContentCallback.TetherStatusType)what, pos);
            return true;
        }
        return false;
    }

    public bool lead_object_event(uint ship, uint @object, int progress, float distance, in Vector pos)
    {
        if (GetPilotState(this).targets.mode != 0 && behaviorID == BEHAVIOR_GUIDE && contentCallback != null)
        {
            contentCallback.lead_object_event(ship, @object, (Pub.AI.ContentCallback.LeadProgressType)progress,
                distance, pos);
            return true;
        }
        return false;
    }

    public bool request_flee_destination(uint ship, int reason, ref int type, ref Vector pos, ref uint obj, ref float range)
    {
        if (contentCallback != null)
        {
            return contentCallback.request_flee_destination(ship, (Pub.AI.ContentCallback.FleeReason)reason,
                ref type, ref pos, ref obj, ref range);
        }
        return false;
    }

    public Pub.AI.ScanResponse get_scan_response(uint scanner)
    {
        return GetPilotState(this).targets.get_scan_response(scanner);
    }

    public void check_directive_result()
    {
        if (result_behavior != -1 && (result_behavior == behaviorID || result_behavior == BEHAVIOR_LAUNCH))
        {
            directive.kind = 0;
            set_behavior(default_behavior, true, null);
            for (int i = 0; i < DIRECTIVE_CALLBACK_COUNT; i++)
            {
                if (directiveCallbacks[i] != null)
                {
                    directiveCallbacks[i].directive_event((uint)result_behavior, (uint)behavior_result);
                }
            }
        }
        result_behavior = -1;
    }

    public void update(float dt)
    {
        if (stopped || owner.get() == null)
        {
            return;
        }

        PilotState state = GetPilotState(this);
        using ScanListLock @lock = new ScanListLock(state.surroundings);
        update_events(dt);
        if (stateGraph == null)
        {
            return;
        }

        state.update(dt);
        state.formation.update_leader();
        bool player = state.info.is_player();

        if (targeting)
        {
            target_time += dt;
            if (target_time > target_period)
            {
                target_time = target_time % target_period;
                state.targets.choose_target();
            }
            IObjRW? target = state.targets.get_target();
            if (target != null)
            {
                state.maneuvers.update_weapons(target, dt, state.targets.get_subtarget());
                if (contentCallback != null && !state.info.is_player() && TurnHelper.is_facing(state.info, target, -0.7f) &&
                    TurnHelper.is_reachable(state.info, target, SIGHTS_RANGE))
                {
                    if (in_sights != target.get_id())
                    {
                        in_sights = target.get_id();
                        contentCallback.ship_in_sights_event(in_sights);
                    }
                }
                else
                {
                    in_sights = 0;
                }
            }
        }
        if (!player)
        {
            state.maneuvers.update_turrets(dt);
            state.maneuvers.fire_turrets();
        }
        pathfindManager.update(dt);
        if (owner.get().is_player() && direction.MagnitudeSquared() != 0.0f)
        {
            update_current_behavior_direction(direction);
        }

        if (contentCallback != null)
        {
            bool scanning = state.targets.mode == 2 && behaviorID == BEHAVIOR_GOTO &&
                !(directive.kind != 0 && directive.fireWeapons != 1);
            if (scanning != scan_state)
            {
                scan_state = scanning;
                contentCallback.scan_state_change(scanning);
            }
        }

        bool choose = false;
        bool evaluate = false;
        evaluate_time += dt;
        update_time += dt;
        time += dt;
        if (evaluate_time >= EVALUATE_INTERVAL)
        {
            evaluate_time = evaluate_time % EVALUATE_INTERVAL;
            choose = evaluate = true;
        }
        bool directed = directive.kind != 0 && directive.fireWeapons == 0;
        bool idle = behaviorID == BEHAVIOR_IDLE;
        if (idle)
        {
            evaluate_time = 0.0f;
            choose = evaluate = true;
        }
        if (behaviorID == -1 || behaviors[behaviorID] == null)
        {
            return;
        }

        Behavior? behavior = behaviors[behaviorID];
        if (evaluate)
        {
            int status = behavior.evaluate(time);
            if (!idle && directed)
            {
                choose = false;
            }
            if (status == 4)
            {
                set_behavior_result(behaviorID, 2);
                check_directive_result();
                return;
            }
        }

        int result = behavior.get_result();
        if (result == 2 || result == 3)
        {
            choose = true;
        }
        if (result == 0)
        {
            choose = false;
        }
        if (!directed)
        {
            if (state.surroundings.engine_kill_face_active() && behaviorID != BEHAVIOR_FACE)
            {
                choose = true;
            }
            if (state.surroundings.is_missile_near() && behaviorID != 5)
            {
                choose = true;
            }
        }

        if (owner.get().is_player())
        {
            if (result == 2 || result == 3)
            {
                set_behavior(default_behavior, true, null);
            }
            port.reset();
            choose = false;
            if (behaviorID != -1 && behaviorID != BEHAVIOR_FREE_FLIGHT)
            {
                Behavior? current = behaviors[behaviorID];
                port.steerable = current.allow_steering();
                if (result == 0 || maneuversLocked)
                {
                    port.valid = true;
                }
                port.kind = 0;
                IObjRW? dock_target = null;
                bool follower = false;
                if (behaviorID == BEHAVIOR_DOCK)
                {
                    dock_target = current.get_target2();
                }
                else if (behaviorID == BEHAVIOR_FORMATION)
                {
                    follower = true;
                    IObjRW? leader = state.formation.get_formation_leader();
                    if (leader != null)
                    {
                        if (SinglePlayer())
                        {
                            CShip? ship = CShip.cast(leader.cobject());
                            if (ship != null)
                            {
                                IBehaviorManager? mgr = ship.get_behavior_interface();
                                if (mgr != null && mgr.behaviorID == BEHAVIOR_DOCK)
                                {
                                    dock_target = mgr.behaviors[BEHAVIOR_DOCK].get_target2();
                                }
                            }
                        }
                        else if (leader.get_behavior_id() == BEHAVIOR_DOCK)
                        {
                            leader.get_target(ref dock_target);
                        }
                    }
                }
                if (dock_target != null)
                {
                    uint type = 0;
                    dock_target.get_type(ref type);
                    if (!follower || (dock_target.get_position() - owner.get().get_position()).MagnitudeSquared() < 1000000.0f)
                    {
                        port.kind = (type & 0x80) != 0 ? 2 : 1;
                    }
                }
            }
        }

        if (maneuversLocked)
        {
            choose = false;
        }
        else if (choose)
        {
            int count = 0;
            bool forced = false;
            for (int i = 0; i < BEHAVIOR_COUNT; i++)
            {
                float weight = stateGraph.weights[behaviorID][i];
                if (directive.kind == 1 && directive.behavior == i)
                {
                    weight = 0.001f;
                }
                if (weight == 0.0f)
                {
                    continue;
                }
                switch (behaviors[i].evaluate(time))
                {
                    case 0:
                        weight = 1.0f;
                        break;

                    case 2:
                    case 3:
                    case 4:
                        weight = 0.0f;
                        break;
                }
                if (weight > 0.0f)
                {
                    candidates[count].weight = weight;
                    candidates[count].behavior = i;
                    if (weight == 1.0f)
                    {
                        forced = true;
                    }
                    count++;
                }
            }

            if (count == 0)
            {
                if (directive.kind == 1)
                {
                    set_behavior_result(directive.behavior, 2);
                    directive.kind = 0;
                }
                if (behaviorID != default_behavior)
                {
                    set_behavior(default_behavior, false, null);
                }
            }
            else
            {
                int choice = -1;
                if (!forced)
                {
                    float total = 0.0f;
                    for (int j = 0; j < count; j++)
                    {
                        float w = candidates[j].weight;
                        candidates[j].weight += total;
                        total += w;
                    }
                    float pick = CRuntime.rand() * (1.0f / 32768.0f) * (total - 0.00001f) + 0.00001f;
                    int k = 0;
                    while (k < count - 1 && !(candidates[k].weight > pick))
                    {
                        k++;
                    }
                    choice = candidates[k].behavior;
                }
                else
                {
                    for (int j = 0; j < count; j++)
                    {
                        if (candidates[j].weight == 1.0f)
                        {
                            choice = candidates[j].behavior;
                        }
                    }
                }
                set_behavior(choice, false, null);
            }
        }

        behavior = behaviors[behaviorID];
        if (update_time >= UPDATE_INTERVAL || update_now || choose)
        {
            behavior.set_dt(update_time);
            behavior.update();
            update_time = 0.0f;
            update_now = false;
        }
        behavior.frame_update();
        check_directive_result();
    }

    public bool set_behavior(int behavior, bool force, Pub.AI.BaseOp? op)
    {
        int next_behavior = behavior;
        PilotState state = GetPilotState(this);
        if (state.info.is_player())
        {
            if ((disabledManeuvers & (uint)(2 << behavior)) != 0 || maneuversLocked)
            {
                return false;
            }

            if (behavior == BEHAVIOR_IDLE)
            {
                next_behavior = default_behavior;
                state.thrust.set_throttle(0.0f, 2);
                state.thrust.set_throttle(0.0f, 0);
                state.thrust.set_axis_throttle(new Vector(0.0f, 0.0f, 0.0f));
                state.thrust.set_nudge_vec(new Vector(0.0f, 0.0f, 0.0f));
                state.thrust.set_strafe_dir((StrafeDir)0);
                state.thrust.engage_afterburner(false);
            }
        }
        if (behaviorID == next_behavior && !force)
        {
            return true;
        }

        Behavior? old = behaviorID != -1 ? behaviors[behaviorID] : null;
        Behavior? next = next_behavior != -1 ? behaviors[next_behavior] : null;
        bool result = true;
        if (old != null)
        {
            old.deactivate();
        }
        if (next != null)
        {
            if (op != null)
            {
                result = next.set_directive(op);
            }
            next.activate();
        }
        behaviorID = next_behavior;
        CEqObj? eqobj = CEqObj.cast(owner.get().cobject());
        if (eqobj != null)
        {
            eqobj.behaviorID = new CEqObj.BehaviorID(next_behavior);
        }
        return result;
    }

    public void level_ship_up(bool force)
    {
        if (!levelCamera)
        {
            return;
        }
        Matrix3 orient = owner.get().get_orientation();
        if (force && global::System.MathF.Abs(Vector.Dot(orient.GetK(), new Vector(0.0f, 1.0f, 0.0f))) < LEVEL_COSINE)
        {
            levelCamera = false;
            if (GetPilotState(this).thrust.get_level_status())
            {
                shipUp = new Vector(0.0f, 1.0f, 0.0f);
                unknown130 = false;
            }
            levelCamera = true;
        }
    }

    public void update_current_behavior_direction(in Vector dir)
    {
        Vector d = dir;
        d.X = global::System.Math.Clamp(d.X, -1.0f, 1.0f);
        d.Y = global::System.Math.Clamp(d.Y, -1.0f, 1.0f);
        bool none = d.MagnitudeSquared() == 0.0f;
        userTurningInput = !none;

        Behavior? behavior;
        if (behaviorID != -1 && (behavior = behaviors[behaviorID]) != null)
        {
            update_now = true;
            if ((int)cameraMode == 1 && levelCamera)
            {
                Matrix3 orient = owner.get().get_orientation();
                Matrix3 level = Matrix3.Identity;
                level_ship_up(none);
                if (!none)
                {
                    shipUp = cameraUp;
                }
                Vector up = shipUp;
                if (TurnHelper.is_aligned(-orient.GetK(), ref level, LEVEL_COSINE + LEVEL_MARGIN, up))
                {
                    Vector right = Matrix3.TransposeMultiply(orient, level.GetI());
                    Vector top = Matrix3.TransposeMultiply(orient, level.GetJ());
                    right.X *= d.X;
                    right.Y *= -d.X;
                    top.X *= -d.Y;
                    top.Y *= d.Y;
                    Vector turn = right + top;
                    turn.Z = d.Z;
                    behavior.update_direction(turn);
                }
                else
                {
                    behavior.update_direction(new Vector(0.0f, 0.0f, 0.0f));
                }
            }
            else
            {
                unknown130 = false;
                behavior.update_direction(d);
            }
        }
        direction = d;
    }

    public void reset_current_behavior_direction()
    {
        update_now = true;
        if (behaviorID != -1 && behaviors[behaviorID] != null)
        {
            behaviors[behaviorID].update_direction(new Vector(0.0f, 0.0f, 0.0f));
        }
        direction = default;
    }

    public void update_current_behavior_throttle(float throttle)
    {
        if (behaviorID != -1 && behaviors[behaviorID] != null)
        {
            update_now = true;
            behaviors[behaviorID].update_throttle(throttle);
        }
    }

    public void update_current_behavior_engage_engine(bool on)
    {
        if (behaviorID != -1 && behaviors[behaviorID] != null)
        {
            behaviors[behaviorID].update_engage_engine(on);
        }
    }

    public void update_current_behavior_cruise(bool on)
    {
        if (behaviorID != -1 && behaviors[behaviorID] != null)
        {
            if (pathfindManager != null && pathfindManager.is_clear())
            {
                update_now = true;
                behaviors[behaviorID].update_cruise(on);
            }
            else
            {
                owner.get().request_dock_cancel(4, 0);
            }
        }
    }

    public void update_current_behavior_afterburner(bool on)
    {
        if (behaviorID != -1 && behaviors[behaviorID] != null)
        {
            update_now = true;
            behaviors[behaviorID].update_afterburner(on);
        }
    }

    public void update_current_behavior_slide_strafe_burst(StrafeDir dir)
    {
        if (behaviorID != -1 && behaviors[behaviorID] != null)
        {
            update_now = true;
            behaviors[behaviorID].update_slide_strafe_burst(dir);
        }
    }

    public void update_current_behavior_brake_reverse(bool on)
    {
        if (behaviorID != -1 && behaviors[behaviorID] != null)
        {
            update_now = true;
            behaviors[behaviorID].update_brake_reverse(on);
        }
    }

    public void update_current_behavior_auto_level(bool on)
    {
        GetPilotState(this).thrust.set_auto_level(on);
        update_current_behavior_direction(new Vector(0.0f, 0.0f, 0.0f));
    }

    public void update_current_behavior_auto_avoidance(bool on)
    {
        GetPilotState(this).thrust.set_auto_avoidance(on);
    }

    public void update_level_camera(bool on)
    {
        levelCamera = on;
    }

    public bool set_current_directive(IDirectiveInfo info, Pub.AI.BaseOp? op)
    {
        bool result = true;
        directive.CopyFrom(info);
        if (info.kind == 0)
        {
            directive.behavior = 0;
            if (behaviorID != -1)
            {
                behaviors[behaviorID].clear_directed();
            }
            set_behavior(default_behavior, false, null);
            GetPilotState(this).formation.set_follow_leader(null);
            return result;
        }
        if (directive.fireWeapons == 1 && info.kind == 1)
        {
            set_behavior(info.behavior, false, op);
            return result;
        }
        for (int i = 0; i < BEHAVIOR_COUNT; i++)
        {
            behaviors[i].clear_directed();
        }
        if (info.kind == 1)
        {
            result = set_behavior(directive.behavior, true, op);
        }
        else
        {
            set_behavior(default_behavior, false, null);
        }
        return result;
    }

    public IDirectiveInfo? get_current_directive()
    {
        return directive;
    }

    public Pub.AI.OP_RTYPE set_directive_priority(Pub.AI.DirectivePriority priority)
    {
        if (directive.kind != 0)
        {
            directive.fireWeapons = (int)priority;
            return (Pub.AI.OP_RTYPE)1;
        }
        return (Pub.AI.OP_RTYPE)3;
    }

    public void set_directive_callback(Pub.AI.DirectiveCallback? callback)
    {
        for (int i = 0; i < DIRECTIVE_CALLBACK_COUNT; i++)
        {
            if (directiveCallbacks[i] == null || directiveCallbacks[i] == callback)
            {
                directiveCallbacks[i] = callback;
                return;
            }
        }
    }

    public void set_content_callback(Pub.AI.ContentCallback? callback)
    {
        contentCallback = callback;
        if (callback != null)
        {
            creationType = (int)callback.get_creation_type();
        }
    }

    public void remove_directive_callback(Pub.AI.DirectiveCallback? callback)
    {
        for (int i = 0; i < DIRECTIVE_CALLBACK_COUNT; i++)
        {
            if (directiveCallbacks[i] == callback)
            {
                directiveCallbacks[i] = null;
            }
        }
    }

    public EvaluateResult external_player_evaluate(int behavior)
    {
        if ((!maneuversLocked || behavior == behaviorID) && (disabledManeuvers & (uint)(2 << behavior)) == 0)
        {
            return (EvaluateResult)behaviors[behavior].check(time);
        }
        return (EvaluateResult)2;
    }

    public virtual void receive(BehaviorEvent message)
    {
        if (behaviorID == -1)
        {
            return;
        }

        PilotState state = GetPilotState(this);
        switch (message.type)
        {
            case 3:
            {
                ObjectGoneEvent gone = (ObjectGoneEvent)message.data;
                state.maneuvers.clear_gun_targets();
                CShip? ship = CShip.cast(owner.get().cobject());
                if (ship != null)
                {
                    uint id = gone.ship;
                    ship.leaving_system_update(ref id);
                }
                if (gone.ship == state.info.get_id())
                {
                    state.formation.set_leader_gate(0);
                }
                state.object_destroyed(gone.ship);
                for (int i = 0; i < BEHAVIOR_COUNT; i++)
                {
                    if (behaviors[i] != null)
                    {
                        behaviors[i].object_destroyed(gone.ship);
                    }
                }
                if ((gone.gateType & 0xC40) != 0)
                {
                    IObjRW? leader = null;
                    owner.get().get_formation_leader(ref leader);
                    if (leader != null && leader.get_id() == gone.ship && leader.get_id() != owner.get().get_id())
                    {
                        state.formation.set_leader_gate((int)gone.gate);
                    }
                    behaviors[behaviorID].notify(message);
                }
                if ((gone.gateType & 0x840) != 0 && state.info.is_player() && behaviorID == BEHAVIOR_FORMATION &&
                    gone.ship == state.info.get_id())
                {
                    set_behavior(default_behavior, true, null);
                }
                break;
            }

            case 2:
            {
                if (directive.kind == 2 && ((ObjectGoneEvent)message.data).ship == (uint)directive.behavior)
                {
                    int behavior = directive.behavior;
                    directive.kind = 0;
                    directive.behavior = -1;
                    set_behavior_result(behavior, 0);
                }
                break;
            }

            case 4:
            {
                TradelaneEvent lane_event = (TradelaneEvent)message.data;
                IObjRW? leader = state.formation.get_formation_leader();
                if (leader != null && leader.get_id() == lane_event.ship)
                {
                    state.formation.set_formation_info(lane_event.enter, (int)lane_event.target, lane_event.nextRing,
                        lane_event.instant, lane_event.position);
                }
                behaviors[behaviorID].notify(message);
                break;
            }

            case 5:
            {
                FormationEvent value = (FormationEvent)message.data;
                IObjRW? leader = state.formation.get_formation_leader();
                if (leader != null && leader.get_id() == value.leader && (value.flags & 0x120) != 0)
                {
                    state.formation.set_leader_dock(value.value, value.flag);
                }
                break;
            }

            case 1:
                state.surroundings.object_added((uint)message.data);
                break;

            case 0:
                state.surroundings.on_damage((DamageEvent)message.data);
                break;

            case 6:
                state.surroundings.add_missile((MissileEvent)message.data);
                break;

            case 7:
                if ((uint)message.data == state.info.get_id())
                {
                    set_behavior(default_behavior, false, null);
                    stopped = true;
                }
                else
                {
                    state.formation.set_leader_dying();
                }
                break;
        }
    }

    public bool get_camera_level_status()
    {
        return (int)cameraMode == 1 && levelCamera;
    }

    public void submit_camera_up(in Vector up)
    {
        cameraUp = up;
    }

    public void set_ship_up_direction(in Vector up)
    {
        shipUp = up;
    }

    public Vector get_ship_up_direction()
    {
        return shipUp;
    }

    public void set_user_turning_input_state(bool state)
    {
        userTurningInput = state;
    }

    public bool get_user_turning_input_state()
    {
        return userTurningInput;
    }

    public bool cancel_behavior(CancelRequestType type)
    {
        if (behaviorID != -1)
        {
            return behaviors[behaviorID].cancel(type);
        }
        return true;
    }

    public bool allow_head_tracking()
    {
        if (behaviorID != -1)
        {
            return behaviors[behaviorID].allow_head_tracking();
        }
        return false;
    }

    public void set_personality(Pub.AI.Personality personality)
    {
        PilotState state = GetPilotState(this);
        state.personality.CopyFrom(personality);
        state.update_personality();
    }

    public void get_personality(Pub.AI.Personality personality)
    {
        personality.CopyFrom(GetPilotState(this).personality);
    }

    public void update_events(float dt)
    {
        StdList<IBehaviorManager.FollowerEvent>.Iterator it = events.begin();
        while (it != events.end())
        {
            it.Value.delay -= dt;
            if (it.Value.delay <= 0.0f)
            {
                switch (it.Value.type)
                {
                    case 0:
                        notify_followers(it.Value.leader.get(), it.Value.@event, 0.0f);
                        break;

                    case 1:
                        notify_object(it.Value.@object.get(), it.Value.@event, 0.0f);
                        break;
                }
                it.Value.Delete();
                it = events.erase(it);
            }
            else
            {
                ++it;
            }
        }
    }

    public void notify_followers(IObjRW? leader, int @event, float delay)
    {
        if (delay > 0.0f)
        {
            IBehaviorManager.FollowerEvent e = new IBehaviorManager.FollowerEvent();
            e.type = 0;
            e.leader.CopyFrom(leader);
            e.@object.CopyFrom((IObjRW?)null);
            e.@event = @event;
            e.delay = delay;
            events.push_back(e);
        }
        else if (leader != null)
        {
            IObjRW?[] followers = new IObjRW?[16];
            int count = leader.get_formation_followers(followers, 16);
            for (int i = 0; i < count; i++)
            {
                if (followers[i] != null)
                {
                    notify_object(followers[i], @event, 0.0f);
                }
            }
        }
    }

    public void notify_object(IObjRW? obj, int @event, float delay)
    {
        if (delay > 0.0f)
        {
            IBehaviorManager.FollowerEvent e = new IBehaviorManager.FollowerEvent();
            e.type = 1;
            e.leader.CopyFrom(owner.get());
            e.@object.CopyFrom(obj);
            e.@event = @event;
            e.delay = delay;
            events.push_back(e);
            return;
        }
        if (obj == null)
        {
            return;
        }

        CEqObj? eqobj = CEqObj.cast(obj.cobject());
        if (eqobj == null)
        {
            return;
        }
        IBehaviorManager? mgr = eqobj.get_behavior_interface();
        if (mgr == null)
        {
            return;
        }

        switch (@event)
        {
            case 0:
                if (mgr.behaviorID == BEHAVIOR_FORMATION && mgr.behaviors[BEHAVIOR_FORMATION] != null)
                {
                    mgr.behaviors[BEHAVIOR_FORMATION].update();
                }
                goto case 1;

            case 1:
                GetPilotState(mgr).formation.set_force_attack(false);
                break;

            case 2:
                GetPilotState(mgr).formation.set_force_attack(true);
                break;

            case 3:
                mgr.notify_followers(mgr.owner.get(), 1, 0.0f);
                break;
        }
    }

    public IObjRW? get_debugger_target()
    {
        if (behaviorID != -1)
        {
            IObjRW? target = behaviors[behaviorID].get_target();
            if (target != null)
            {
                return target;
            }
            return GetPilotState(this).targets.get_target();
        }
        return null;
    }

    public uint get_parent_id()
    {
        return GetPilotState(this).info.get_id();
    }

    public float get_closest_trailing_ship()
    {
        return GetPilotState(this).surroundings.get_closest_trailing_ship();
    }

    public bool enable_maneuver(int maneuver, bool enable)
    {
        if (maneuver == -1)
        {
            return false;
        }
        uint bit = (uint)(2 << maneuver);
        if (enable)
        {
            disabledManeuvers &= ~bit;
        }
        else
        {
            disabledManeuvers |= bit;
        }
        return true;
    }

    public bool enable_all_maneuvers()
    {
        disabledManeuvers = 0;
        return true;
    }

    public void set_turn_sensitivity(float sensitivity)
    {
        turn_sensitivity = 1.0f - global::System.Math.Clamp(sensitivity, 0.0f, 0.9f);
    }

    public float get_turn_sensitivity()
    {
        return turn_sensitivity;
    }

    public bool get_docking_port(ref IObjRW? port_object, ref int kind)
    {
        if (behaviorID == BEHAVIOR_DOCK && port.valid && port.kind == 1)
        {
            DockBehavior? dock = (DockBehavior?)behaviors[BEHAVIOR_DOCK];
            if (dock != null)
            {
                port_object = dock.target.get();
                kind = dock.dock_index;
                return true;
            }
        }
        return false;
    }

    public bool lock_maneuvers(bool @lock)
    {
        maneuversLocked = @lock;
        return true;
    }

    public IStateGraph? get_state_graph()
    {
        return stateGraph;
    }

    public SystemManager? get_sys()
    {
        return sys;
    }

    public void set_camera_mode(IBehaviorManager.IBehaviorCameraMode mode)
    {
        cameraMode = mode;
    }
}

public static partial class Globals
{
    public static IBehaviorManager? GetBehaviorManager(IObjRW? @object)
    {
        if (@object == null)
        {
            return null;
        }
        CEqObj? eqobj = CEqObj.cast(@object.cobject());
        if (eqobj == null)
        {
            return null;
        }
        IBehaviorManager? mgr = eqobj.get_behavior_interface();
        if (mgr == null)
        {
            mgr = eqobj.create_behavior_interface(@object, 0);
        }
        return mgr;
    }
}

internal static partial class IBehaviorManager_cpp
{
    internal const float LEVEL_COSINE = 0.707f;
    internal const float LEVEL_MARGIN = 0.1f;
    internal const float EVALUATE_INTERVAL = 3.0f;
    internal const float UPDATE_INTERVAL = 0.2f;
    internal const float TARGET_INTERVAL = 1.0f;
    internal const float SIGHTS_RANGE = 600.0f;
    internal const int DIRECTIVE_CALLBACK_COUNT = 5;

    internal static float random_phase(float interval)
    {
        return CRuntime.rand() * (1.0f / 32768.0f) * interval;
    }

    public partial class ScanListLock : global::System.IDisposable
    {
        public ScanListLock(Surroundings? s)
        {
            surroundings = s;
            surroundings.scanlist_held = true;
        }

        protected virtual void Destruct()
        {
            surroundings.scanlist_held = false;
        }

        public void Delete() => Destruct();

        public void Dispose() => Delete();

        private Surroundings? surroundings;
    }
}
