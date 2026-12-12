namespace Liberty.Game.Common.Ai;

public class InstantTradeLaneBehavior : Behavior, IRequestCallback
{
    public void CancelRequest()
    {
        if (Granted)
        {
            uint id = Ring.GetId();
            Owner.RequestCancel(2, id, 0);
            Granted = false;
        }
    }

    public int LaneState;
    public SpaceObject? Ring;
    public SpaceObject? NextRing;
    public bool InLane;
    public bool Granted;

    public InstantTradeLaneBehavior() : base()
    {
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Granted = false;
            InLane = false;
            Ring = null;
            NextRing = null;
        }
        return initialized;
    }

    public override int Evaluate()
    {
        int status = 2;
        if (Owner != null)
        {
            if (InLane)
            {
                status = 1;
            }
            if (Ring != null)
            {
                ObjectType type = ObjectType.None;
                Ring.QueryObjectType(ref type);
                if ((type & ObjectType.TradelaneRing) != 0)
                {
                    status = 1;
                }
            }
        }
        return status;
    }

    public override void Activate()
    {
        if (Owner != null)
        {
            SetAvoidance(false, 3);
            LaneState = 0;
            base.Activate();
            Pilot.Thrust.EngageCruise(false);
        }
    }

    public override void Deactivate()
    {
        if (Owner != null)
        {
            Granted = false;
            Finished = true;
            if (InLane)
            {
                InLane = false;
                Ship.Cast(Owner.GetCommonObject()).RequestExitTradelane();
            }
            base.Deactivate();
            Ring = null;
            SetAvoidance(false, 3);
        }
    }

    public override int Update()
    {
        if (Finished)
        {
            return Result = 2;
        }
        if (Owner == null)
        {
            return Result = 3;
        }

        int result = 1;
        switch (LaneState)
        {
            case 0:
                if (NextRing == null)
                {
                    ReadOnlySpaceObject? start = null;
                    Vector lanePosition = default, laneDirection = default;
                    if (Owner.GetLaneStart(Ring, ref start, ref lanePosition, ref laneDirection) != 0)
                    {
                        return Result = 3;
                    }
                    NextRing = (SpaceObject?)start;
                }
                LaneState = 3;
                Granted = true;
                break;

            case 3:
                if (Owner.GoTradelane(Ring, NextRing, true) == 0)
                {
                    Manager.NotifyFollowers(Owner, 0, 0.0f);
                    result = 0;
                    InLane = true;
                    LaneState = 4;
                }
                else
                {
                    LaneState = 6;
                }
                break;

            case 6:
                Finished = true;
                Deactivate();
                Manager.SetBehaviorResult(9);
                result = 2;
                break;

            case 5:
                Finished = true;
                Deactivate();
                Manager.SetBehaviorResult(9);
                result = 2;
                break;
        }
        return Result = result;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        ShipAi.InstantTradelaneDirective lane = (ShipAi.InstantTradelaneDirective)directive;
        Finished = false;
        Ring = Pilot.Surroundings.Find(lane.Target);
        NextRing = Pilot.Surroundings.Find(lane.NextRing);
        if (Ring != null)
        {
            Directed = true;
            return true;
        }
        Directed = false;
        return false;
    }

    public virtual bool Response(uint type, uint response, uint port)
    {
        if (port != unchecked((uint)-1))
        {
            Granted = true;
            LaneState = 3;
            return false;
        }
        LaneState = 6;
        CancelRequest();
        if (InLane)
        {
            InLane = false;
            LaneState = 6;
        }
        return false;
    }

    public override void Notify(BehaviorEvent @event)
    {
        if (@event.Type == 4)
        {
            TradelaneEvent laneEvent = (TradelaneEvent)@event.Data;
            if (!laneEvent.Enter && Owner.GetId() == laneEvent.Ship)
            {
                LaneState = 5;
                if (Ring != null)
                {
                    uint id = Ring.GetId();
                    Owner.RequestCancel(2, id, 0);
                }
            }
        }
    }
}
