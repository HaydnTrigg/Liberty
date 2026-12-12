namespace Liberty.Game.Common.Ai;

public class GotoBehavior : Behavior
{
    public override bool AllowSteering()
    {
        return true;
    }

    public override void ObjectDestroyed(uint id)
    {
        if (Target.Get() != null && Target.Get().GetId() == id)
        {
            Target.Set(null);
        }
        if (Pace.PacedObject.Get() is SpaceObject paceObject)
        {
            if (paceObject.GetId() == id)
            {
                Pace.PacedObject.Set(null);
            }
        }
    }

    public MoveIdea Move = new();
    public FaceIdea Face = new();
    public SplineMoveIdea Spline = new();
    public Vector TurnInput;
    public float PlayerThrottle;
    public bool PlayerCruise;
    public bool EngineEngaged;
    public bool Turning;
    public bool BrakeReverse;
    public int GotoMode;
    public Vector Destination;
    public Vector TargetPosition;
    public Watcher<SpaceObject> Target = new();
    public CatmullRomSplineSegment Path = new();
    public float ArriveDistance;
    public float DirectiveThrottle;
    public bool FarTarget;
    public bool FirstUpdate;
    public bool KeepMoving;
    public bool CruiseEngaged;
    public bool ForceCruise;
    public bool NoCruise;
    public bool WaitForFacing;
    public PaceKeeper Pace = new();
    public ShipAi.GotoDirective Directive = new();

    protected override void Destruct()
    {
        Pace.Delete();
        Target.Delete();
        Spline.Delete();
        Face.Delete();
        Move.Delete();
        base.Destruct();
    }

    public GotoBehavior() : base()
    {
        EngineEngaged = true;
        Turning = false;
        TurnInput = new Vector(0.0f, 0.0f, 0.0f);
        PlayerCruise = false;
        PlayerThrottle = 0.0f;
        BrakeReverse = false;
        GotoMode = 3;
        TargetPosition = new Vector(0.0f, 0.0f, 0.0f);
        Target.Set(null);
        KeepMoving = false;
        CruiseEngaged = false;
        ForceCruise = false;
        NoCruise = false;
        ArriveDistance = 200.0f;
        DirectiveThrottle = 1.0f;
        FirstUpdate = true;
        WaitForFacing = true;
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool succeeded = base.Initialize(ship, manager, pilotState);
        if (succeeded)
        {
            Move.Initialize(Owner, Pilot, manager);
            Face.Initialize(Owner, Pilot, manager);
            Spline.Initialize(Owner, Pilot, manager);
        }
        return succeeded;
    }

    public override void Activate()
    {
        base.Activate();
        int error = Owner.IsCruiseActive(ref CruiseEngaged);
        Move.SetEngineMode(CruiseEngaged && error == 0 ? 2 : 0);
        FirstUpdate = true;
        WaitForFacing = true;
        Move.SetThrustAngle(MathConstants.Pi);
        PlayerThrottle = DirectiveThrottle;
        Turning = false;
        BrakeReverse = false;
        SetAvoidance(true, 3);
        if (Pilot.OwnShip.IsPlayer())
        {
            UpdateCruise(true);
        }
    }

    public override void Deactivate()
    {
        Face.Stop();
        if (Pilot.OwnShip.IsPlayer() && GotoMode == 0)
        {
            Move.SetArrivalStyle(2);
        }
        Move.Stop();
        Pilot.Thrust.SetStrafeDirection((StrafeDirection)0);
        base.Deactivate();
    }

    public override int Evaluate()
    {
        if (!Directed)
        {
            return 2;
        }
        return 1;
    }

