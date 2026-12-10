
namespace Liberty.Game.Content;
using static Liberty.Game.Content.RouteBehaviors_cpp;

public partial class RouteBehavior
{
    public virtual void reverse_route()
    {
        (home, destination) = (destination, home);
        (home_base, destination_base) = (destination_base, home_base);
    }

    public override void get_route(ref uint home, ref uint destination, ref BaseInfo? home_base, ref BaseInfo? destination_base)
    {
        home = this.home;
        destination = this.destination;
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref home_base))
        {
            home_base = this.home_base;
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref destination_base))
            {
                destination_base = this.destination_base;
            }
        }
    }

    public virtual void dock()
    {
        using ComPtr<NpcDockDirective> directive = new();
        NewDirective(NPC_DIRECTIVE_DOCK, directive, 1);
        directive.ptr.set_target(destination, ALL_OBJECTS);
        owner.cancel_directives();
        owner.add_directive(directive.ptr);
        owner.restart_directives();
    }

    public virtual void launch()
    {
        using ComPtr<NpcLaunchDirective> directive = new();
        NewDirective(NPC_DIRECTIVE_LAUNCH, directive, 1);
        owner.cancel_directives();
        owner.add_directive(directive.ptr);
        owner.restart_directives();
    }

    public virtual void wait()
    {
        using ComPtr<NpcDelayDirective> directive = new();
        NewDirective(NPC_DIRECTIVE_DELAY, directive, 1);
        uint seconds = (uint)(CRuntime.rand() * 11 / 0x8000 + 20);
        directive.ptr.set_delay((float)seconds);
        owner.cancel_directives();
        owner.add_directive(directive.ptr);
        owner.restart_directives();
    }

    public override bool get_destination(ref int kind, ref Vector position, ref uint @object, ref float radius)
    {
        if (home == 0 || destination == 0)
        {
            return false;
        }

        Vector home_position = default;
        Matrix3 orientation = default;
        Pub.SpaceObj.GetLocation(home, ref home_position, ref orientation);
        float home_distance = (owner.get_position() - home_position).MagnitudeSquared();

        Vector destination_position = default;
        Pub.SpaceObj.GetLocation(destination, ref destination_position, ref orientation);
        float destination_distance = (owner.get_position() - destination_position).MagnitudeSquared();

        DirectiveList directives = new();
        const float range = 2500.0f;
        if (home_distance < destination_distance)
        {
            PlanRoute(owner.get_system(), owner.get_position(), home_position, directives, 1, range);
            reverse_route();
        }
        else
        {
            PlanRoute(owner.get_system(), owner.get_position(), destination_position, directives, 1, range);
        }

        if (directives.empty())
        {
            directives.Delete();
            return false;
        }

        NpcDirective? first = directives.front();
        switch (first.get_type())
        {
            case NPC_DIRECTIVE_DOCK:
                kind = 2;
                @object = ((NpcDockDirective)first).op.target;
                directives.Delete();
                return true;

            case NPC_DIRECTIVE_GOTO_VEC:
                kind = 3;
                position = ((NpcGotoDirective)first).op.position;
                radius = 2000.0f;
                directives.Delete();
                return true;
        }
        directives.Delete();
        return false;
    }
}

public partial class NothingBehavior
{
    public NothingBehavior(MetaBehaviorParams? @params) : base(@params)
    {
        using ComPtr<NpcDelayDirective> delay = new();
        NewDirective(NPC_DIRECTIVE_DELAY, delay, 1);
        delay.ptr.set_delay(10000.0f);
        directive.Assign(delay.ptr);
    }

    public override MetaBehavior? clone()
    {
        return Clone();
    }

    public override void apply()
    {
        owner.cancel_directives();
        owner.add_directive(directive.ptr);
        owner.restart_directives();
    }
}

public partial class TradeBehavior
{
    public TradeBehavior(MetaBehaviorParams? @params) : base(@params)
    {
        state = 0;
        good = @params.good;
        wanted_good = @params.wanted_good;

        float radius = 0;
        Vector center = default;
        Pub.SpaceObj.GetRadius(destination, ref radius, ref center);
        task = new ApproachTask(@params.owner, center, radius + APPROACH_MARGIN);
    }

    public override MetaBehavior? clone()
    {
        return Clone();
    }

