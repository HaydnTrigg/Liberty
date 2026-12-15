using System.Collections.Generic;
using System.Linq;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Space;

public static class RoutePlanning
{
    public static bool PlanWaypoints(SystemInfo system, in Vector origin, in Vector destination, List<GuideWaypoint> waypoints, float radius)
    {
        TradeLaneRing target = LaneRingFinder.FindNearestLaneEnd(system, destination);
        RoutePlanner planner = new(origin, destination);

        if (!planner.StartRoutes(system))
        {
            return StraightRoute(origin, destination, radius, waypoints);
        }

        TradeLaneRing current = new();

        planner.PickRoute(system, current);
        planner.RemoveLane(current.Ring);

        bool arrived = (current.Position - target.Position).MagnitudeSquared() <= LaneEndRangeSquared;

        while (current.Ring != target.Ring && planner.Routes.Count > 0 && !arrived)
        {
            planner.Extend(current);
            planner.PickRoute(system, current);
            planner.RemoveLane(current.Ring);
            arrived = (current.Position - target.Position).MagnitudeSquared() <= LaneEndRangeSquared;
        }

        planner.GetRoute(current, waypoints, false);
        waypoints.Add(new GuideWaypoint(current.Position, destination));

        if (planner.GetCost(system, waypoints) > (origin - destination).Magnitude() / CruiseSpeed)
        {
            return StraightRoute(origin, destination, radius, waypoints);
        }

        if (waypoints.Count > 0)
        {
            GuideWaypoint first = waypoints[0];
            TradeLaneRings rings = new();

            LaneRingFinder.GetLaneOfRing(system, first.StartRing, rings);

            TradeLaneRing nearest = LaneRingFinder.FindNearestRing(origin, rings, first.End);

            first.StartRing = nearest.Ring;
            first.Start = nearest.Position;
            if (first.StartRing == first.EndRing)
            {
                waypoints.RemoveAt(0);
                if (waypoints.Count == 0)
                {
                    waypoints.Add(new GuideWaypoint(origin, destination));
                }
            }
        }
        return true;
    }

    public static bool FindPlayerPath(SystemInfo system, in Vector origin, in Vector destination, List<GuideWaypoint> path, float radius)
    {
        bool found = PlanWaypoints(system, origin, destination, path, radius);

        if (!found)
        {
            path.Clear();
            path.Add(new GuideWaypoint(origin, destination));
        }
        return found;
    }

    public static void PlanRoute(SystemInfo system, in Vector origin, in Vector destination, DirectiveList directives, float radius)
    {
        List<GuideWaypoint> waypoints = new();

        PlanWaypoints(system, origin, destination, waypoints, radius);
        foreach (GuideWaypoint waypoint in waypoints)
        {
            if (waypoint.Kind == GuideWaypointKind.TradeLane)
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.Dock, out NpcDockDirective directive, ShipAi.DirectivePriority.MayFight);
                directive.SetTarget(waypoint.StartRing, waypoint.EndRing);
                directives.Add(directive);
            }
            else if (waypoint.Kind == GuideWaypointKind.StraightFlight)
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.GotoPosition, out NpcGotoDirective directive, ShipAi.DirectivePriority.MayFight);
                directive.SetTarget(waypoint.End, radius, -1.0f, ObjectId.None, false, false);
                directives.Add(directive);
            }
        }
    }

    internal const float CruiseSpeed = 300.0f;
    internal const float LaneSpeed = 2500.0f;
    internal const float LaneEndRangeSquared = 121000000.0f;

    internal static IEnumerable<GuideWaypoint> CloneWaypoints(List<GuideWaypoint> route)
    {
        return route.Select(waypoint => waypoint.Clone());
    }

    internal static GuideWaypoint Reversed(GuideWaypoint leg)
    {
        GuideWaypoint reverse = new();

        reverse.Kind = GuideWaypointKind.TradeLane;
        reverse.StartRing = leg.EndRing;
        reverse.EndRing = leg.StartRing;
        reverse.Start = leg.End;
        reverse.End = leg.Start;
        return reverse;
    }

    internal static bool StraightRoute(in Vector origin, in Vector destination, float radius, List<GuideWaypoint> waypoints)
    {
        waypoints.Clear();
        if ((origin - destination).MagnitudeSquared() > radius * radius)
        {
            waypoints.Add(new GuideWaypoint(origin, destination));
            return true;
        }
        return false;
    }
}
