
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.Linq;
using static Liberty.Game.Content.Routes_cpp;

public static partial class Globals
{
    public static bool PlanWaypoints(SystemInfo? system, in Vector from, in Vector to, List<GuideWaypoint> waypoints, float radius)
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

        while (current.ring != target.ring && planner.routes.Count > 0 && !arrived)
        {
            planner.extend(current);
            planner.pick_route(system, current);
            planner.remove_lane(current.ring);
            arrived = (current.position - target.position).MagnitudeSquared() <= LANE_END_RANGE_SQUARED;
        }

        planner.get_route(current, waypoints, false);
        waypoints.Add(new GuideWaypoint(current.position, to));

        if (planner.get_cost(system, waypoints) > (from - to).Magnitude() / CRUISE_SPEED)
        {
            return StraightRoute(from, to, radius, waypoints);
        }

        if (waypoints.Count > 0)
        {
            GuideWaypoint first = waypoints[0];
            TradeLaneRings rings = new();

            GetLaneOfRing(system, first.start_ring, rings);

            TradeLaneRing nearest = FindNearestRing(from, rings, first.end);

            first.start_ring = nearest.ring;
            first.start = nearest.position;
            if (first.start_ring == first.end_ring)
            {
                waypoints.RemoveAt(0);
                if (waypoints.Count == 0)
                {
                    waypoints.Add(new GuideWaypoint(from, to));
                }
            }
        }
        return true;
    }

    public static bool FindPlayerPath(SystemInfo? system, in Vector from, in Vector to, List<GuideWaypoint> path, float radius)
    {
        bool found = PlanWaypoints(system, from, to, path, radius);

        if (!found)
        {
            path.Clear();
            path.Add(new GuideWaypoint(from, to));
        }
        return found;
    }

    public static void PlanRoute(SystemInfo? system, in Vector from, in Vector to, DirectiveList directives, float radius)
    {
        List<GuideWaypoint> waypoints = new();

        PlanWaypoints(system, from, to, waypoints, radius);
        foreach (GuideWaypoint waypoint in waypoints)
        {
            if (waypoint.kind == 0)
            {

                NewDirective(NPC_DIRECTIVE_DOCK, out NpcDockDirective directive, 1);
                directive.set_target(waypoint.start_ring, waypoint.end_ring);
                directives.Add(directive);
            }
            else if (waypoint.kind == 1)
            {

                NewDirective(NPC_DIRECTIVE_GOTO_VEC, out NpcGotoDirective directive, 1);
                directive.set_target(waypoint.end, radius, -1.0f, 0, false, false);
                directives.Add(directive);
            }
        }
    }
}

internal static partial class Routes_cpp
{
    internal const float CRUISE_SPEED = 300.0f;
    internal const float LANE_SPEED = 2500.0f;
    internal const float LANE_END_RANGE_SQUARED = 121000000.0f;

    internal static IEnumerable<GuideWaypoint> CloneWaypoints(List<GuideWaypoint> route)
    {
        return route.Select(waypoint => waypoint.Clone());
    }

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
            List<TradeLane> lanes = system!.get_trade_lanes();

            foreach (TradeLane lane in lanes)
            {
                GuideWaypoint leg = new();

                leg.kind = 0;
                leg.start_ring = lane.rings.Count != 0 ? lane.rings[0].ring : 0;
                leg.end_ring = lane.rings.Count != 0 ? lane.rings[^1].ring : 0;
                leg.start = lane.start;
                leg.end = lane.end;
                legs.Add(leg);
            }
            if (routes.Count > 0)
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

            for (int index = 0; index < legs.Count; index++)
            {
                GuideWaypoint leg = legs[index];
                if (last.ring == leg.start_ring)
                {
                    position = leg.end;
                    routes.Add([Reversed(leg)]);
                    legs.RemoveAt(index);
                    break;
                }
                if (last.ring == leg.end_ring)
                {
                    position = leg.start;
                    routes.Add([leg.Clone()]);
                    legs.RemoveAt(index);
                    break;
                }
            }
            if (routes.Count == 0)
            {
                return false;
            }