    public override void apply()
    {
        bool done = false;

        while (!done)
        {
            switch (state)
            {
                case 0:
                {
                    DirectiveList steps = new();
                    if (task.update(steps) == 3)
                    {
                        state = 1;
                    }
                    else
                    {
                        owner.set_directives(steps, (Pub.AI.DirectivePriority)0);
                        done = true;
                    }
                    steps.Delete();
                    break;
                }

                case 1:
                    dock();
                    state = 2;
                    done = true;
                    break;

                case 2:
                {
                    uint target = 0;
                    uint index = 0;
                    if (!FindDockReservation(owner.get_id(), ref target, ref index, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<uint>()))
                    {
                        reverse_route();
                        state = 0;
                    }
                    else
                    {
                        wait();
                        state = 3;
                        done = true;
                    }
                    break;
                }

                case 3:
                    launch();
                    reverse_route();
                    state = 0;
                    done = true;
                    break;
            }
        }
    }

    public override bool get_destination(ref int kind, ref Vector position, ref uint @object, ref float radius)
    {
        StdList<GuideWaypoint> waypoints = new(() => new GuideWaypoint());
        Vector from = owner.get_position();
        Vector to = default;
        Matrix3 orientation = default;

        Pub.SpaceObj.GetLocation(destination, ref to, ref orientation);
        PlanWaypoints(owner.get_system(), from, to, waypoints, 1, 1500.0f, true);

        if (waypoints.empty() || waypoints.front().kind == 1)
        {
            kind = 2;
            @object = destination;
            return true;
        }

        GuideWaypoint waypoint = waypoints.front();
        Vector ring = default;
        Matrix3 ring_orientation = default;
        Pub.SpaceObj.GetLocation(waypoint.start_ring, ref ring, ref ring_orientation);

        if ((ring - from).MagnitudeSquared() > MAX_TRADE_DISTANCE_SQUARED)
        {
            Vector offset = ring - from;
            offset.Normalize();
            position = offset * MAX_TRADE_DISTANCE + from;
            kind = 3;
            radius = 500.0f;
        }
        else
        {
            kind = 2;
            @object = waypoint.start_ring;
        }
        return true;
    }

    public override void reverse_route()
    {
        (good, wanted_good) = (wanted_good, good);
        base.reverse_route();

        ApproachTask approach = (ApproachTask)task;
        Vector position = default;
        Matrix3 orientation = default;
        float radius = 0;
        Vector center = default;

        Pub.SpaceObj.GetLocation(destination, ref position, ref orientation);
        Pub.SpaceObj.GetRadius(destination, ref radius, ref center);
        approach.radius = radius + APPROACH_MARGIN;
        approach.position = position;
        approach.state = 0;
    }
}

public partial class ApproachTask
{
    public override BehaviorTask? clone()
    {
        return Clone();
    }

    public override int update(DirectiveList directives)
    {
        for (;;)
        {
            switch (state)
            {
                case 0:
                    PlanRoute(owner.get_system(), owner.get_position(), position, directives, 1, radius);
                    if (directives.empty())
                    {
                        state = 4;
                    }
                    else
                    {
                        state = directives.front().get_type() == NPC_DIRECTIVE_DOCK ? 2 : 1;
                    }
                    break;

                case 1:
                {
                    Vector from = default;
                    NpcDirective? current = owner.get_current().ptr;
                    if (current.get_type() == NPC_DIRECTIVE_GOTO_VEC)
                    {
                        from = ((NpcGotoDirective)current).op.position;
                    }
                    else
                    {
                        from = owner.get_position();
                    }

                    PlanRoute(owner.get_system(), from, position, directives, 1, radius);
                    if (directives.empty())
                    {
                        state = 4;
                    }
                    else
                    {
                        switch (directives.front().get_type())
                        {
                            case NPC_DIRECTIVE_GOTO_VEC:
                                state = 1;
                                break;

                            case NPC_DIRECTIVE_DOCK:
                                state = 2;
                                break;
                        }
                    }
                    break;
                }

                case 2:
                    state = 3;
                    continue;

                case 3:
                    if (wait_for_followers(directives))
                    {
                        break;
                    }
                    state = 1;
                    continue;

                case 4:
                    break;

                default:
                    continue;
            }

            return get_status();
        }
    }

