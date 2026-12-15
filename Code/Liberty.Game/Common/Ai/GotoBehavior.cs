using System;

namespace Liberty.Game.Common.Ai;

public class GotoBehavior : Behavior
{
    public override bool AllowSteering()
    {
        return true;
    }

    public override void ObjectDestroyed(ObjectId id)
    {
        if (Target.Get() is SpaceObject target && target.GetId() == id)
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

    public readonly MoveIdea Move;
    public readonly FaceIdea Face;
    public readonly SplineMoveIdea Spline;
    public Vector TurnInput;
    public float PlayerThrottle;
    public bool PlayerCruise;
    public bool EngineEngaged;
    public bool Turning;
    public bool BrakeReverse;
    public GotoType GotoMode;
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

    public GotoBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        EngineEngaged = true;
        Turning = false;
        TurnInput = new Vector(0.0f, 0.0f, 0.0f);
        PlayerCruise = false;
        PlayerThrottle = 0.0f;
        BrakeReverse = false;
        GotoMode = GotoType.None;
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
        Move = new(owner, pilot, manager);
        Face = new(owner, pilot, manager);
        Spline = new(owner, pilot, manager);
    }

    public override void Activate()
    {
        base.Activate();
        ObjectResult error = Owner.IsCruiseActive(ref CruiseEngaged);
        Move.SetEngineMode(CruiseEngaged && error == ObjectResult.Ok ? MoveEngine.Cruise : MoveEngine.Main);
        FirstUpdate = true;
        WaitForFacing = true;
        Move.SetThrustAngle(MathConstants.Pi);
        PlayerThrottle = DirectiveThrottle;
        Turning = false;
        BrakeReverse = false;
        SetAvoidance(true);
        if (Pilot.OwnShip.IsPlayer())
        {
            UpdateCruise(true);
        }
    }

    public override void Deactivate()
    {
        Face.Stop();
        if (Pilot.OwnShip.IsPlayer() && GotoMode == GotoType.Object)
        {
            Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
        }
        Move.Stop();
        Pilot.Thrust.SetStrafeDirection(StrafeDirection.None);
        base.Deactivate();
    }

    public override EvaluateResult Evaluate()
    {
        if (!Directed)
        {
            return EvaluateResult.Refused;
        }
        return EvaluateResult.Allowed;
    }

    public override EvaluateResult EvaluateForPlayer()
    {
        SpaceObject? currentTarget = null;
        Owner.GetTarget(ref currentTarget);
        if (currentTarget == null)
        {
            return EvaluateResult.Allowed;
        }

        bool usingLane = false;
        Owner.IsUsingTradelane(ref usingLane);
        if (usingLane)
        {
            return EvaluateResult.Refused;
        }
        currentTarget.IsUsingTradelane(ref usingLane);
        if (usingLane)
        {
            return EvaluateResult.Refused;
        }

        ObjectType type = ObjectType.None;
        if (currentTarget.QueryObjectType(ref type) == ObjectResult.Ok && type.IsShip)
        {
            BehaviorType behavior = currentTarget.GetBehaviorId();
            if (behavior == BehaviorType.Guide || behavior == BehaviorType.Follow || behavior == BehaviorType.Launch)
            {
                return EvaluateResult.Refused;
            }
        }
        if (type == ObjectType.Loot)
        {
            return EvaluateResult.Allowed;
        }
        if (currentTarget.GetVelocity().MagnitudeSquared() > TargetSpeedLimitSquared)
        {
            return EvaluateResult.Refused;
        }
        return EvaluateResult.Allowed;
    }

