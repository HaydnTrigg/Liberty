using System;

namespace Liberty.Game.Common.Ai;

public class GuideBehavior : Behavior
{
    public Watcher<SpaceObject> GuidedShip = new();
    public float ReachRange;
    public bool Lead;
    public float MinRange;
    public float FollowRange;
    public Vector Goal;
    public float ArriveRange;
    public float ClosingDistance;
    public float HeadingAngle;
    public FollowBehavior Follow => (FollowBehavior)Manager[BehaviorType.Follow];
    public ShipAi.GotoDirective GotoDirective = new();
    public ShipAi.FollowDirective FollowDirective = new();
    public Watcher<SpaceObject> GoalObject = new();
    public float CheckPeriod;
    public float CheckTimer;
    public float LastGoalDistance;
    public float MinClosing;
    public float MaxClosing;
    public float MaxAngle;
    public bool FollowingGuidedShip;

    protected override void Destruct()
    {
        GoalObject.Delete();
        GuidedShip.Delete();
        base.Destruct();
    }

    public GuideBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        MaxAngle = MathConstants.Pi / 8.0f;
        MinClosing = -10.0f;
        MaxClosing = 10.0f;
        GoalObject.Set(null);
        CheckTimer = 0.0f;
        FollowRange = 0.0f;
        ReachRange = 0.0f;
        CheckPeriod = 10.0f;
        Lead = true;
    }

    public override void ObjectDestroyed(ObjectId id)
    {
        if (GuidedShip.Get() is SpaceObject guided && guided.GetId() == id)
        {
            GuidedShip.Set(null);
        }
    }

    public override void Activate()
    {
        base.Activate();
        Manager.Goto.SetDirective(GotoDirective);
        Manager.Goto.Activate();
        Follow.SetDirective(FollowDirective);
        Follow.KeepThrottle = true;
        Follow.Match.SetKeepThrottle(true);
        Follow.Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
        Follow.Activate();
        Goal = GotoDirective.Position;
        ArriveRange = GotoDirective.Range;
        CheckTimer = 0.0f;
        Vector targetToGoal = TurnHelper.GetCenter(GuidedShip.Get()) - Goal;
        FollowingGuidedShip = Lead;
        ClosingDistance = 0.0f;
        HeadingAngle = 0.0f;
        LastGoalDistance = targetToGoal.Magnitude();
    }

    public override void Deactivate()
    {
        Manager.Goto.Deactivate();
        Manager.Goto.Finish();
        Follow.Deactivate();
        Follow.Finish();
        base.Deactivate();
    }

    public override EvaluateResult Evaluate()
    {
        if (!Directed)
        {
            return EvaluateResult.Refused;
        }
        if (GuidedShip.Get() is not { } guided)
        {
            Manager.SetBehaviorResult(BehaviorType.Guide);
            return EvaluateResult.Refused;
        }
        return TurnHelper.IsReachable(Pilot.OwnShip, guided, ReachRange) ? EvaluateResult.Allowed : EvaluateResult.Required;
    }

    public override BehaviorStatus Update()
    {
        if (GuidedShip.Get() is not { } guided)
        {
            Directed = false;
            return Result = BehaviorStatus.Failed;
        }
        if (GotoDirective.GotoType == GotoType.Object && GoalObject.Get() == null)
        {
            Directed = false;
            Manager.SetBehaviorResult(BehaviorType.Guide);
            return Result = BehaviorStatus.Finished;
        }
        if (GotoDirective.GotoType == GotoType.Object)
        {
            Goal = TurnHelper.GetCenter(GoalObject.Get());
        }
        else if (GotoDirective.GotoType == GotoType.Position)
        {
            Goal = GotoDirective.Position;
        }
        ArriveRange = GotoDirective.Range;

        ObjectId ownShipId = Pilot.OwnShip.GetId();
        ObjectId guidedShipId = guided.GetId();
        Vector guidedCenter = TurnHelper.GetCenter(guided);
        float distance = TurnHelper.GetDistance(Pilot.OwnShip, guided);
        float clearance = TurnHelper.GetClearance(Pilot.OwnShip, Goal);
        float goalDistance = TurnHelper.GetDistance(guidedCenter, Goal);
        BehaviorStatus gotoStatus = BehaviorStatus.Committed;
        bool progressChecked = false;
        bool guidedShipFollowsMe = false;
        bool guidedShipNearerGoal = goalDistance < clearance;

        if (guided.GetBehaviorId() == BehaviorType.Formation)
        {
            SpaceObject? leader = null;
            guided.GetFormationLeader(ref leader);
            if (leader != null && leader.GetId() == ownShipId)
            {
                FollowingGuidedShip = false;
                guidedShipFollowsMe = true;
            }
        }
        if (Pilot.Formation.IsFollower(guidedShipId))
        {
            FollowingGuidedShip = false;
        }

        if (CheckTimer > CheckPeriod)
        {
            CheckTimer = 0.0f;
            ClosingDistance = LastGoalDistance - goalDistance;
            HeadingAngle = (float)(
                global::System.Math.Acos(TurnHelper.ClampedDot(-guided.GetOrientation().GetK(), TurnHelper.Normalized(Goal - guidedCenter))));
            LastGoalDistance = goalDistance;
            progressChecked = true;
        }
        else
        {
            CheckTimer += DeltaTime;
        }

        if (FollowingGuidedShip)
        {
            if (progressChecked)
            {
                if (ClosingDistance < MinClosing)
                {
                    if (!guidedShipNearerGoal)
                    {
                        Manager.LeadObjectEvent(guidedShipId, ShipAi.IContentCallback.LeadProgressType.FollowEndStopped, distance, Goal);
                    }
                    FollowingGuidedShip = false;
                }
                else if (ClosingDistance > MaxClosing)
                {
                    if (HeadingAngle > MaxAngle)
                    {
                        if (!guidedShipNearerGoal)
                        {
                            Manager.LeadObjectEvent(guidedShipId, ShipAi.IContentCallback.LeadProgressType.FollowEndOffCourse, distance, Goal);
                        }
                        FollowingGuidedShip = false;
                    }
                    else
                    {
                        Manager.LeadObjectEvent(guidedShipId, ShipAi.IContentCallback.LeadProgressType.FollowOnCourse, distance, Goal);
                    }
                }
                else if (distance < FollowRange)
                {
                    if (!guidedShipNearerGoal)
                    {
                        Manager.LeadObjectEvent(guidedShipId, ShipAi.IContentCallback.LeadProgressType.FollowEndClose, distance, Goal);
                    }
                    FollowingGuidedShip = false;
                }
            }
            if (FollowingGuidedShip)
            {
                Follow.SetDeltaTime(DeltaTime);
                Follow.Update();
            }
            else
            {
                Follow.Deactivate();
                Manager.Goto.SetDirective(GotoDirective);
                Manager.Goto.Activate();
            }
        }
        else
        {
            if (progressChecked)
            {
                if (guidedShipFollowsMe)
                {
                    Manager.LeadObjectEvent(guidedShipId, ShipAi.IContentCallback.LeadProgressType.KeepingUp, distance, Goal);
                }
                else if (ClosingDistance < MinClosing && !guidedShipNearerGoal)
                {
                    Manager.LeadObjectEvent(guidedShipId, ShipAi.IContentCallback.LeadProgressType.NotClosing, distance, Goal);
                }
                else if (ClosingDistance > MaxClosing)
                {
                    if (distance < MinRange)
                    {
                        if (HeadingAngle <= MaxAngle)
                        {
                            Manager.LeadObjectEvent(guidedShipId, ShipAi.IContentCallback.LeadProgressType.FollowStartNear, distance, Goal);
                            FollowingGuidedShip = true;
                        }
                    }
                    else if (guidedShipNearerGoal)
                    {
                        Manager.LeadObjectEvent(guidedShipId, ShipAi.IContentCallback.LeadProgressType.KeepingUp, distance, Goal);
                    }
                }
                else if (distance >= MinRange && !guidedShipNearerGoal)
                {
                    Manager.LeadObjectEvent(guidedShipId, ShipAi.IContentCallback.LeadProgressType.FollowStartFar, distance, Goal);
                    FollowingGuidedShip = true;
                }
            }
            if (!FollowingGuidedShip)
            {
                Manager.Goto.SetDeltaTime(DeltaTime);
                gotoStatus = Manager.Goto.Update();
            }
            else
            {
                Manager.Goto.Deactivate();
                Follow.SetDirective(FollowDirective);
                Follow.Activate();
            }
        }

        if (gotoStatus == BehaviorStatus.Finished || TurnHelper.GetClearance(Pilot.OwnShip, Goal) <= ArriveRange)
        {
            if (TurnHelper.GetDistance(Pilot.OwnShip, guided) <= GotoDirective.PaceNearDistance)
            {
                Directed = false;
                Manager.SetBehaviorResult(BehaviorType.Guide);
                return Result = BehaviorStatus.Finished;
            }
        }
        return Result = BehaviorStatus.Running;
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        bool accepted = true;
        ShipAi.GuideDirective guide = (ShipAi.GuideDirective)directive;
        CopyDirective(GotoDirective, guide.Goto);
        CopyDirective(FollowDirective, guide.Follow);
        GoalObject.Set(Pilot.Surroundings.Find(GotoDirective.Target));
        CheckPeriod = guide.Period;
        MaxAngle = guide.MaxAngle;
        MaxClosing = guide.MaxClosing;
        MinClosing = guide.MinClosing;
        if (guide.Goto.PaceObject != ObjectId.None)
        {
            GuidedShip.Set(Pilot.Surroundings.Find(guide.Goto.PaceObject));
            if (GuidedShip.Get() != null)
            {
                MinRange = guide.Goto.PaceNearDistance;
                float offset = guide.Follow.Offset.Magnitude();
                FollowRange = offset > 0.0f ? offset + 100.0f : guide.Follow.Distance;
                if (!Manager.Goto.SetDirective(GotoDirective))
                {
                    accepted = false;
                }
                if (!Follow.SetDirective(FollowDirective))
                {
                    accepted = false;
                }
            }
            else
            {
                accepted = false;
            }
        }
        ReachRange = guide.Range;
        Lead = guide.Lead;
        Directed = accepted;
        return accepted;
    }
}