    public bool wait_for_followers(DirectiveList directives)
    {
        StdVector<NpcDirectives?> group = new();
        CollectFollowers(group, owner.leader);

        foreach (NpcDirectives? ship in group)
        {
            if (ship.get_id() != owner.get_id() && ship.in_trade_lane())
            {
                using ComPtr<NpcDelayDirective> delay = new();
                NewDirective(NPC_DIRECTIVE_DELAY, delay, 1);
                delay.ptr.set_delay(1.0f);
                directives.add(delay.ptr);
                return true;
            }
        }
        return false;
    }
}

public partial class WanderBehavior
{
    public WanderBehavior(MetaBehaviorParams? @params) : base(@params)
    {
        state = 0;
        zone = @params.zone;
        radius = WANDER_RADIUS;
        max_radius = WANDER_MAX_RADIUS;
        height = WANDER_HEIGHT;
    }

    public override MetaBehavior? clone()
    {
        return Clone();
    }

    public override void apply()
    {
        if (state == 0)
        {
            state = 1;
        }

        Vector position = owner.get_position();
        Vector nearest = default;

        if (FindNearObject(owner.get_system().get_id(), position, g_wander_clearance, ref nearest))
        {
            Vector away = position - nearest;
            away.Normalize();
            away = away * 200.0f;

            using ComPtr<NpcGotoDirective> go = new();
            SetWanderGoto(go, position + away, 100.0f);
            directive.Assign(go.ptr);
        }
        else
        {
            Vector center = position;
            center.Y = height;
            Vector[] points = new Vector[16];
            GetWanderPoints(center, radius, max_radius, points);

            bool found = false;
            VectorSet<uint> tried = new();
            tried.reserve(16);

            for (uint tries = 0; tries < 16 && !found; tries++)
            {
                uint index = (uint)(16 * CRuntime.rand() / 0x8000);
                while (tried.contains(index & 15))
                {
                    index++;
                }
                index &= 15;
                tried.insert(index);

                if ((zone == null || Pub.Zone.ClassifyPoint(zone[0], points[index]) < 1.0f) &&
                    IsWayClear(position, points[index], owner.get_system()))
                {
                    found = true;

                    using ComPtr<NpcGotoDirective> go = new();
                    SetWanderGoto(go, points[index], 500.0f);
                    directive.Assign(go.ptr);
                    if (radius < WANDER_RADIUS)
                    {
                        max_radius = WANDER_MAX_RADIUS;
                        radius = WANDER_RADIUS;
                    }
                }
            }

            if (!found)
            {
                if (radius > 100.0f)
                {
                    using ComPtr<NpcDelayDirective> delay = new();
                    NewDirective(NPC_DIRECTIVE_DELAY, delay, 1);
                    delay.ptr.set_delay(0.5f);
                    directive.Assign(delay.ptr);
                    radius = radius * 0.5f;
                    max_radius = max_radius * 0.5f;
                }
                else
                {
                    max_radius = WANDER_MAX_RADIUS;
                    radius = WANDER_RADIUS;
                    if (zone != null)
                    {
                        Vector zone_center = Pub.Zone.GetPos(zone[0]);
                        Vector delta = zone_center - position;
                        Vector target = default;
                        if (delta.MagnitudeSquared() > 1000000.0f)
                        {
                            delta.Normalize();
                            delta = delta * 1000.0f;
                            target = position + delta;
                        }
                        else
                        {
                            target = zone_center;
                        }

                        using ComPtr<NpcGotoDirective> go = new();
                        SetWanderGoto(go, target, 250.0f);
                        directive.Assign(go.ptr);
                    }
                }
            }
        }

        owner.cancel_directives();
        owner.add_directive(directive.ptr);
        owner.restart_directives();
    }
}

internal static partial class RouteBehaviors_cpp
{
    internal const float WANDER_RADIUS = 1500.0f;
    internal const float WANDER_MAX_RADIUS = 3000.0f;
    internal const float WANDER_HEIGHT = 500.0f;

    internal static void SetWanderGoto(global::Liberty.Game.Runtime.ComPtr<NpcGotoDirective> go, in Vector position, float range)
    {
        NewDirective(NPC_DIRECTIVE_GOTO_VEC, go, 1);
        go.ptr.set_target(position, range, -1.0f, 0, false, false);
        go.ptr.op.forceCruise = false;
        go.ptr.op.noCruise = true;
        go.ptr.op.keepMoving = true;
    }
}
