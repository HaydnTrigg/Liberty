
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Routes_cpp;

public static partial class Globals
{
    public static bool PlanWaypoints(SystemInfo? system, in Vector from, in Vector to, StdList<GuideWaypoint> waypoints, int arg4, float radius, bool arg6)
    {
        TradeLaneRing target = FindNearestLaneEnd(system, to);
        RoutePlanner planner = new(from, to);

        if (!planner.start_routes(system))
        {
            return StraightRoute(from, to, radius, waypoints);
        }

        TradeLaneRing current = new();

        planner.pick_route(system, current);
        planner.remove_lane(current.ring);

        bool arrived = (current.position - target.position).MagnitudeSquared() <= LANE_END_RANGE_SQUARED;

        while (current.ring != target.ring && !planner.routes.empty() && !arrived)
        {
            planner.extend(current);
            planner.pick_route(system, current);
            planner.remove_lane(current.ring);
            arrived = (current.position - target.position).MagnitudeSquared() <= LANE_END_RANGE_SQUARED;
        }

        planner.get_route(current, waypoints, false);
        waypoints.push_back(new GuideWaypoint(current.position, to));

        if (planner.get_cost(system, waypoints) > (from - to).Magnitude() / CRUISE_SPEED)
        {
            return StraightRoute(from, to, radius, waypoints);
        }

        StdList<GuideWaypoint>.Iterator first = waypoints.begin();

        if (first != waypoints.end())
        {
            TradeLaneRings rings = new();

            GetLaneOfRing(system, first.Value.start_ring, rings);

            TradeLaneRing nearest = FindNearestRing(from, rings, in first.Value.end);

            first.Value.start_ring = nearest.ring;
            first.Value.start = nearest.position;
            if (first.Value.start_ring == first.Value.end_ring)
            {
                waypoints.pop_front();
                if (waypoints.empty())
                {
                    waypoints.push_back(new GuideWaypoint(from, to));
                }
            }
        }
        return true;
    }

    public static bool FindPlayerPath(uint arg0, SystemInfo? system, in Vector from, in Vector to, StdList<GuideWaypoint> path, int max, float radius, bool lanes)
    {
        bool found = PlanWaypoints(system, from, to, path, max, radius, lanes);

        if (!found)
        {
            path.clear();
            path.push_back(new GuideWaypoint(from, to));
        }
        return found;
    }

    public static int PlanRoute(SystemInfo? system, in Vector from, in Vector to, DirectiveList directives, int max, float radius)
    {
        StdList<GuideWaypoint> waypoints = new(() => new GuideWaypoint());

        PlanWaypoints(system, from, to, waypoints, max, radius, false);
        for (StdList<GuideWaypoint>.Iterator it = waypoints.begin(); it != waypoints.end(); ++it)
        {
            if (it.Value.kind == 0)
            {
                using global::Liberty.Game.Runtime.ComPtr<NpcDockDirective> directive = new();

                NewDirective(NPC_DIRECTIVE_DOCK, directive, 1);
                directive.ptr!.set_target(it.Value.start_ring, it.Value.end_ring);
                directives.add(directive.ptr);
            }
            else if (it.Value.kind == 1)
            {
                using global::Liberty.Game.Runtime.ComPtr<NpcGotoDirective> directive = new();

                NewDirective(NPC_DIRECTIVE_GOTO_VEC, directive, 1);
                directive.ptr!.set_target(it.Value.end, radius, -1.0f, 0, false, false);
                directives.add(directive.ptr);
            }
        }
        return waypoints.size();
    }
}

internal static partial class Routes_cpp
{
    internal const float CRUISE_SPEED = 300.0f;
    internal const float LANE_SPEED = 2500.0f;
    internal const float LANE_END_RANGE_SQUARED = 121000000.0f;

    internal static GuideWaypoint Reversed(GuideWaypoint leg)
    {
        GuideWaypoint reverse = new();

        reverse.kind = 0;
        reverse.start_ring = leg.end_ring;
        reverse.end_ring = leg.start_ring;
        reverse.start = leg.end;
        reverse.end = leg.start;
        return reverse;
    }

    public partial class RoutePlanner
    {
        public RoutePlanner(in Vector from, in Vector to)
        {
            start = from;
            end = to;
        }

        public bool start_routes(SystemInfo? system)
        {
            StdVector<TradeLane> lanes = system!.get_trade_lanes();

            for (StdVector<TradeLane>.Iterator lane = lanes.begin(); lane != lanes.end(); ++lane)
            {
                GuideWaypoint leg = new();

                leg.kind = 0;
                leg.start_ring = !lane.Value.rings.empty() ? lane.Value.rings.front().ring : 0;
                leg.end_ring = !lane.Value.rings.empty() ? lane.Value.rings.back().ring : 0;
                leg.start = lane.Value.start;
                leg.end = lane.Value.end;
                legs.push_back(leg);
            }
            if (!routes.empty())
            {
                return true;
            }

            TradeLaneRing first = FindNearestLaneRing(system, start);
            TradeLaneRing last = new();

            if (!get_lane_end(system, first, end, last))
            {
                return false;
            }

            Vector position = default;

            for (StdList<GuideWaypoint>.Iterator it = legs.begin(); it != legs.end(); ++it)
            {
                if (last.ring == it.Value.start_ring)
                {
                    position = it.Value.end;
                    routes.push_back(new StdList<GuideWaypoint>([Reversed(it.Value)], () => new GuideWaypoint()));
                    legs.erase(it);
                    break;
                }
                if (last.ring == it.Value.end_ring)
                {
                    position = it.Value.start;
                    routes.push_back(new StdList<GuideWaypoint>([it.Value.Clone()], () => new GuideWaypoint()));
                    legs.erase(it);
                    break;
                }
            }
            if (routes.empty())
            {
                return false;
            }

            for (StdList<GuideWaypoint>.Iterator it = legs.begin(); it != legs.end();)
            {
                if ((position - it.Value.start).MagnitudeSquared() < LANE_END_RANGE_SQUARED)
                {
                    routes.push_back(new StdList<GuideWaypoint>([it.Value.Clone()], () => new GuideWaypoint()));
                    it = legs.erase(it);
                }
                else if ((position - it.Value.end).MagnitudeSquared() < LANE_END_RANGE_SQUARED)
                {
                    routes.push_back(new StdList<GuideWaypoint>([Reversed(it.Value)], () => new GuideWaypoint()));
                    it = legs.erase(it);
                }
                else
                {
                    ++it;
                }
            }
            return true;
        }

