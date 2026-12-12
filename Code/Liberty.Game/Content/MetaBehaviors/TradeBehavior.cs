using System.Collections.Generic;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class TradeBehavior : RouteBehavior
{
    protected override void Destruct()
    {
        Task?.Delete();
        base.Destruct();
    }

    public override void Reset()
    {
        State = 0;
    }

    public override void DirectiveEvent()
    {
        Apply();
    }

    public override void SetOwner(NpcShip? owner)
    {
        this.Owner = owner;
        Task!.SetOwner(owner);
    }

    public virtual uint GetGood()
    {
        return Good;
    }

    public override int GetWaypointsLeft()
    {
        return (int)Good;
    }

    public virtual uint GetWantedGood()
    {
        return WantedGood;
    }

    public int State;
    public BehaviorTask? Task;
    public uint Good;
    public uint WantedGood;

    public new TradeBehavior Clone()
    {
        return new TradeBehavior(this);
    }

    protected TradeBehavior(TradeBehavior other) : base(other)
    {
        State = other.State;
        Good = other.Good;
        WantedGood = other.WantedGood;
        Task = other.Task != null ? other.Task.CloneTask() : null;
    }

    public TradeBehavior(MetaBehaviorParameters? parameters) : base(parameters)
    {
        State = 0;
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
                case 0:
                {
                    DirectiveList steps = new();
                    if (Task.Update(steps) == 3)
                    {
                        State = 1;
                    }
                    else
                    {
                        Owner.SetDirectives(steps, (ShipAi.DirectivePriority)0);
                        done = true;
                    }
                    steps.Clear();
                    break;
                }

                case 1:
                    Dock();
                    State = 2;
                    done = true;
                    break;

                case 2:
                {
                    uint target = 0;
                    uint index = 0;
                    if (!DockRequests.FindDockReservation(Owner.GetId(), ref target, ref index))
                    {
                        ReverseRoute();
                        State = 0;
                    }
                    else
                    {
                        Wait();
                        State = 3;
                        done = true;
                    }
                    break;
                }

                case 3:
                    Launch();
                    ReverseRoute();
                    State = 0;
                    done = true;
                    break;
            }
        }
    }

    public override bool GetDestination(ref int kind, ref Vector position, ref uint objectId, ref float radius)
    {
        List<GuideWaypoint> waypoints = new();
        Vector from = Owner.GetPosition();
        Vector destination = default;
        Matrix3 orientation = default;

        SpaceObjects.GetLocation(Destination, ref destination, ref orientation);
        RoutePlanning.PlanWaypoints(Owner.GetSystem(), from, destination, waypoints, 1500.0f);

        if (waypoints.Count == 0 || waypoints[0].Kind == 1)
        {
            kind = 2;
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
            kind = 3;
            radius = 500.0f;
        }
        else
        {
            kind = 2;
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
        approach.State = 0;
    }
}
