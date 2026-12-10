
namespace Liberty.Game.Content;
using static Liberty.Game.Content.GuideBehaviors_cpp;

public partial class GotoGuideBehavior
{
    public GotoGuideBehavior(GotoGuideDef? def) : base(def)
    {
        offset = def.offset;
        destination = def.destination;
        radius = def.radius;
        target_name = def.target;
        target = 0;
        cruise = def.cruise;
        no_cruise = def.no_cruise;
        lead = def.lead;
        state = 1;
        last_state = 0;
        priority = def.priority;
        waypoints.CopyFromDeep(def.waypoints);
        get_going_timer = 0.0f;
        get_going_calls = 0;
        changed = false;
        node_end_called = false;

        if (owner != null)
        {
            refresh_Own();

            SystemInfo? system = owner.get_system();
            if (system != null && waypoints.empty())
            {
                PlanGuideWaypoints(system, owner.get_position(), destination, waypoints);
            }
            AddGuidedShip(owner);
        }
    }

    protected override void Destruct()
    {
        Pub.AI.lock_maneuvers(target, false);
        RemoveGuidedShip(owner);
        directive.Dispose();
        base.Destruct();
    }

    public override MetaBehavior? clone()
    {
        return Clone();
    }

    public override void set_owner(NpcShip? owner)
    {
        bool first = this.owner == null;
        if (!first)
        {
            RemoveGuidedShip(this.owner);
        }

        this.owner = owner;
        if (owner != null)
        {
            if (first)
            {
                refresh();
            }

            SystemInfo? system = owner.get_system();
            if (system != null)
            {
                PlanGuideWaypoints(system, owner.get_position(), destination, waypoints);
            }
            AddGuidedShip(owner);
        }
    }

    public override void refresh()
    {
        refresh_Own();
    }

    private void refresh_Own()
    {
        if (owner != null)
        {
            target = owner.get_system().find_object_id(target_name, owner.get_controller());
        }
    }

    public override void reset()
    {
        state = 1;
        last_state = 0;
    }

    public override bool get_destination(ref int kind, ref Vector position, ref uint @object, ref float radius)
    {
        bool found = false;

        if (waypoints.empty())
        {
            return false;
        }

        GuideWaypoint waypoint = waypoints.front().Clone();
        while (!found && !waypoints.empty())
        {
            switch (last_state)
            {
                case 2:
                    if ((owner.get_position() - waypoint.start).Magnitude() < GUIDE_RANGE)
                    {
                        if (state == 6)
                        {
                            return false;
                        }
                        set_state(6);
                    }
                    else
                    {
                        kind = 3;
                        position = waypoint.start;
                        radius = GUIDE_RANGE;
                        found = true;
                    }
                    break;

                case 3:
                case 5:
                    kind = 3;
                    position = waypoint.end;
                    radius = GUIDE_RANGE;
                    found = true;
                    break;

                case 6:
                    if ((owner.get_position() - waypoint.end).Magnitude() < GUIDE_RANGE)
                    {
                        if (state == 9)
                        {
                            return false;
                        }
                        set_state(9);
                    }
                    else
                    {
                        kind = 3;
                        position = waypoint.end;
                        radius = GUIDE_RANGE;
                        found = true;
                    }
                    break;

                case 9:
                    waypoints.pop_front();
                    set_state(waypoints.empty() ? 10 : 2);
                    break;

                default:
                    return false;
            }
        }

        return found;
    }

