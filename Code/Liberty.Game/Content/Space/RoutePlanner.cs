using System.Collections.Generic;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Space;

public class RoutePlanner
{
    public RoutePlanner(in Vector origin, in Vector destination)
    {
        Start = origin;
        End = destination;
    }

    public bool StartRoutes(SystemInfo system)
    {
        List<TradeLane> lanes = system.GetTradeLanes();

        foreach (TradeLane lane in lanes)
        {
            GuideWaypoint leg = new();

            leg.Kind = GuideWaypointKind.TradeLane;
            leg.StartRing = lane.Rings.Count != 0 ? lane.Rings[0].Ring : ObjectId.None;
            leg.EndRing = lane.Rings.Count != 0 ? lane.Rings[^1].Ring : ObjectId.None;
            leg.Start = lane.Start;
            leg.End = lane.End;
            Legs.Add(leg);
        }
        if (Routes.Count > 0)
        {
            return true;
        }

        TradeLaneRing first = LaneRingFinder.FindNearestLaneRing(system, Start);
        TradeLaneRing last = new();

        if (!GetLaneEnd(system, first, End, last))
        {
            return false;
        }

        Vector position = default;

        for (int index = 0; index < Legs.Count; index++)
        {
            GuideWaypoint leg = Legs[index];
            if (last.Ring == leg.StartRing)
            {
                position = leg.End;
                Routes.Add([RoutePlanning.Reversed(leg)]);
                Legs.RemoveAt(index);
                break;
            }
            if (last.Ring == leg.EndRing)
            {
                position = leg.Start;
                Routes.Add([leg.Clone()]);
                Legs.RemoveAt(index);
                break;
            }
        }
        if (Routes.Count == 0)
        {
            return false;
        }

        Legs.RemoveAll(leg =>
        {
            if ((position - leg.Start).MagnitudeSquared() < RoutePlanning.LaneEndRangeSquared)
            {
                Routes.Add([leg.Clone()]);
                return true;
            }
            if ((position - leg.End).MagnitudeSquared() < RoutePlanning.LaneEndRangeSquared)
            {
                Routes.Add([RoutePlanning.Reversed(leg)]);
                return true;
            }
            return false;
        });
        return true;
    }

    public void PickRoute(SystemInfo system, TradeLaneRing ring)
    {
        float best = -1.0f;

        foreach (List<GuideWaypoint> route in Routes)
        {
            float cost = 0.0f;

            foreach (GuideWaypoint waypoint in route)
            {
                cost += ((waypoint.Start - Start).MagnitudeSquared() + (waypoint.Start - End).MagnitudeSquared()) +
                    ((waypoint.End - Start).MagnitudeSquared() + (waypoint.End - End).MagnitudeSquared());
            }

            if (cost < best || best < 0.0f)
            {
                best = cost;
                LaneRingFinder.GetLaneRing(system, route[^1].EndRing, ring);
            }
        }
    }

    public bool GetLaneEnd(SystemInfo system, TradeLaneRing ring, in Vector position, TradeLaneRing laneEnd)
    {
        TradeLaneRings lane = new();

        LaneRingFinder.GetLaneOfRing(system, ring.Ring, lane);
        if (lane.Count == 0)
        {
            laneEnd.Position = new Vector(0.0f, 0.0f, 0.0f);
            laneEnd.Ring = ObjectId.None;
            return false;
        }

        TradeLaneRing first = lane[0];
        TradeLaneRing last = lane[^1];

        if (first.Ring != ring.Ring &&
            (last.Ring == ring.Ring ||
                (first.Position - position).MagnitudeSquared() < (last.Position - position).MagnitudeSquared()))
        {
            laneEnd.CopyFrom(first);
        }
        else
        {
            laneEnd.CopyFrom(last);
        }
        return true;
    }

    public float GetCost(SystemInfo system, List<GuideWaypoint> route)
    {
        float cost = 0.0f;

        for (int index = 0; index < route.Count; index++)
        {
            GuideWaypoint waypoint = route[index];
            if (index == 0)
            {
                TradeLaneRings lane = new();

                LaneRingFinder.GetLaneOfRing(system, waypoint.StartRing, lane);
                if (lane.Count != 0)
                {
                    TradeLaneRing nearest = LaneRingFinder.FindNearestRing(Start, lane, End);

                    cost += (nearest.Position - Start).Magnitude() / RoutePlanning.CruiseSpeed;
                }
            }

            if (waypoint.Kind == GuideWaypointKind.StraightFlight)
            {
                cost += (waypoint.Start - waypoint.End).Magnitude() / RoutePlanning.CruiseSpeed;
            }
            else
            {
                cost += (waypoint.Start - waypoint.End).Magnitude() / RoutePlanning.LaneSpeed;
            }
        }
        return cost;
    }

    public void Extend(TradeLaneRing ring)
    {
        List<GuideWaypoint> route = new();

        GetRoute(ring, route, true);
        foreach (GuideWaypoint leg in Legs)
        {
            if ((leg.Start - ring.Position).MagnitudeSquared() <= RoutePlanning.LaneEndRangeSquared)
            {
                Routes.Add([.. RoutePlanning.CloneWaypoints(route), leg.Clone()]);
            }
            else if ((leg.End - ring.Position).MagnitudeSquared() <= RoutePlanning.LaneEndRangeSquared)
            {
                Routes.Add([.. RoutePlanning.CloneWaypoints(route), RoutePlanning.Reversed(leg)]);
            }
        }
    }

    public void GetRoute(TradeLaneRing ring, List<GuideWaypoint> route, bool remove)
    {
        for (int index = 0; index < Routes.Count; index++)
        {
            if (Routes[index][^1].EndRing == ring.Ring)
            {
                route.Clear();
                route.AddRange(RoutePlanning.CloneWaypoints(Routes[index]));
                if (remove)
                {
                    Routes.RemoveAt(index);
                }
                return;
            }
        }
    }

    public void RemoveLane(ObjectId ring)
    {
        int index = Legs.FindIndex(leg => leg.EndRing == ring);
        if (index >= 0)
        {
            Legs.RemoveAt(index);
        }
    }

    public List<List<GuideWaypoint>> Routes = new();
    public List<GuideWaypoint> Legs = new();
    public Vector Start;
    public Vector End;
}