        public void pick_route(SystemInfo? system, TradeLaneRing ring)
        {
            float best = -1.0f;

            for (StdList<StdList<GuideWaypoint>>.Iterator route = routes.begin(); route != routes.end(); ++route)
            {
                float cost = 0.0f;

                for (StdList<GuideWaypoint>.Iterator it = route.Value.begin(); it != route.Value.end(); ++it)
                {
                    cost += ((it.Value.start - start).MagnitudeSquared() + (it.Value.start - end).MagnitudeSquared()) +
                        ((it.Value.end - start).MagnitudeSquared() + (it.Value.end - end).MagnitudeSquared());
                }

                if (cost < best || best < 0.0f)
                {
                    best = cost;
                    GetLaneRing(system, route.Value.back().end_ring, ring);
                }
            }
        }

        public bool get_lane_end(SystemInfo? system, TradeLaneRing ring, in Vector position, TradeLaneRing lane_end)
        {
            TradeLaneRings lane = new();

            GetLaneOfRing(system, ring.ring, lane);
            if (lane.empty())
            {
                lane_end.position = new Vector(0.0f, 0.0f, 0.0f);
                lane_end.reputation = unchecked((uint)(-1));
                lane_end.ring = 0;
                return false;
            }

            TradeLaneRing first = lane.front();
            TradeLaneRing last = lane.back();

            if (first.ring != ring.ring &&
                (last.ring == ring.ring ||
                    (first.position - position).MagnitudeSquared() < (last.position - position).MagnitudeSquared()))
            {
                lane_end.CopyFrom(first);
            }
            else
            {
                lane_end.CopyFrom(last);
            }
            return true;
        }

        public float get_cost(SystemInfo? system, StdList<GuideWaypoint> route)
        {
            float cost = 0.0f;

            for (StdList<GuideWaypoint>.Iterator it = route.begin(); it != route.end(); ++it)
            {
                if (it == route.begin())
                {
                    TradeLaneRings lane = new();

                    GetLaneOfRing(system, it.Value.start_ring, lane);
                    if (!lane.empty())
                    {
                        TradeLaneRing nearest = FindNearestRing(start, lane, in end);

                        cost += (nearest.position - start).Magnitude() / CRUISE_SPEED;
                    }
                }

                if (it.Value.kind == 1)
                {
                    cost += (it.Value.start - it.Value.end).Magnitude() / CRUISE_SPEED;
                }
                else
                {
                    cost += (it.Value.start - it.Value.end).Magnitude() / LANE_SPEED;
                }
            }
            return cost;
        }

        public void extend(TradeLaneRing ring)
        {
            StdList<GuideWaypoint> route = new(() => new GuideWaypoint());

            get_route(ring, route, true);
            for (StdList<GuideWaypoint>.Iterator leg = legs.begin(); leg != legs.end(); ++leg)
            {
                if ((leg.Value.start - ring.position).MagnitudeSquared() <= LANE_END_RANGE_SQUARED)
                {
                    routes.push_back(route.CloneDeep());
                    routes.back().push_back(leg.Value.Clone());
                }
                else if ((leg.Value.end - ring.position).MagnitudeSquared() <= LANE_END_RANGE_SQUARED)
                {
                    routes.push_back(route.CloneDeep());
                    routes.back().push_back(Reversed(leg.Value));
                }
            }
        }

        public void get_route(TradeLaneRing ring, StdList<GuideWaypoint> route, bool remove)
        {
            for (StdList<StdList<GuideWaypoint>>.Iterator it = routes.begin(); it != routes.end(); ++it)
            {
                if (it.Value.back().end_ring == ring.ring)
                {
                    route.CopyFromDeep(it.Value);
                    if (remove)
                    {
                        routes.erase(it);
                    }
                    return;
                }
            }
        }

        public void remove_lane(uint ring)
        {
            for (StdList<GuideWaypoint>.Iterator it = legs.begin(); it != legs.end(); ++it)
            {
                if (it.Value.end_ring == ring)
                {
                    legs.erase(it);
                    return;
                }
            }
        }

        public StdList<StdList<GuideWaypoint>> routes = new();
        public StdList<GuideWaypoint> legs = new(() => new GuideWaypoint());
        public Vector start;
        public Vector end;
    }

    internal static bool StraightRoute(in Vector from, in Vector to, float radius, StdList<GuideWaypoint> waypoints)
    {
        waypoints.clear();
        if ((from - to).MagnitudeSquared() > radius * radius)
        {
            waypoints.push_back(new GuideWaypoint(from, to));
            return true;
        }
        return false;
    }
}