    public bool check_target(int state, uint @object)
    {
        if (state != 7)
        {
            return target_in_group();
        }

        GuideWaypoint waypoint = current_waypoint();
        SystemInfo? system = owner.get_system();
        if (waypoint.kind != 0 || system == null)
        {
            return false;
        }

        StdVector<TradeLaneRing> rings = new();
        if (system.get_trade_lane(@object, rings))
        {
            foreach (TradeLaneRing ring in rings)
            {
                if (ring.ring == waypoint.start_ring || ring.ring == waypoint.end_ring)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public bool find_lane_entry()
    {
        GuideWaypoint waypoint = current_waypoint();
        if (waypoint.kind != 0)
        {
            return false;
        }

        Vector position = default;
        Matrix3 orientation = default;
        Pub.SpaceObj.GetLocation(target, ref position, ref orientation);

        SystemInfo? system = owner.get_system();
        if (system == null)
        {
            return false;
        }

        StdVector<TradeLaneRing> rings = new();
        if (!system.get_trade_lane(waypoint.start_ring, rings))
        {
            return false;
        }

        TradeLaneRing ring = FindNearestRing(position, rings, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
        if ((position - ring.position).MagnitudeSquared() < LANE_ENTRY_RANGE * LANE_ENTRY_RANGE)
        {
            lane_entry = ring.position;
            return true;
        }
        return false;
    }

    public bool find_near_waypoint()
    {
        if (waypoints.empty())
        {
            return false;
        }

        Vector position = default;
        Matrix3 orientation = default;
        Pub.SpaceObj.GetLocation(target, ref position, ref orientation);

        for (StdList<GuideWaypoint>.Iterator it = waypoints.begin(); it != waypoints.end(); ++it)
        {
            if (it != waypoints.begin() && (position - it.Value.start).MagnitudeSquared() < WAYPOINT_RANGE * WAYPOINT_RANGE &&
                (owner.get_position() - position).MagnitudeSquared() >= 4000000.0f)
            {
                lane_entry = it.Value.start;
                return true;
            }
            if ((position - it.Value.end).MagnitudeSquared() < WAYPOINT_RANGE * WAYPOINT_RANGE &&
                (owner.get_position() - position).MagnitudeSquared() >= 4000000.0f)
            {
                lane_entry = it.Value.end;
                return true;
            }
        }
        return false;
    }

    public override void handle_event(int @event, object? data)
    {
        float range = GUIDE_RANGE < radius ? radius : GUIDE_RANGE;

        if (owner == null)
        {
            return;
        }

        if (waypoints.empty())
        {
            set_state(10);
        }
        GuideWaypoint waypoint = current_waypoint();
        int kind = waypoint.kind;

        switch (@event)
        {
            case (int)CONTROLLER_MSG_LANE_REQUEST:
            {
                LaneRequestMessage request = (LaneRequestMessage)data;
                if (state >= 2 && state <= 5 && request.ship == target && check_target(7, request.target))
                {
                    set_state(7);
                }
                break;
            }

            case (int)CONTROLLER_MSG_TRADELANE_ENTER:
            {
                TradelaneMessage lane = (TradelaneMessage)data;
                if (lane.ship == target && check_target(7, lane.ring1))
                {
                    Pub.AI.lock_maneuvers(target, true);
                }
                break;
            }

            case (int)CONTROLLER_MSG_FORMATION_REQUEST:
            {
                ShipRequestMessage request = (ShipRequestMessage)data;
                if (state == 3 && target == request.ship && owner.get_id() == request.target)
                {
                    set_state(7);
                }
                break;
            }

            case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
                if (state == 4)
                {
                    ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data;
                    StdList<uint>.Iterator it = Std.find(attackers.begin(), attackers.end(), destroyed.@object);
                    if (it != attackers.end())
                    {
                        attackers.erase(it);
                    }
                    if (attackers.empty())
                    {
                        owner.set_quiet(false);
                        set_state(last_state);
                    }
                }
                break;

            case (int)CONTROLLER_MSG_HEARTBEAT:
                switch (state)
                {
                    case 1:
                        set_state(2);
                        break;

                    case 2:
                        if ((owner.get_position() - waypoint.start).MagnitudeSquared() < range * range)
                        {
                            if (kind == 0)
                            {
                                MPlayer? player = FindPlayerByShip(target);
                                if (player != null)
                                {
                                    if (check_target(player.get_maneuver(), (uint)player.get_maneuver_target()))
                                    {
                                        set_state(7);
                                    }
                                    else
                                    {
                                        SayGuideLine(owner, target, "mb_gg_cmd_enter_tl");
                                        set_state(3);
                                    }
                                }
                            }
                            else if (kind == 1)
                            {
                                set_state(6);
                            }
                        }
                        else if (find_near_waypoint())
                        {
                            set_state(8);
                        }
                        break;

                    case 3:
                        if ((find_lane_entry() || target_in_group()) && !owner.is_class_member(SHIPCLASS_LARGE_SHIPS))
                        {
                            get_going_timer = 0;
                            get_going_calls = 0;
                            set_state(5);
                        }
                        else if (find_near_waypoint())
                        {
                            get_going_timer = 0;
                            get_going_calls = 0;
                            set_state(8);
                        }
                        else if (get_going_timer >= COMMAND_INTERVAL)
                        {
                            if (get_going_calls >= 5)
                            {
                                if (kind == 0)
                                {
                                    set_state(7);
                                }
                                else if (kind == 1)
                                {
                                    set_state(6);
                                }
                            }
                            else
                            {
                                SayGuideLine(owner, target, "mb_gg_cmd_get_going");
                                get_going_calls++;
                            }
                            get_going_timer = 0;
                        }
                        get_going_timer += (float)data;
                        break;

                    case 5:
                    {
                        MPlayer? player = FindPlayerByShip(target);
                        if (find_lane_entry() || target_in_group())
                        {
                            if (player != null && check_target(player.get_maneuver(), (uint)player.get_maneuver_target()))
                            {
                                set_state(7);
                            }
                            else if ((owner.get_position() - waypoint.end).MagnitudeSquared() < range * range)
                            {
                                set_state(9);
                            }
                        }
                        else
                        {
                            set_state(3);
                        }
                        break;
                    }

                    case 6:
                    case 7:
                        if ((owner.get_position() - waypoint.end).MagnitudeSquared() < range * range)
                        {
                            set_state(9);
                        }
                        break;

                    case 8:
                        if ((owner.get_position() - lane_entry).MagnitudeSquared() < range * range)
                        {
                            SystemInfo? system = owner.get_system();
                            if (system != null)
                            {
                                PlanGuideWaypoints(system, owner.get_position(), destination, waypoints);
                            }
                            set_state(2);
                        }
                        break;

                    case 9:
                    {
                        NpcDirectives? ship = null;
                        SystemInfo? system = owner.get_system();
                        if (system != null)
                        {
                            ship = system.find_ship(target);
                        }

                        if (find_near_waypoint())
                        {
                            node_end_called = false;
                            set_state(8);
                        }
                        else if (ship != null && (ship.get_position() - owner.get_position()).MagnitudeSquared() < 4000000.0f)
                        {
                            node_end_called = false;
                            waypoints.pop_front();
                            set_state(waypoints.empty() ? 10 : 2);
                        }
                        else if (!node_end_called)
                        {
                            node_end_called = true;
                            SayGuideLine(owner, target, "mb_gg_cmd_at_node_end");
                        }
                        break;
                    }

                    case 10:
                        done = true;
                        break;
                }
                break;

            case (int)CONTROLLER_MSG_TRADELANE_LEAVE:
            {
                TradelaneMessage lane = (TradelaneMessage)data;
                if (lane.ship == target)
                {
                    Pub.AI.lock_maneuvers(target, false);
                }
                if (lane.ship == owner.get_id() && state == 7 &&
                    (owner.get_position() - waypoint.end).MagnitudeSquared() > range * range)
                {
                    set_state(3);
                }
                break;
            }

            case CONTENT_MSG_COMBAT_STATE:
            {
                CombatStateMessage combat = (CombatStateMessage)data;
                int type = (int)combat.type;
                uint attacker = combat.sender;
                bool involved = attacker == target || attacker == owner.get_id() || combat.receiver == target ||
                    combat.receiver == owner.get_id();

                switch (state)
                {
                    case 4:
                        if (type == 4 || type == 3)
                        {
                            StdList<uint>.Iterator it = Std.find(attackers.begin(), attackers.end(), attacker);
                            if (it != attackers.end())
                            {
                                attackers.erase(it);
                            }
                            if (attackers.empty())
                            {
                                owner.set_quiet(false);
                                set_state(last_state);
                            }
                        }
                        else if (type == 0 && involved)
                        {
                            if (Std.find(attackers.begin(), attackers.end(), attacker) == attackers.end())
                            {
                                attackers.push_back(attacker);
                            }
                        }
                        break;

                    case 2:
                    case 3:
                    case 5:
                    case 7:
                        if (type == 0 && involved)
                        {
                            if (Std.find(attackers.begin(), attackers.end(), attacker) == attackers.end())
                            {
                                attackers.push_back(attacker);
                            }
                            if (state == 7)
                            {
                                state = 3;
                            }
                            owner.set_quiet(true);
                            set_state(4);
                        }
                        break;
                }
                break;
            }
        }

        if (changed)
        {
            apply();
        }
    }

    public override void apply()
    {
        GuideWaypoint waypoint = current_waypoint();

        if (!changed || owner.in_trade_lane())
        {
            return;
        }

        changed = false;
        DirectiveList directives = new();

        switch (state)
        {
            case 2:
            {
                using ComPtr<NpcGuideDirective> go = new();
                NewDirective(NPC_DIRECTIVE_GUIDE, go, priority);
                go.ptr.setup(target, offset, waypoint.start, 500.0f, no_cruise, cruise, lead, false);
                directive.Assign(go.ptr);
                directives.add(directive.ptr);
                break;
            }

            case 3:
                owner.cancel_directives();
                break;

            case 5:
            {
                using ComPtr<NpcGuideDirective> go = new();
                object? created = go.Out();
                CreateDirective(NPC_DIRECTIVE_GUIDE, ref created);
                go.ptr = (NpcGuideDirective?)created;
                go.ptr.setup(target, offset, lane_entry, 500.0f, no_cruise, cruise, lead, false);
                directive.Assign(go.ptr);
                directives.add(directive.ptr);
                break;
            }

            case 6:
            {
                using ComPtr<NpcGuideDirective> go = new();
                NewDirective(NPC_DIRECTIVE_GUIDE, go, priority);
                go.ptr.setup(target, offset, waypoint.end, 500.0f, no_cruise, cruise, lead, true);
                directive.Assign(go.ptr);
                directives.add(directive.ptr);
                break;
            }

            case 7:
            {
                SystemInfo? system = owner.get_system();
                if (system != null)
                {
                    StdVector<TradeLaneRing> rings = new();
                    system.get_trade_lane(waypoint.end_ring, rings);
                    TradeLaneRing ring = FindNearestRing(owner.get_position(), rings, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());

                    using ComPtr<NpcDockDirective> dock = new();
                    object? created = dock.Out();
                    CreateDirective(NPC_DIRECTIVE_DOCK, ref created);
                    dock.ptr = (NpcDockDirective?)created;
                    dock.ptr.set_target(ring.ring, waypoint.end_ring);
                    directive.Assign(dock.ptr);
                    directives.add(directive.ptr);
                }
                break;
            }

            case 8:
            {
                SystemInfo? system = owner.get_system();
                if (system != null)
                {
                    PlanRoute(system, owner.get_position(), lane_entry, directives, 25, radius);
                }
                break;
            }

            case 10:
            {
                using ComPtr<NpcGuideDirective> go = new();
                NewDirective(NPC_DIRECTIVE_GUIDE, go, priority);
                go.ptr.setup(target, offset, destination, radius, no_cruise, cruise, lead, false);
                directive.Assign(go.ptr);
                directives.add(directive.ptr);
                break;
            }
        }

        owner.set_directives(directives, (Pub.AI.DirectivePriority)0);
        directives.Delete();
    }
}

public partial class DockGuideBehavior
{
    public DockGuideBehavior(DockGuideDef? def) : base(def)
    {
        dock_target = def.dock_target;
        dock_changed = false;
        docked = false;

        refresh_Own();
        if (owner != null)
        {
            SystemInfo? system = owner.get_system();
            if (system != null)
            {
                PlanGuideWaypoints(system, owner.get_position(), destination, waypoints);
            }
        }
    }

    protected DockGuideBehavior(DockGuideBehavior other) : base(other)
    {
        dock_target = other.dock_target;
        dock_changed = other.dock_changed;
        docked = false;

        refresh_Own();
    }

    public override MetaBehavior? clone()
    {
        return Clone();
    }

    public override void refresh()
    {
        refresh_Own();
    }

    private void refresh_Own()
    {
        Matrix3 orientation = default;

        base.refresh();
        Pub.SpaceObj.GetLocation(dock_target, ref destination, ref orientation);
    }

    public override void handle_event(int @event, object? data)
    {
        switch (@event)
        {
            case (int)CONTROLLER_MSG_HEARTBEAT:
                switch (state)
                {
                    case 13:
                        done = true;
                        break;

                    case 10:
                        docked = true;
                        done = false;
                        set_dock_state(12);
                        break;

                    default:
                        if (!docked)
                        {
                            base.handle_event(@event, data);
                        }
                        break;
                }
                break;

            case (int)CONTROLLER_MSG_DOCKED:
                if (state != 12)
                {
                    if (!docked)
                    {
                        base.handle_event(@event, data);
                    }
                }
                else
                {
                    DockedMessage dock = (DockedMessage)data;
                    uint type = 0;
                    if (dock.ship == owner.get_id() && Pub.SpaceObj.GetType(dock_target, ref type) == 0)
                    {
                        uint @base = 0;
                        Pub.SpaceObj.GetDockingTarget(dock_target, ref @base);
                        if (((type & OBJ_STATION) != 0 && !IsNullID(dock.target) && @base == dock.target) ||
                            ((type & OBJ_DOCKING_RING) != 0 && dock_target == dock.host))
                        {
                            set_dock_state(13);
                        }
                    }
                }
                break;

            case (int)CONTROLLER_MSG_JUMP_OUT:
                if (state != 12)
                {
                    if (!docked)
                    {
                        base.handle_event(@event, data);
                    }
                }
                else
                {
                    JumpOutMessage jump = (JumpOutMessage)data;
                    uint type = 0;
                    if (jump.ship == owner.get_id() && Pub.SpaceObj.GetType(dock_target, ref type) == 0 &&
                        (type & OBJ_GATES) != 0 && dock_target == jump.gate)
                    {
                        set_dock_state(13);
                    }
                }
                break;

            case (int)CONTROLLER_MSG_TRADELANE_ENTER:
                if (state != 12)
                {
                    if (!docked)
                    {
                        base.handle_event(@event, data);
                    }
                }
                else
                {
                    TradelaneMessage lane = (TradelaneMessage)data;
                    if (lane.ship == owner.get_id() && lane.ring1 == dock_target)
                    {
                        set_dock_state(13);
                    }
                }
                break;

            default:
                if (!docked)
                {
                    base.handle_event(@event, data);
                }
                break;
        }

        if (dock_changed)
        {
            apply();
        }
    }

    public override void apply()
    {
        if (!docked)
        {
            base.apply();
        }

        if (dock_changed && !owner.in_trade_lane())
        {
            if (state == 12)
            {
                DirectiveList directives = new();
                using ComPtr<NpcDockDirective> dock = new();
                object? created = dock.Out();
                CreateDirective(NPC_DIRECTIVE_DOCK, ref created);
                dock.ptr = (NpcDockDirective?)created;
                dock.ptr.set_target(dock_target, ALL_OBJECTS);
                directive.Assign(dock.ptr);
                directives.add(directive.ptr);
                owner.set_directives(directives, (Pub.AI.DirectivePriority)0);
                directives.Delete();
            }
            dock_changed = false;
        }
    }
}

internal static partial class GuideBehaviors_cpp
{
    internal const float GUIDE_RANGE = 1500.0f;
    internal const float WAYPOINT_RANGE = 1500.0f;
    internal const float LANE_ENTRY_RANGE = 3000.0f;
    internal const float COMMAND_INTERVAL = 30.0f;

    internal static void PlanGuideWaypoints(SystemInfo? system, in Vector from, in Vector to, StdList<GuideWaypoint> waypoints)
    {
        waypoints.clear();
        PlanWaypoints(system, from, to, waypoints, 25, 1000.0f, false);
    }

    internal static void SayGuideLine(NpcShip? owner, uint target, string? line)
    {
        uint voice = 0;
        Pub.SpaceObj.GetVoiceID(owner.get_id(), ref voice);

        SystemInfo? system = owner.get_system();
        if (system != null)
        {
            string text = "";
            if (GetLineVariant(line, "-", voice, ref text) == 0)
            {
                system.send_comm(owner.get_id(), target, Pub.GetNicknameId(text), 0, 0, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>(), 0.5f);
            }
        }
    }
}