            legs.RemoveAll(leg =>
            {
                if ((position - leg.start).MagnitudeSquared() < LANE_END_RANGE_SQUARED)
                {
                    routes.Add([leg.Clone()]);
                    return true;
                }
                if ((position - leg.end).MagnitudeSquared() < LANE_END_RANGE_SQUARED)
                {
                    routes.Add([Reversed(leg)]);
                    return true;
                }
                return false;
            });
            return true;
        }

        public void pick_route(SystemInfo? system, TradeLaneRing ring)
        {
            float best = -1.0f;

            foreach (List<GuideWaypoint> route in routes)
            {
                float cost = 0.0f;

                foreach (GuideWaypoint waypoint in route)
                {
                    cost += ((waypoint.start - start).MagnitudeSquared() + (waypoint.start - end).MagnitudeSquared()) +
                        ((waypoint.end - start).MagnitudeSquared() + (waypoint.end - end).MagnitudeSquared());
                }

                if (cost < best || best < 0.0f)
                {
                    best = cost;
                    GetLaneRing(system, route[^1].end_ring, ring);
                }
            }
        }

        public bool get_lane_end(SystemInfo? system, TradeLaneRing ring, in Vector position, TradeLaneRing lane_end)
        {
            TradeLaneRings lane = new();

            GetLaneOfRing(system, ring.ring, lane);
            if (lane.Count == 0)
            {
                lane_end.position = new Vector(0.0f, 0.0f, 0.0f);
                lane_end.ring = 0;
                return false;
            }

            TradeLaneRing first = lane[0];
            TradeLaneRing last = lane[^1];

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

        public float get_cost(SystemInfo? system, List<GuideWaypoint> route)
        {
            float cost = 0.0f;

            for (int index = 0; index < route.Count; index++)
            {
                GuideWaypoint waypoint = route[index];
                if (index == 0)
                {
                    TradeLaneRings lane = new();

                    GetLaneOfRing(system, waypoint.start_ring, lane);
                    if (lane.Count != 0)
                    {
                        TradeLaneRing nearest = FindNearestRing(start, lane, end);

                        cost += (nearest.position - start).Magnitude() / CRUISE_SPEED;
                    }
                }

                if (waypoint.kind == 1)
                {
                    cost += (waypoint.start - waypoint.end).Magnitude() / CRUISE_SPEED;
                }
                else
                {
                    cost += (waypoint.start - waypoint.end).Magnitude() / LANE_SPEED;
                }
            }
            return cost;
        }

        public void extend(TradeLaneRing ring)
        {
            List<GuideWaypoint> route = new();

            get_route(ring, route, true);
            foreach (GuideWaypoint leg in legs)
            {
                if ((leg.start - ring.position).MagnitudeSquared() <= LANE_END_RANGE_SQUARED)
                {
                    routes.Add([.. CloneWaypoints(route), leg.Clone()]);
                }
                else if ((leg.end - ring.position).MagnitudeSquared() <= LANE_END_RANGE_SQUARED)
                {
                    routes.Add([.. CloneWaypoints(route), Reversed(leg)]);
                }
            }
        }

        public void get_route(TradeLaneRing ring, List<GuideWaypoint> route, bool remove)
        {
            for (int index = 0; index < routes.Count; index++)
            {
                if (routes[index][^1].end_ring == ring.ring)
                {
                    route.Clear();
                    route.AddRange(CloneWaypoints(routes[index]));
                    if (remove)
                    {
                        routes.RemoveAt(index);
                    }
                    return;
                }
            }
        }

        public void remove_lane(uint ring)
        {
            int index = legs.FindIndex(leg => leg.end_ring == ring);
            if (index >= 0)
            {
                legs.RemoveAt(index);
            }
        }

        public List<List<GuideWaypoint>> routes = new();
        public List<GuideWaypoint> legs = new();
        public Vector start;
        public Vector end;
    }

    internal static bool StraightRoute(in Vector from, in Vector to, float radius, List<GuideWaypoint> waypoints)
    {
        waypoints.Clear();
        if ((from - to).MagnitudeSquared() > radius * radius)
        {
            waypoints.Add(new GuideWaypoint(from, to));
            return true;
        }
        return false;
    }
}
