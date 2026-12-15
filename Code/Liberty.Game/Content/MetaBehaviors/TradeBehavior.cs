using System.Collections.Generic;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class TradeBehavior : RouteBehavior
{
    protected override void Destruct()
    {
        Task.Delete();
        base.Destruct();
    }

    public override void Reset()
    {
        State = TradeState.Approaching;
    }

    public override void DirectiveEvent()
    {
        Apply();
    }

    public override void SetOwner(NpcShip? owner)
    {
        this.Owner = owner;
        Task.SetOwner(owner);
    }

    public virtual GoodId GetGood()
    {
        return Good;
    }

    public virtual GoodId GetWantedGood()
    {
        return WantedGood;
    }

    public TradeState State;
    public BehaviorTask Task;
    public GoodId Good;
    public GoodId WantedGood;

    public new TradeBehavior Clone()
    {
        return new TradeBehavior(this);
    }

    protected TradeBehavior(TradeBehavior other) : base(other)
    {
        State = other.State;
        Good = other.Good;
        WantedGood = other.WantedGood;
        Task = other.Task.CloneTask();
    }

    public TradeBehavior(MetaBehaviorParameters parameters) : base(parameters)
    {
        State = TradeState.Approaching;
        Good = parameters.Good;
        WantedGood = parameters.WantedGood;

        float radius = 0;
        Vector center = default;
        SpaceObjects.GetRadius(Destination, ref radius, ref center);
        Task = new ApproachTask(parameters.Owner, center, radius + RouteBehavior.ApproachMargin);
    }

    public override MetaBehavior? CloneBehavior()
    {
        return Clone();
    }

    public override void Apply()
    {
        bool done = false;

        while (!done)
        {
            switch (State)
            {
                case TradeState.Approaching:
                {
                    DirectiveList steps = new();
                    if (Task.Update(steps) == BehaviorTaskStatus.Done)
                    {
                        State = TradeState.Dock;
                    }
                    else
                    {
                        RequiredOwner.SetDirectives(steps, ShipAi.DirectivePriority.HoldFire);
                        done = true;
                    }
                    steps.Clear();
                    break;
                }

                case TradeState.Dock:
                    Dock();
                    State = TradeState.Docking;
                    done = true;
                    break;

                case TradeState.Docking:
                {
                    ObjectId target = ObjectId.None;
                    uint index = 0;
                    if (!DockRequests.FindDockReservation(RequiredOwner.GetId(), ref target, ref index))
                    {
                        ReverseRoute();
                        State = TradeState.Approaching;
                    }
                    else
                    {
                        Wait();
                        State = TradeState.Launch;
                        done = true;
                    }
                    break;
                }

                case TradeState.Launch:
                    Launch();
                    ReverseRoute();
                    State = TradeState.Approaching;
                    done = true;
                    break;
            }
        }
    }

    public override bool GetDestination(ref FleeDestinationType kind, ref Vector position, ref ObjectId objectId, ref float radius)
    {
        List<GuideWaypoint> waypoints = new();
        Vector from = RequiredOwner.GetPosition();
        Vector destination = default;
        Matrix3 orientation = default;

        SpaceObjects.GetLocation(Destination, ref destination, ref orientation);
        RoutePlanning.PlanWaypoints(RequiredOwner.RequiredSystem, from, destination, waypoints, 1500.0f);

        if (waypoints.Count == 0 || waypoints[0].Kind == GuideWaypointKind.StraightFlight)
        {
            kind = FleeDestinationType.Dock;
            objectId = Destination;
            return true;
        }

        GuideWaypoint waypoint = waypoints[0];
        Vector ring = default;
        Matrix3 ringOrientation = default;
        SpaceObjects.GetLocation(waypoint.StartRing, ref ring, ref ringOrientation);

        if ((ring - from).MagnitudeSquared() > RouteBehavior.MaxTradeDistanceSquared)
        {
            Vector offset = ring - from;
            offset.Normalize();
            position = offset * RouteBehavior.MaxTradeDistance + from;
            kind = FleeDestinationType.Position;
            radius = 500.0f;
        }
        else
        {
            kind = FleeDestinationType.Dock;
            objectId = waypoint.StartRing;
        }
        return true;
    }

    public override void ReverseRoute()
    {
        (Good, WantedGood) = (WantedGood, Good);
        base.ReverseRoute();

        ApproachTask approach = (ApproachTask)Task;
        Vector position = default;
        Matrix3 orientation = default;
        float radius = 0;
        Vector center = default;

        SpaceObjects.GetLocation(Destination, ref position, ref orientation);
        SpaceObjects.GetRadius(Destination, ref radius, ref center);
        approach.Radius = radius + RouteBehavior.ApproachMargin;
        approach.Position = position;
        approach.State = ApproachState.Start;
    }
}