    public override int EvaluateForPlayer()
    {
        SpaceObject? currentTarget = null;
        Owner.GetTarget(ref currentTarget);
        if (currentTarget == null)
        {
            return 1;
        }

        bool usingLane = false;
        Owner.IsUsingTradelane(ref usingLane);
        if (usingLane)
        {
            return 2;
        }
        currentTarget.IsUsingTradelane(ref usingLane);
        if (usingLane)
        {
            return 2;
        }

        ObjectType type = ObjectType.None;
        if (currentTarget.QueryObjectType(ref type) == 0 && (type & ObjectType.Ships) != 0)
        {
            int behavior = currentTarget.GetBehaviorId();
            if (behavior == BehaviorTypes.Guide || behavior == BehaviorTypes.Follow || behavior == BehaviorTypes.Launch)
            {
                return 2;
            }
        }
        if ((type & ObjectType.Loot) != 0)
        {
            return 1;
        }
        if (currentTarget.GetVelocity().MagnitudeSquared() > TargetSpeedLimitSquared)
        {
            return 2;
        }
        return 1;
    }

    public override int Update()
    {
        if (Finished)
        {
            return Result = 2;
        }
        if (Owner == null || !Directed)
        {
            return Result = 3;
        }

        bool cruising = false;
        int status = 3;
        Owner.IsCruiseActive(ref cruising);
        Destination = Pilot.OwnShip.GetCenter();
        float throttle = DirectiveThrottle;
        float distance = 0.0f;
        if (Pilot.OwnShip.IsPlayer())
        {
            throttle = PlayerCruise && !NoCruise ? 1.0f : PlayerThrottle;
        }

        switch (GotoMode)
        {
            case 0:
                if (Target.Get() == null)
                {
                    if (Pilot.OwnShip.IsPlayer())
                    {
                        Owner.RequestDockCancel(3);
                    }
                    CruiseEngaged = false;
                    Finished = true;
                    Deactivate();
                    Directed = false;
                    Manager.SetBehaviorResult(2);
                    return Result = 3;
                }
                if (Pilot.OwnShip.IsPlayer() && Target.Get().GetVelocity().MagnitudeSquared() > TargetSpeedLimitSquared)
                {
                    Owner.RequestDockCancel(2);
                    CruiseEngaged = false;
                    Finished = true;
                    Deactivate();
                    Directed = false;
                    Manager.SetBehaviorResult(2);
                    return Result = 3;
                }
                Destination = TurnHelper.GetCenter(Target.Get());
                distance = TurnHelper.GetDistance(Pilot.OwnShip, Target.Get());
                if (Turning)
                {
                    Vector heading = -Pilot.OwnShip.GetOrientation().GetK();

                    Face.Turn(TurnInput);
                    Move.SetDirection(heading);
                    if (distance < ArriveDistance)
                    {
                        CruiseEngaged = false;
                        Finished = true;
                        Deactivate();
                        Directed = false;
                        Manager.SetBehaviorResult(2);
                        return Result = 2;
                    }
                }
                else
                {
                    Move.SetTarget(Target.Get());
                    Face.FaceObject(Target.Get());
                }
                break;

            case 1:
                distance = TurnHelper.GetClearance(Pilot.OwnShip, TargetPosition);
                if (Turning)
                {
                    Vector heading = -Pilot.OwnShip.GetOrientation().GetK();
                    Vector ahead = heading * CruiseDistance + Pilot.OwnShip.GetCenter();

                    if (TurnInput.MagnitudeSquared() > 0.0f)
                    {
                        Face.Turn(TurnInput);
                    }
                    else
                    {
                        Face.FacePosition(ahead);
                    }
                    Move.SetArrivalStyle(2);
                    Move.SetDirection(heading);
                    KeepMoving = true;
                    if (distance < ArriveDistance)
                    {
                        CruiseEngaged = false;
                        Finished = true;
                        Deactivate();
                        Directed = false;
                        Manager.SetBehaviorResult(2);
                        return Result = 2;
                    }
                }
                else
                {
                    Face.FacePosition(TargetPosition);
                    Move.SetTargetPosition(TargetPosition);
                }
                Destination = TargetPosition;
                break;

            case 3:
                status = 3;
                break;
        }

        Pace.Update(Pilot, Destination);
        Pace.ReportPaceEvents(Pilot, Manager, Destination);

        if (GotoMode == 1 || GotoMode == 0)
        {
            Move.SetArrivalStyle(KeepMoving ? 2 : 0);
            if (FirstUpdate)
            {
                FarTarget = distance > CruiseDistance;
                FirstUpdate = false;
            }

            bool useCruise = Pilot.OwnShip.IsPlayer() ? PlayerCruise && FarTarget : FarTarget;
            if (useCruise && Manager.PathfindManager != null)
            {
                useCruise = Manager.PathfindManager.IsClear();
            }
            if (ForceCruise)
            {
                useCruise = true;
            }
            if (NoCruise)
            {
                useCruise = false;
            }

            SpeedLimit limit = new SpeedLimit();
            if (Pilot.Formation.GetSpeedLimit(limit))
            {
                Move.SetThrustAngle(MathConstants.Pi);
                if (limit.Throttle < throttle)
                {
                    throttle = limit.Throttle;
                }
                Move.SetThrottle(throttle);
                Face.SetSpeedLimit(limit.TurnSpeed);
                if (!limit.FollowersInPlace)
                {
                    useCruise = false;
                }
            }
            else
            {
                Face.SetThrottle(1.0f);
            }

            bool paceCruise = false;
            if (Pace.PacedObject.Get() != null)
            {
                Pace.PacedObject.Get().IsCruiseActive(ref paceCruise);
            }
            if (!ForceCruise && Pace.PacedObject.Get() != null && !paceCruise && !Pilot.Formation.IsFollower(Pace.GetObjectId()))
            {
                useCruise = false;
            }

            if (useCruise != CruiseEngaged)
            {
                if (useCruise)
                {
                    Move.SetEngineMode(2);
                    CruiseEngaged = true;
                }
                else
                {
                    Move.SetArriveDistance(ArriveDistance);
                    Move.SetEngineMode(0);
                    CruiseEngaged = false;
                }
            }

            if (Pace.PacedObject.Get() != null)
            {
                float speed = Pace.GetSpeed(Owner, Pilot, CruiseEngaged ? 4 : 1, DirectiveThrottle);
                if (CruiseEngaged && paceCruise)
                {
                    if (TurnHelper.GetSpeed(Owner, throttle, 4) > speed)
                    {
                        throttle = TurnHelper.GetProjectedThrottle(Owner, speed, 4);
                    }
                }
                else if (TurnHelper.GetSpeed(Owner, throttle, 1) > speed)
                {
                    throttle = TurnHelper.GetProjectedThrottle(Owner, speed, 1);
                }
            }

            int faceResult = Face.Update(DeltaTime);
            int moveResult = 0;
            if (Pilot.OwnShip.IsPlayer())
            {
                if (BrakeReverse)
                {
                    Pilot.Thrust.SetThrottle(-1.0f, ThrustManager.EngineThrottle);
                }
                else if (EngineEngaged)
                {
                    Move.SetThrottle(throttle);
                    moveResult = Move.Update(DeltaTime);
                }
                else
                {
                    Pilot.Thrust.SetEngine(false);
                }
            }
            else
            {
                Move.SetThrottle(throttle);
                moveResult = Move.Update(DeltaTime);
            }

            switch (moveResult)
            {
                case 0:
                    status = 1;
                    break;

                case 1:
                {
                    bool faceDone = faceResult == 1 || !WaitForFacing;
                    if (Owner.IsPlayer() && !useCruise && !faceDone)
                    {
                        status = 1;
                    }
                    else if (Pace.PacedObject.Get() != null && (Pace.Zone & 2) == 0 && !KeepMoving)
                    {
                        status = 1;
                    }
                    else
                    {
                        status = 2;
                    }
                    break;
                }

                case 2:
                case 3:
                    status = 3;
                    break;
            }
        }
        else if (GotoMode == 2)
        {
            Destination = Path.Points[2];
            Spline.SetThrottle(throttle);
            if (Pace.PacedObject.Get() != null)
            {
                float speed = Pace.GetSpeed(Owner, Pilot, 1, DirectiveThrottle);
                if (TurnHelper.GetSpeed(Owner, throttle, 1) > speed)
                {
                    Spline.SetSpeedLimit(speed);
                }
            }

            switch (Spline.Update(DeltaTime))
            {
                case 0:
                    status = 1;
                    break;

                case 1:
                    status = Pace.PacedObject.Get() != null && (Pace.Zone & 2) == 0 && !KeepMoving ? 1 : 2;
                    break;

                default:
                    status = 3;
                    break;
            }
        }

        if (status == 2 || status == 3)
        {
            CruiseEngaged = false;
            Finished = true;
            Deactivate();
            Directed = false;
            Manager.SetBehaviorResult(2);
        }
        return Result = status;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        ShipAi.GotoDirective gotoDirective = (ShipAi.GotoDirective)directive;

        CopyDirective(Directive, gotoDirective);
        Finished = false;
        GotoMode = gotoDirective.GotoType;
        switch (GotoMode)
        {
            case 0:
                Target.Set(Pilot.Surroundings.Find(gotoDirective.Target));
                Move.SetArriveDistance(ArriveDistance);
                Move.SetTarget(Target.Get());
                Face.FaceObject(Target.Get());
                break;

            case 1:
                TargetPosition = gotoDirective.Position;
                Move.SetTargetPosition(TargetPosition);
                Face.FacePosition(TargetPosition);
                break;

            case 2:
                Path.Points[0] = gotoDirective.Spline.Points[2];
                Path.Points[1] = gotoDirective.Spline.Points[0];
                Path.Points[2] = gotoDirective.Spline.Points[1];
                Path.Points[3] = gotoDirective.Spline.Points[3];
                Spline.Start(Path);
                Spline.SetCruiseEngine(gotoDirective.ForceCruise);
                Destination = Path.Points[2];
                break;

            default:
                Directed = false;
                return false;
        }

        ArriveDistance = gotoDirective.Range;
        Move.SetArriveDistance(gotoDirective.Range);
        if (gotoDirective.Thrust <= 0.00001)
        {
            DirectiveThrottle = 1.0f;
        }
        else
        {
            DirectiveThrottle = TurnHelper.GetProjectedThrottle(Owner, gotoDirective.Thrust, 1);
        }
        KeepMoving = gotoDirective.KeepMoving;
        Move.SetArrivalStyle(KeepMoving ? 2 : 0);
        Spline.SetEndArrivalStyle(KeepMoving ? 2 : 0);
        SetAvoidance(!gotoDirective.NoAvoidance, 3);
        ForceCruise = gotoDirective.ForceCruise;
        NoCruise = gotoDirective.NoCruise;

        SpaceObject? escort = null;
        float farDistance = 0.0f;
        float nearDistance = 0.0f;
        float ratio = 0.0f;
        if (gotoDirective.PaceObject != 0)
        {
            escort = Pilot.Surroundings.Find(gotoDirective.PaceObject);
            nearDistance = gotoDirective.PaceNearDistance;
            farDistance = gotoDirective.PaceFarDistance;
            ratio = gotoDirective.PaceSpeedRatio;
        }
        Pace.Initialize(Pilot, escort, nearDistance, farDistance, ratio);
        Directed = true;
        Turning = false;
        return true;
    }

    public bool GetDirective(ShipAi.GotoDirective copy)
    {
        CopyDirective(copy, Directive);
        return Directed;
    }

    public override void UpdateDirection(in Vector direction)
    {
        if (GotoMode == 1 || (GotoMode == 0 && direction.MagnitudeSquared() > 0.0f))
        {
            Turning = true;
            TurnHelper.GetInputTurnThrottle(Manager, direction, ref TurnInput);
            TurnInput.Z = -direction.Z;
        }
        else
        {
            Turning = false;
        }
    }

    public override void UpdateThrottle(float throttle)
    {
        PlayerThrottle = throttle;
        EngineEngaged = true;
    }

    public override void UpdateCruise(bool cruise)
    {
        if (cruise)
        {
            PlayerThrottle = DirectiveThrottle;
        }
        else
        {
            if (PlayerCruise)
            {
                PlayerThrottle = DirectiveThrottle;
            }
            Pilot.Thrust.EngageCruise(false);
        }
        PlayerCruise = cruise;
        EngineEngaged = true;
    }

    public override void UpdateBrakeReverse(bool brake)
    {
        BrakeReverse = brake;
    }

    internal const float TargetSpeedLimitSquared = 25.0f;

    internal const float CruiseDistance = 1750.0f;
}
