
namespace Liberty.Game.Content;
using System.Collections.Generic;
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
        home_base = this.home_base;
        destination_base = this.destination_base;
    }

    public virtual void dock()
    {
        NewDirective(NPC_DIRECTIVE_DOCK, out NpcDockDirective directive, 1);
        directive.set_target(destination, ALL_OBJECTS);
        owner.cancel_directives();
        owner.add_directive(directive);
        owner.restart_directives();
    }

    public virtual void launch()
    {
        NewDirective(NPC_DIRECTIVE_LAUNCH, out NpcLaunchDirective directive, 1);
        owner.cancel_directives();
        owner.add_directive(directive);
        owner.restart_directives();
    }

    public virtual void wait()
    {
        NewDirective(NPC_DIRECTIVE_DELAY, out NpcDelayDirective directive, 1);
        uint seconds = (uint)GameRandom.Next(20, 31);
        directive.set_delay((float)seconds);
        owner.cancel_directives();
        owner.add_directive(directive);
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
            PlanRoute(owner.get_system(), owner.get_position(), home_position, directives, range);
            reverse_route();
        }
        else
        {
            PlanRoute(owner.get_system(), owner.get_position(), destination_position, directives, range);
        }

        if (directives.Count == 0)
        {
            return false;
        }

        NpcDirective? first = directives[0];
        switch (first.get_type())
        {
            case NPC_DIRECTIVE_DOCK:
                kind = 2;
                @object = ((NpcDockDirective)first).op.target;
                return true;

            case NPC_DIRECTIVE_GOTO_VEC:
                kind = 3;
                position = ((NpcGotoDirective)first).op.position;
                radius = 2000.0f;
                return true;
        }
        return false;
    }
}

public partial class NothingBehavior
{
    public NothingBehavior(MetaBehaviorParams? @params) : base(@params)
    {
        NewDirective(NPC_DIRECTIVE_DELAY, out NpcDelayDirective delay, 1);
        delay.set_delay(10000.0f);
        directive = delay;
    }

    public override MetaBehavior? clone()
    {
        return Clone();
    }

    public override void apply()
    {
        owner.cancel_directives();
        owner.add_directive(directive);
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
                    steps.Clear();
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
                    if (!FindDockReservation(owner.get_id(), ref target, ref index))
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
        List<GuideWaypoint> waypoints = new();
        Vector from = owner.get_position();
        Vector to = default;
        Matrix3 orientation = default;

        Pub.SpaceObj.GetLocation(destination, ref to, ref orientation);
        PlanWaypoints(owner.get_system(), from, to, waypoints, 1500.0f);

        if (waypoints.Count == 0 || waypoints[0].kind == 1)
        {
            kind = 2;
            @object = destination;
            return true;
        }

        GuideWaypoint waypoint = waypoints[0];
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
                    PlanRoute(owner.get_system(), owner.get_position(), position, directives, radius);
                    if (directives.Count == 0)
                    {
                        state = 4;
                    }
                    else
                    {
                        state = directives[0].get_type() == NPC_DIRECTIVE_DOCK ? 2 : 1;
                    }
                    break;

                case 1:
                {
                    Vector from = default;
                    NpcDirective? current = owner.get_current();
                    if (current.get_type() == NPC_DIRECTIVE_GOTO_VEC)
                    {
                        from = ((NpcGotoDirective)current).op.position;
                    }
                    else
                    {
                        from = owner.get_position();
                    }

                    PlanRoute(owner.get_system(), from, position, directives, radius);
                    if (directives.Count == 0)
                    {
                        state = 4;
                    }
                    else
                    {
                        switch (directives[0].get_type())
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
        List<NpcDirectives?> group = CollectFollowers(owner.leader);

        foreach (NpcDirectives? ship in group)
        {
            if (ship.get_id() != owner.get_id() && ship.in_trade_lane())
            {
                NewDirective(NPC_DIRECTIVE_DELAY, out NpcDelayDirective delay, 1);
                delay.set_delay(1.0f);
                directives.Add(delay);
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

        if (FindNearObject(owner.get_system().get_id(), position, WANDER_CLEARANCE, ref nearest))
        {
            Vector away = position - nearest;
            away.Normalize();
            away = away * 200.0f;

            SetWanderGoto(out NpcGotoDirective go, position + away, 100.0f);
            directive = go;
        }
        else
        {
            Vector center = position;
            center.Y = height;
            Vector[] points = new Vector[16];
            GetWanderPoints(center, radius, max_radius, points);

            bool found = false;
            VectorSet<uint> tried = new();
            tried.EnsureCapacity(16);

            for (uint tries = 0; tries < 16 && !found; tries++)
            {
                uint index = (uint)GameRandom.Next(16);
                while (tried.Contains(index & 15))
                {
                    index++;
                }
                index &= 15;
                tried.AddUnique(index);

                if ((zone == null || Pub.Zone.ClassifyPoint(zone[0], points[index]) < 1.0f) &&
                    IsWayClear(position, points[index], owner.get_system()))
                {
                    found = true;

                    SetWanderGoto(out NpcGotoDirective go, points[index], 500.0f);
                    directive = go;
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
                    NewDirective(NPC_DIRECTIVE_DELAY, out NpcDelayDirective delay, 1);
                    delay.set_delay(0.5f);
                    directive = delay;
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

                        SetWanderGoto(out NpcGotoDirective go, target, 250.0f);
                        directive = go;
                    }
                }
            }
        }

        owner.cancel_directives();
        owner.add_directive(directive);
        owner.restart_directives();
    }
}

internal static partial class RouteBehaviors_cpp
{
    internal const float WANDER_RADIUS = 1500.0f;
    internal const float WANDER_MAX_RADIUS = 3000.0f;
    internal const float WANDER_HEIGHT = 500.0f;

    internal static void SetWanderGoto(out NpcGotoDirective go, in Vector position, float range)
    {
        NewDirective(NPC_DIRECTIVE_GOTO_VEC, out go, 1);
        go.set_target(position, range, -1.0f, 0, false, false);
        go.op.forceCruise = false;
        go.op.noCruise = true;
        go.op.keepMoving = true;
    }
}
