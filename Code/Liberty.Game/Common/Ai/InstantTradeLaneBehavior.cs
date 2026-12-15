using System;
using Liberty.Game.Server;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Common.Ai;

public class InstantTradeLaneBehavior : Behavior, IRequestCallback
{
    public void CancelRequest()
    {
        if (Granted)
        {
            ObjectId id = RequiredRing.GetId();
            Owner.RequestCancel(ShipRequest.Lane, id);
            Granted = false;
        }
    }

    public LaneStep LaneState;
    public SpaceObject? Ring;
    public SpaceObject? NextRing;
    public bool InLane;
    public bool Granted;

    public InstantTradeLaneBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        Granted = false;
        InLane = false;
        Ring = null;
        NextRing = null;
    }

    private SpaceObject RequiredRing => Ring ?? throw new InvalidOperationException("The behavior has no lane ring.");

    public override EvaluateResult Evaluate()
    {
        EvaluateResult status = EvaluateResult.Refused;
        if (InLane)
        {
            status = EvaluateResult.Allowed;
        }
        if (Ring != null)
        {
            ObjectType type = ObjectType.None;
            Ring.QueryObjectType(ref type);
            if (type == ObjectType.TradelaneRing)
            {
                status = EvaluateResult.Allowed;
            }
        }
        return status;
    }

    public override void Activate()
    {
        SetAvoidance(false);
        LaneState = LaneStep.Start;
        base.Activate();
        Pilot.Thrust.EngageCruise(false);
    }

    public override void Deactivate()
    {
        Granted = false;
        Finished = true;
        if (InLane)
        {
            InLane = false;
            Owner.RequireCommonObject<Ship>().RequestExitTradelane();
        }
        base.Deactivate();
        Ring = null;
        SetAvoidance(false);
    }

    public override BehaviorStatus Update()
    {
        if (Finished)
        {
            return Result = BehaviorStatus.Finished;
        }
        BehaviorStatus result = BehaviorStatus.Running;
        switch (LaneState)
        {
            case LaneStep.Start:
                if (NextRing == null)
                {
                    ReadOnlySpaceObject? start = null;
                    Vector lanePosition = default, laneDirection = default;
                    if (Owner.GetLaneStart(Ring, ref start, ref lanePosition, ref laneDirection) != ObjectResult.Ok)
                    {
                        return Result = BehaviorStatus.Failed;
                    }
                    NextRing = (SpaceObject?)start;
                }
                LaneState = LaneStep.Enter;
                Granted = true;
                break;

            case LaneStep.Enter:
                if (Owner.GoTradelane(Ring, NextRing, true) == ObjectResult.Ok)
                {
                    Manager.NotifyFollowers(Owner, FollowerOrder.Regroup, 0.0f);
                    result = BehaviorStatus.Committed;
                    InLane = true;
                    LaneState = LaneStep.InLane;
                }
                else
                {
                    LaneState = LaneStep.Failed;
                }
                break;

            case LaneStep.Failed:
                Finished = true;
                Deactivate();
                Manager.SetBehaviorResult(BehaviorType.InstantTradeLane);
                result = BehaviorStatus.Finished;
                break;

            case LaneStep.Left:
                Finished = true;
                Deactivate();
                Manager.SetBehaviorResult(BehaviorType.InstantTradeLane);
                result = BehaviorStatus.Finished;
                break;
        }
        return Result = result;
    }

    public override bool SetDirective(ShipAi.Operation directive)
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

    public virtual bool DockResponse(ShipRequest type, DockHostResponse response, int port)
    {
        if (port != -1)
        {
            Granted = true;
            LaneState = LaneStep.Enter;
            return false;
        }
        LaneState = LaneStep.Failed;
        CancelRequest();
        if (InLane)
        {
            InLane = false;
            LaneState = LaneStep.Failed;
        }
        return false;
    }

    public override void Notify(BehaviorEvent @event)
    {
        if (@event is TradelaneEvent laneEvent)
        {
            if (!laneEvent.Enter && Owner.GetId() == laneEvent.Ship)
            {
                LaneState = LaneStep.Left;
                if (Ring != null)
                {
                    ObjectId id = Ring.GetId();
                    Owner.RequestCancel(ShipRequest.Lane, id);
                }
            }
        }
    }
}
