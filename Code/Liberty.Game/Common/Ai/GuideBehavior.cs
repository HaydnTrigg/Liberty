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
    public GotoBehavior? Goto;
    public FollowBehavior? Follow;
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

    public GuideBehavior() : base()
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

    public override void ObjectDestroyed(uint id)
    {
        if (GuidedShip.Get() != null && GuidedShip.Get().GetId() == id)
        {
            GuidedShip.Set(null);
        }
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        return base.Initialize(ship, manager, pilotState);
    }

    public override void Activate()
    {
        base.Activate();
        Goto = (GotoBehavior?)Manager.Behaviors[2];
        Follow = (FollowBehavior?)Manager.Behaviors[17];
        Goto.SetDirective(GotoDirective);
        Goto.Activate();
        Follow.SetDirective(FollowDirective);
        Follow.KeepThrottle = true;
        Follow.Match.SetKeepThrottle(true);
        Follow.Move.SetArrivalStyle(2);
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
        if (Goto != null)
        {
            Goto.Deactivate();
            Goto.Finish();
        }
        if (Follow != null)
        {
            Follow.Deactivate();
            Follow.Finish();
        }
        base.Deactivate();
    }

    public override int Evaluate()
    {
        if (!Directed)
        {
            return 2;
        }
        if (GuidedShip.Get() == null)
        {
            Manager.SetBehaviorResult(14);
            return 2;
        }
        return TurnHelper.IsReachable(Pilot.OwnShip, GuidedShip.Get(), ReachRange) ? 1 : 0;
    }

    public override int Update()
    {
        if (GuidedShip.Get() == null)
        {
            Directed = false;
            return Result = 3;
        }
        if (Owner == null)
        {
            return Result = 3;
        }

        if (GotoDirective.GotoType == 0 && GoalObject.Get() == null)
        {
            Directed = false;
            Manager.SetBehaviorResult(14);
            return Result = 2;
        }
        if (GotoDirective.GotoType == 0)
        {
            Goal = TurnHelper.GetCenter(GoalObject.Get());
        }
        else if (GotoDirective.GotoType == 1)
        {
            Goal = GotoDirective.Position;
        }
        ArriveRange = GotoDirective.Range;

        uint ownShipId = Pilot.OwnShip.GetId();
        uint guidedShipId = GuidedShip.Get().GetId();
        Vector guidedCenter = TurnHelper.GetCenter(GuidedShip.Get());
        float distance = TurnHelper.GetDistance(Pilot.OwnShip, GuidedShip.Get());
        float clearance = TurnHelper.GetClearance(Pilot.OwnShip, Goal);
        float goalDistance = TurnHelper.GetDistance(guidedCenter, Goal);
        int gotoStatus = 0;
        bool progressChecked = false;
        bool guidedShipFollowsMe = false;
        bool guidedShipNearerGoal = goalDistance < clearance;

        if (GuidedShip.Get().GetBehaviorId() == BehaviorTypes.Formation)
        {
            SpaceObject? leader = null;
            GuidedShip.Get().GetFormationLeader(ref leader);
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
                global::System.Math.Acos(TurnHelper.ClampedDot(-GuidedShip.Get().GetOrientation().GetK(), TurnHelper.Normalized(Goal - guidedCenter))));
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
                        Manager.LeadObjectEvent(guidedShipId, 8, distance, Goal);
                    }
                    FollowingGuidedShip = false;
                }
                else if (ClosingDistance > MaxClosing)
                {
                    if (HeadingAngle > MaxAngle)
                    {
                        if (!guidedShipNearerGoal)
                        {
                            Manager.LeadObjectEvent(guidedShipId, 6, distance, Goal);
                        }
                        FollowingGuidedShip = false;
                    }
                    else
                    {
                        Manager.LeadObjectEvent(guidedShipId, 5, distance, Goal);
                    }
                }
                else if (distance < FollowRange)
                {
                    if (!guidedShipNearerGoal)
                    {
                        Manager.LeadObjectEvent(guidedShipId, 7, distance, Goal);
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
                Goto.SetDirective(GotoDirective);
                Goto.Activate();
            }
        }
        else
        {
            if (progressChecked)
            {
                if (guidedShipFollowsMe)
                {
                    Manager.LeadObjectEvent(guidedShipId, 4, distance, Goal);
                }
                else if (ClosingDistance < MinClosing && !guidedShipNearerGoal)
                {
                    Manager.LeadObjectEvent(guidedShipId, 3, distance, Goal);
                }
                else if (ClosingDistance > MaxClosing)
                {
                    if (distance < MinRange)
                    {
                        if (HeadingAngle <= MaxAngle)
                        {
                            Manager.LeadObjectEvent(guidedShipId, 1, distance, Goal);
                            FollowingGuidedShip = true;
                        }
                    }
                    else if (guidedShipNearerGoal)
                    {
                        Manager.LeadObjectEvent(guidedShipId, 4, distance, Goal);
                    }
                }
                else if (distance >= MinRange && !guidedShipNearerGoal)
                {
                    Manager.LeadObjectEvent(guidedShipId, 2, distance, Goal);
                    FollowingGuidedShip = true;
                }
            }
            if (!FollowingGuidedShip)
            {
                Goto.SetDeltaTime(DeltaTime);
                gotoStatus = Goto.Update();
            }
            else
            {
                Goto.Deactivate();
                Follow.SetDirective(FollowDirective);
                Follow.Activate();
            }
        }

        if (gotoStatus == 2 || TurnHelper.GetClearance(Pilot.OwnShip, Goal) <= ArriveRange)
        {
            if (TurnHelper.GetDistance(Pilot.OwnShip, GuidedShip.Get()) <= GotoDirective.PaceNearDistance)
            {
                Directed = false;
                Manager.SetBehaviorResult(14);
                return Result = 2;
            }
        }
        return Result = 1;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        bool accepted = true;
        ShipAi.GuideDirective guide = (ShipAi.GuideDirective)directive;
        Goto = (GotoBehavior?)Manager.Behaviors[2];
        Follow = (FollowBehavior?)Manager.Behaviors[17];
        CopyDirective(GotoDirective, guide.Goto);
        CopyDirective(FollowDirective, guide.Follow);
        GoalObject.Set(Pilot.Surroundings.Find(GotoDirective.Target));
        CheckPeriod = guide.Period;
        MaxAngle = guide.MaxAngle;
        MaxClosing = guide.MaxClosing;
        MinClosing = guide.MinClosing;
        if (guide.Goto.PaceObject != 0)
        {
            GuidedShip.Set(Pilot.Surroundings.Find(guide.Goto.PaceObject));
            if (GuidedShip.Get() != null)
            {
                MinRange = guide.Goto.PaceNearDistance;
                float offset = guide.Follow.Offset.Magnitude();
                FollowRange = offset > 0.0f ? offset + 100.0f : guide.Follow.Distance;
                if (!Goto.SetDirective(GotoDirective))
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