    public override BehaviorStatus Update()
    {
        if (Finished)
        {
            return Result = BehaviorStatus.Finished;
        }
        if (!Directed)
        {
            return Result = BehaviorStatus.Failed;
        }

        bool cruising = false;
        BehaviorStatus status = BehaviorStatus.Failed;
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
            case GotoType.Object:
                if (Target.Get() is not { } target)
                {
                    if (Pilot.OwnShip.IsPlayer())
                    {
                        Owner.RequestDockCancel(DockCancelReason.TargetLost);
                    }
                    CruiseEngaged = false;
                    Finished = true;
                    Deactivate();
                    Directed = false;
                    Manager.SetBehaviorResult(BehaviorType.Goto);
                    return Result = BehaviorStatus.Failed;
                }
                if (Pilot.OwnShip.IsPlayer() && target.GetVelocity().MagnitudeSquared() > TargetSpeedLimitSquared)
                {
                    Owner.RequestDockCancel(DockCancelReason.TargetTooFast);
                    CruiseEngaged = false;
                    Finished = true;
                    Deactivate();
                    Directed = false;
                    Manager.SetBehaviorResult(BehaviorType.Goto);
                    return Result = BehaviorStatus.Failed;
                }
                Destination = TurnHelper.GetCenter(target);
                distance = TurnHelper.GetDistance(Pilot.OwnShip, target);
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
                        Manager.SetBehaviorResult(BehaviorType.Goto);
                        return Result = BehaviorStatus.Finished;
                    }
                }
                else
                {
                    Move.SetTarget(target);
                    Face.FaceObject(target);
                }
                break;

            case GotoType.Position:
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
                    Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                    Move.SetDirection(heading);
                    KeepMoving = true;
                    if (distance < ArriveDistance)
                    {
                        CruiseEngaged = false;
                        Finished = true;
                        Deactivate();
                        Directed = false;
                        Manager.SetBehaviorResult(BehaviorType.Goto);
                        return Result = BehaviorStatus.Finished;
                    }
                }
                else
                {
                    Face.FacePosition(TargetPosition);
                    Move.SetTargetPosition(TargetPosition);
                }
                Destination = TargetPosition;
                break;

            case GotoType.None:
                status = BehaviorStatus.Failed;
                break;
        }

        Pace.Update(Pilot, Destination);
        Pace.ReportPaceEvents(Pilot, Manager, Destination);

        if (GotoMode == GotoType.Position || GotoMode == GotoType.Object)
        {
            Move.SetArrivalStyle(KeepMoving ? ArrivalStyle.KeepMoving : ArrivalStyle.Brake);
            if (FirstUpdate)
            {
                FarTarget = distance > CruiseDistance;
                FirstUpdate = false;
            }

            bool useCruise = Pilot.OwnShip.IsPlayer() ? PlayerCruise && FarTarget : FarTarget;
            if (useCruise)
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
            Pace.PacedObject.Get()?.IsCruiseActive(ref paceCruise);
            if (!ForceCruise && Pace.PacedObject.Get() != null && !paceCruise && !Pilot.Formation.IsFollower(Pace.GetObjectId()))
            {
                useCruise = false;
            }

            if (useCruise != CruiseEngaged)
            {
                if (useCruise)
                {
                    Move.SetEngineMode(MoveEngine.Cruise);
                    CruiseEngaged = true;
                }
                else
                {
                    Move.SetArriveDistance(ArriveDistance);
                    Move.SetEngineMode(MoveEngine.Main);
                    CruiseEngaged = false;
                }
            }

            if (Pace.PacedObject.Get() != null)
            {
                float speed = Pace.GetSpeed(Owner, Pilot, CruiseEngaged ? MotionEstimate.ThrustEquipType.Cruise : MotionEstimate.ThrustEquipType.Normal, DirectiveThrottle);
                if (CruiseEngaged && paceCruise)
                {
                    if (TurnHelper.GetSpeed(Owner, throttle, MotionEstimate.ThrustEquipType.Cruise) > speed)
                    {
                        throttle = TurnHelper.GetProjectedThrottle(Owner, speed, MotionEstimate.ThrustEquipType.Cruise);
                    }
                }
                else if (TurnHelper.GetSpeed(Owner, throttle, MotionEstimate.ThrustEquipType.Normal) > speed)
                {
                    throttle = TurnHelper.GetProjectedThrottle(Owner, speed, MotionEstimate.ThrustEquipType.Normal);
                }
            }

            IdeaStatus faceResult = Face.Update(DeltaTime);
            IdeaStatus moveResult = IdeaStatus.Running;
            if (Pilot.OwnShip.IsPlayer())
            {
                if (BrakeReverse)
                {
                    Pilot.Thrust.SetThrottle(-1.0f, ThrottleType.Engine);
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
                case IdeaStatus.Running:
                    status = BehaviorStatus.Running;
                    break;

                case IdeaStatus.Done:
                {
                    bool faceDone = faceResult == IdeaStatus.Done || !WaitForFacing;
                    if (Owner.IsPlayer() && !useCruise && !faceDone)
                    {
                        status = BehaviorStatus.Running;
                    }
                    else if (Pace.PacedObject.Get() != null && !Pace.Zone.Near && !KeepMoving)
                    {
                        status = BehaviorStatus.Running;
                    }
                    else
                    {
                        status = BehaviorStatus.Finished;
                    }
                    break;
                }

                case IdeaStatus.Blocked:
                case IdeaStatus.Failed:
                    status = BehaviorStatus.Failed;
                    break;
            }
        }
        else if (GotoMode == GotoType.Spline)
        {
            Destination = Path.Points[2];
            Spline.SetThrottle(throttle);
            if (Pace.PacedObject.Get() != null)
            {
                float speed = Pace.GetSpeed(Owner, Pilot, MotionEstimate.ThrustEquipType.Normal, DirectiveThrottle);
                if (TurnHelper.GetSpeed(Owner, throttle, MotionEstimate.ThrustEquipType.Normal) > speed)
                {
                    Spline.SetSpeedLimit(speed);
                }
            }

            switch (Spline.Update(DeltaTime))
            {
                case IdeaStatus.Running:
                    status = BehaviorStatus.Running;
                    break;

                case IdeaStatus.Done:
                    status = Pace.PacedObject.Get() != null && !Pace.Zone.Near && !KeepMoving ? BehaviorStatus.Running : BehaviorStatus.Finished;
                    break;

                default:
                    status = BehaviorStatus.Failed;
                    break;
            }
        }

        if (status == BehaviorStatus.Finished || status == BehaviorStatus.Failed)
        {
            CruiseEngaged = false;
            Finished = true;
            Deactivate();
            Directed = false;
            Manager.SetBehaviorResult(BehaviorType.Goto);
        }
        return Result = status;
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        ShipAi.GotoDirective gotoDirective = (ShipAi.GotoDirective)directive;

        CopyDirective(Directive, gotoDirective);
        Finished = false;
        GotoMode = gotoDirective.GotoType;
        switch (GotoMode)
        {
            case GotoType.Object:
                Target.Set(Pilot.Surroundings.Find(gotoDirective.Target));
                Move.SetArriveDistance(ArriveDistance);
                Move.SetTarget(Target.Get());
                Face.FaceObject(Target.Get());
                break;

            case GotoType.Position:
                TargetPosition = gotoDirective.Position;
                Move.SetTargetPosition(TargetPosition);
                Face.FacePosition(TargetPosition);
                break;

            case GotoType.Spline:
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
            DirectiveThrottle = TurnHelper.GetProjectedThrottle(Owner, gotoDirective.Thrust, MotionEstimate.ThrustEquipType.Normal);
        }
        KeepMoving = gotoDirective.KeepMoving;
        Move.SetArrivalStyle(KeepMoving ? ArrivalStyle.KeepMoving : ArrivalStyle.Brake);
        Spline.SetEndArrivalStyle(KeepMoving ? ArrivalStyle.KeepMoving : ArrivalStyle.Brake);
        SetAvoidance(!gotoDirective.NoAvoidance);
        ForceCruise = gotoDirective.ForceCruise;
        NoCruise = gotoDirective.NoCruise;

        SpaceObject? escort = null;
        float farDistance = 0.0f;
        float nearDistance = 0.0f;
        float ratio = 0.0f;
        if (gotoDirective.PaceObject != ObjectId.None)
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
        if (GotoMode == GotoType.Position || (GotoMode == GotoType.Object && direction.MagnitudeSquared() > 0.0f))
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
