using System;
using Liberty.Game.Server;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Common.Ai;

public class DockBehavior : Behavior, IRequestCallback
{
    public class Waypoint
    {
        public Vector Position;
        public Matrix3 Orientation;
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

    public override bool AllowSteering()
    {
        if (DockState == DockStep.EntryHardpoint || DockState == DockStep.Approach || DockState == DockStep.Spline || DockState == DockStep.InLane)
        {
            return false;
        }
        return true;
    }

    public readonly MoveIdea Move;
    public readonly FaceIdea Face;
    public readonly SplineMoveIdea Spline;
    public readonly AfterburnerIdea Afterburner;
    public GotoBehavior? Goto;
    public ShipAi.DockDirective Directive = new();
    public DockStep DockState;
    public Watcher<SpaceObject> Target = new();
    public ObjectType DockTargetType;
    private bool TargetsGateOrLane => DockTargetType is ObjectType.JumpGate or ObjectType.TradelaneRing;
    public bool PortFromDirective;
    public float ApproachDistance;
    public float RetryTimer;
    public bool StraightIn;
    public CatmullRomSplineSegment Path = new();
    public SpaceObject? NextRing;
    public Vector DockDirection;
    public bool Docked;
    public bool LeftLane;
    public bool Requested;
    public bool RingDisabled;
    public DockBehavior.Waypoint EntryPoint = new();
    public DockBehavior.Waypoint ApproachPoint = new();
    public Vector DockPosition;
    public float PortRadius;
    public Matrix3 DockOrientation;
    public Vector MountOffset;
    public int DockIndex;
    public TerminalType Terminal;
    public Vector FormationOffset;
    public PaceKeeper Pace = new();
    public float MaxSpeed;

    private SpaceObject RequiredTarget => Target.Get() ?? throw new InvalidOperationException("The dock target is gone.");

    private GotoBehavior RequiredGoto => Goto ?? throw new InvalidOperationException("The dock behavior is not flying to its target.");

    protected override void Destruct()
    {
        Pace.Delete();
        Target.Delete();
        Spline.Delete();
        Face.Delete();
        Move.Delete();
        base.Destruct();
    }

    public DockBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        DockState = DockStep.Inactive;
        DockTargetType = ObjectType.None;
        RingDisabled = false;
        Docked = false;
        Move = new(owner, pilot, manager);
        Move.SetEngineMode(MoveEngine.Main);
        Afterburner = new(owner, pilot, manager);
        Face = new(owner, pilot, manager);
        Spline = new(owner, pilot, manager);
        FormationOffset = default;
        Directed = false;
        Vector mount = default;
        if (Owner.GetHardpoint("hpmount", ref mount) == ObjectResult.Ok)
        {
            ref readonly Matrix3 orientation = ref Pilot.OwnShip.GetOrientation();
            Vector relative = mount - Pilot.OwnShip.GetCenter();
            MountOffset = Matrix3.TransposeMultiply(orientation, relative);
        }
        else
        {
            MountOffset = new Vector(0.0f, 0.0f, 0.0f);
        }
    }

    public override SpaceObject? GetDockTarget()
    {
        return Target.Get();
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        CopyDirective(Directive, (ShipAi.DockDirective)directive);
        DockState = DockStep.Inactive;
        DockTargetType = ObjectType.None;
        Target.Set(Pilot.Surroundings.Find(Directive.Target));
        if (Target.Get() != null)
        {
            if (Pilot.Surroundings.GetDockParent(Target.Get()) is SpaceObject parent)
            {
                Target.Set(parent);
            }
            DockTargetType = TurnHelper.GetObjectType(Target.Get());
            NextRing = Pilot.Surroundings.Find(Directive.DirectionRing);
            PortFromDirective = Directive.UseIndex;
            PortRadius = -1.0f;
            if (PortFromDirective)
            {
                DockIndex = Directive.Index;
                GetDockPoints();
            }
            else
            {
                Terminal = TerminalType.None;
            }
            Pace.Initialize(Pilot, Pilot.Surroundings.Find(Directive.PaceObject), Directive.PaceNearDistance, Directive.PaceFarDistance, Directive.PaceSpeedRatio);
            Finished = false;
            Directed = true;
        }
        else
        {
            Finished = true;
            Directed = false;
        }
        return true;
    }

    public bool GetDirective(ShipAi.DockDirective copy)
    {
        CopyDirective(copy, Directive);
        return Directed;
    }

    public override EvaluateResult Evaluate()
    {
        return Directed ? EvaluateResult.Allowed : EvaluateResult.Refused;
    }

    protected bool CanDockWith(SpaceObject candidate)
    {
        ObjectType type = ObjectType.None;
        candidate.QueryObjectType(ref type);
        if (type.IsDockable)
        {
            if (type is ObjectType.JumpHole or ObjectType.TradelaneRing or ObjectType.JumpGate)
            {
                return true;
            }
            if (type is not (ObjectType.DockingRing or ObjectType.Station))
            {
                return false;
            }
            return candidate.HasDockHardpoints();
        }
        if (type is ObjectType.Moon or ObjectType.Planet)
        {
            BaseId baseId = BaseId.None;
            candidate.GetBase(ref baseId);
            if (baseId != BaseId.None && Pilot.Surroundings.GetDockParent(candidate) != null)
            {
                return true;
            }
        }
        return false;
    }

    public override EvaluateResult EvaluateForPlayer()
    {
        if (Docked)
        {
            return EvaluateResult.Allowed;
        }

        SpaceObject? currentTarget = null;
        Owner.GetTarget(ref currentTarget);
        if (currentTarget != null && CanDockWith(currentTarget))
        {
            if (IsAlive(currentTarget) && currentTarget.GetVelocity().MagnitudeSquared() < TargetSpeedLimitSquared)
            {
                return EvaluateResult.Allowed;
            }
        }
        return EvaluateResult.Refused;
    }

    public override void Activate()
    {
        LeftLane = false;
        Requested = false;
        RingDisabled = false;
        Goto = null;
        base.Activate();
        if (Target.Get() == null)
        {
            SetDockState(DockStep.Failed);
            return;
        }

        DockIndex = -1;
        StraightIn = false;
        SetAvoidance(true);
        if (DockTargetType == ObjectType.TradelaneRing)
        {
            ReadOnlySpaceObject? start = NextRing;
            Owner.GetLaneStart(Target.Get(), ref start, ref ApproachPoint.Position, ref DockDirection);
            NextRing = (SpaceObject?)start;
            ApproachPoint.Orientation = OrientationMatrices.LookYUp(DockDirection);
            Move.SetTargetObject(RequiredTarget.GetId());
        }
        else if (DockTargetType == ObjectType.JumpGate)
        {
            DockIndex = 0;
            GetDockPoints();
        }

        if (Owner.IsPlayer() &&
            !((RequiredTarget.GetPosition() - Owner.GetPosition()).MagnitudeSquared() < PlayerDockRangeSquared))
        {
            Owner.RequestDockCancel(DockCancelReason.TooFar);
            SetDockState(DockStep.Failed);
        }
        else
        {
            SetDockState(DockStep.Goto);
        }
        Move.SetApproach(new Vector(0.0f, 0.0f, 0.0f));
        Move.SetThrustAngle(MathConstants.Pi);
        MaxSpeed = DefaultSpeedLimit;
    }

    protected ObjectId GetTargetId()
    {
        return Target.Get() is SpaceObject target ? target.GetId() : ObjectId.None;
    }

    protected void ReleasePort()
    {
        Terminal = TerminalType.None;
        PortFromDirective = false;
        ObjectId id = GetTargetId();
        Owner.RequestCancel(ShipRequest.Dock, id);
    }

    public override void Deactivate()
    {
        if (DockState != DockStep.Inactive)
        {
            Manager.LockManeuvers(false);
            if (Goto != null)
            {
                Goto.Deactivate();
                Goto.Finish();
                Goto = null;
            }
            if (DockTargetType == ObjectType.TradelaneRing)
            {
                Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                if (Docked && !LeftLane)
                {
                    Owner.RequireCommonObject<Ship>().RequestExitTradelane();
                }
                if (Requested)
                {
                    ObjectId id = GetTargetId();
                    Owner.RequestCancel(ShipRequest.Lane, id);
                }
            }
            else
            {
                Move.SetArrivalStyle(Pilot.OwnShip.IsPlayer() && DockState == DockStep.Goto ? ArrivalStyle.KeepMoving : ArrivalStyle.Brake);
                if (!Finished)
                {
                    ReleasePort();
                }
            }
            Requested = false;
            Docked = false;
            Afterburner.Stop();
            Face.Stop();
            Move.Stop();
            SetAvoidance(true);
            Pilot.Weapons.EnableShield(true);
            base.Deactivate();
            DockState = DockStep.Inactive;
        }
        else if (PortFromDirective)
        {
            ReleasePort();
        }
    }

    public override BehaviorStatus Update()
    {
        if (Finished)
        {
            return Result = BehaviorStatus.Finished;
        }
        if (Target.Get() == null)
        {
            return Result = BehaviorStatus.Failed;
        }

        if (Owner.IsPlayer() && DockTargetType == ObjectType.TradelaneRing)
        {
            if (!IsAlive(RequiredTarget))
            {
                if (!RingDisabled)
                {
                    RingDisabled = true;
                    Owner.RequestDockCancel(DockCancelReason.LaneDisrupted);
                }
            }
            else
            {
                RingDisabled = false;
            }
        }
        if (RequiredTarget.GetVelocity().MagnitudeSquared() > TargetSpeedLimitSquared)
        {
            Face.Stop();
            Move.SetArrivalStyle(ArrivalStyle.Brake);
            Move.Stop();
            return Result = BehaviorStatus.Running;
        }
        Pace.Update(Pilot, RequiredTarget.GetPosition());
        Pace.ReportPaceEvents(Pilot, Manager, RequiredTarget.GetPosition());
        return UpdateDocking();
    }

    protected void SetDockState(DockStep newState)
    {
        if (newState != DockStep.Goto && DockState == DockStep.Goto)
        {
            RequiredGoto.Deactivate();
            RequiredGoto.Finish();
            Goto = null;
            Pilot.Thrust.EngageCruise(false);
            Afterburner.Stop();
        }
        MaxSpeed = DefaultSpeedLimit;
        DockState = newState;

        switch (newState)
        {
            case DockStep.Goto:
                Goto = Manager.Goto;
                DirectApproach(this);
                Goto.Activate();
                Goto.WaitForFacing = false;
                break;

            case DockStep.EntryPoint:
                SetAvoidance(true);
                if (TargetsGateOrLane)
                {
                    Vector fromApproach = Pilot.OwnShip.GetCenter() - ApproachPoint.Position;
                    Vector side = RequiredTarget.GetOrientation().GetI() * TurnHelper.GetRadius(RequiredTarget) * 2.0f / 3.0f;
                    if (Vector.Dot(fromApproach, side) <= 0.0f)
                    {
                        side = -side;
                    }
                    side += RequiredTarget.GetOrientation().GetJ() * GameRandom.NextSingle(-EntryHeightWander, EntryHeightWander);
                    EntryPoint.Position = DockDirection * (EntryDistance - CorridorApproachDistance) + ApproachPoint.Position + side;
                    if (DockTargetType == ObjectType.TradelaneRing)
                    {
                        ApproachDistance = TurnHelper.GetRadius(RequiredTarget) * 0.5f;
                    }
                    else if (DockTargetType == ObjectType.JumpGate)
                    {
                        ApproachDistance = TurnHelper.GetRadius(RequiredTarget) * (1.0f / 3.0f);
                    }
                }
                Move.SetEngineMode(MoveEngine.Main);
                Move.SetArriveDistance(EntryDistance);
                Move.SetTargetPosition(EntryPoint.Position);
                Face.FacePosition(EntryPoint.Position);
                Move.SetArrivalStyle(ArrivalStyle.Brake);
                break;

            case DockStep.AwaitingAnswer:
                Move.SetArrivalStyle(ArrivalStyle.Brake);
                Move.Stop();
                Face.Stop();
                break;

            case DockStep.EntryHardpoint:
                if (TargetsGateOrLane)
                {
                    Face.SetTolerance(MathConstants.Pi / 8.0f);
                    Face.FacePosition(ApproachPoint.Position);
                    Move.SetTargetPosition(ApproachPoint.Position);
                    Move.SetArriveDistance(10.0f);
                    Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                    MaxSpeed = 10.0f;
                }
                else if (DockTargetType != ObjectType.JumpHole)
                {
                    Face.FaceOrientation(EntryPoint.Orientation);
                    Move.SetTargetPosition(EntryPoint.Position);
                    Move.SetArriveDistance(EnterArriveDistance);
                    Move.SetEngineMode(MoveEngine.Nudge);
                    MaxSpeed = DockSpeed;
                    Move.SetApproach(MountOffset);
                }
                break;

            case DockStep.Approach:
                SetAvoidance(false);
                Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                Move.SetApproach(MountOffset);
                if (StraightIn)
                {
                    Face.FacePosition(DockPosition);
                    Move.SetEngineMode(MoveEngine.Main);
                    Move.SetTargetPosition(DockPosition);
                    Move.SetArriveDistance(DockArriveDistance);
                }
                else
                {
                    Face.FaceOrientation(ApproachPoint.Orientation);
                    Move.SetTargetPosition(ApproachPoint.Position);
                    Move.SetArriveDistance(ApproachArriveDistance);
                    Move.SetEngineMode(MoveEngine.Nudge);
                    MaxSpeed = DockSpeed;
                }
                break;

            case DockStep.Spline:
                StartSpline();
                SetAvoidance(false);
                Spline.SetEndArrivalStyle(ArrivalStyle.KeepMoving);
                break;

            case DockStep.Docking:
                SetAvoidance(false);
                Move.SetTargetPosition(DockPosition);
                Move.SetApproach(MountOffset);
                Move.SetArriveDistance((float)(PortRadius * 0.6));
                if (TargetsGateOrLane)
                {
                    Face.FaceDirection(DockDirection);
                    Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                }
                else if (DockTargetType == ObjectType.JumpHole)
                {
                    Move.SetEngineMode(MoveEngine.Main);
                    Move.SetEngineKillOnTurn(false);
                    Move.SetThrustAngle(MathConstants.Pi / 9.0f);
                    Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                    Face.FacePosition(DockPosition);
                }
                else
                {
                    Manager.LockManeuvers(true);
                    Move.SetArrivalStyle(ArrivalStyle.Brake);
                    if (StraightIn)
                    {
                        Face.FacePosition(DockPosition);
                        Move.SetEngineMode(MoveEngine.Main);
                    }
                    else
                    {
                        Face.FaceOrientation(DockOrientation);
                        Move.SetEngineMode(MoveEngine.Nudge);
                        MaxSpeed = DockSpeed;
                        if (DockTargetType != ObjectType.DockingRing)
                        {
                            Pilot.Weapons.EnableShield(false);
                        }
                    }
                }
                break;

            case DockStep.Retry:
                RetryTimer = 0.0f;
                break;

            case DockStep.Failed:
                Finished = true;
                Deactivate();
                Directed = false;
                Manager.SetBehaviorResult(BehaviorType.Dock);
                break;

            case DockStep.Done:
                Finished = true;
                Deactivate();
                Directed = false;
                Manager.SetBehaviorResult(BehaviorType.Dock);
                break;
        }
    }

    protected bool InCorridor()
    {
        float along = Vector.Dot(Pilot.OwnShip.GetCenter() - ApproachPoint.Position, DockDirection);
        if (!(along < 0.0f))
        {
            return false;
        }
        if (along > CorridorApproachDistance)
        {
            return InCylinder(Pilot.OwnShip.GetCenter(), ApproachPoint.Position, -DockDirection, GotoRange, ApproachDistance);
        }
        return true;
    }

    protected bool IsTargetReachable()
    {
        float range = (float)(GotoRange * 1.05);
        switch (DockState)
        {
            case DockStep.Spline:
                if (!Requested && !PortFromDirective)
                {
                    return false;
                }
                return TurnHelper.IsReachable(Pilot.OwnShip, RequiredTarget, range);

            case DockStep.Request:
            case DockStep.EntryHardpoint:
                if (TargetsGateOrLane && !InCorridor())
                {
                    return false;
                }
                return TurnHelper.IsReachable(Pilot.OwnShip, RequiredTarget, range);

            case DockStep.EntryPoint:
                return TurnHelper.IsReachable(Pilot.OwnShip, RequiredTarget, range);
        }
        return true;
    }

    protected void UpdateSpeed()
    {
        float speed = MaxSpeed;
        float distance = DefaultSpeedLimit;
        SpeedLimit limit = new SpeedLimit();
        if (Pilot.Formation.GetSpeedLimit(limit))
        {
            speed = limit.Speed < speed ? limit.Speed : speed;
            distance = limit.TurnSpeed < distance ? limit.TurnSpeed : distance;
        }
        if (Pace.PacedObject.Get() != null)
        {
            float paceSpeed = Pace.GetSpeed(Owner, Pilot, MotionEstimate.ThrustEquipType.Normal, 1.0f);
            speed = paceSpeed < speed ? paceSpeed : speed;
        }
        Move.SetSpeedLimit(speed);
        Face.SetSpeedLimit(distance);
        Spline.SetSpeedLimit(speed);
    }

    protected BehaviorStatus UpdateDocking()
    {
        BehaviorStatus status = BehaviorStatus.Running;
        UpdateSpeed();
        if (DockState == DockStep.Goto)
        {
            RequiredGoto.SetDeltaTime(DeltaTime);
            if (RequiredGoto.Update() == BehaviorStatus.Finished)
            {
                SetDockState(TargetsGateOrLane ? DockStep.EntryPoint : DockStep.Request);
            }
        }
        else if ((DockState == DockStep.Done || IsAlive(RequiredTarget)) && (Pace.PacedObject.Get() == null || Pace.Zone.Near))
        {
            if (!IsTargetReachable())
            {
                Deactivate();
                Activate();
            }
            else
            {
                switch (DockState)
                {
                    case DockStep.EntryPoint:
                    {
                        if (NextRing == null && !Owner.IsPlayer() && DockTargetType == ObjectType.TradelaneRing)
                        {
                            SetDockState(DockStep.Done);
                            break;
                        }
                        bool ready = TargetsGateOrLane && InCorridor();
                        if (!ready)
                        {
                            Face.Update(DeltaTime);
                            ready = Move.Update(DeltaTime) == IdeaStatus.Done;
                        }
                        if (ready)
                        {
                            SetDockState(DockTargetType is ObjectType.JumpHole or ObjectType.JumpGate or ObjectType.TradelaneRing ? DockStep.Request : DockStep.EntryHardpoint);
                        }
                        break;
                    }

                    case DockStep.Request:
                    {
                        ShipRequest requestType = ShipRequest.Dock;
                        ObjectId ringId = ObjectId.None;
                        if (DockTargetType == ObjectType.TradelaneRing)
                        {
                            DockPosition = ApproachPoint.Position;
                            ringId = (NextRing ?? throw new InvalidOperationException("The trade lane has no next ring.")).GetId();
                            requestType = ShipRequest.Lane;
                        }
                        if (!PortFromDirective)
                        {
                            SetDockState(DockStep.AwaitingAnswer);
                            Requested = true;
                            Owner.RequestEvent(requestType, RequiredTarget.GetId(), ringId, false, this);
                            break;
                        }
                        SetDockState(DockStep.EntryHardpoint);
                        break;
                    }

                    case DockStep.EntryHardpoint:
                    {
                        if (DockTargetType != ObjectType.JumpHole)
                        {
                            IdeaStatus moved = Move.Update(DeltaTime);
                            IdeaStatus faced = Face.Update(DeltaTime);
                            if (TargetsGateOrLane && faced == IdeaStatus.Done)
                            {
                                SetDockState(DockStep.Spline);
                                break;
                            }
                            if (moved == IdeaStatus.Done)
                            {
                                SetDockState(StraightIn ? DockStep.Docking : DockStep.Approach);
                            }
                            break;
                        }
                        SetDockState(DockStep.Docking);
                        break;
                    }

                    case DockStep.Spline:
                        if (Spline.Update(DeltaTime) == IdeaStatus.Done)
                        {
                            Spline.Stop();
                            SetDockState(DockStep.Docking);
                            break;
                        }
                        if (Spline.GetRemainingTurnAngle() >= MathConstants.Pi / 16.0f)
                        {
                            StartSpline();
                        }
                        break;

                    case DockStep.Approach:
                        Face.Update(DeltaTime);
                        if (Move.Update(DeltaTime) == IdeaStatus.Done)
                        {
                            SetDockState(DockStep.Docking);
                        }
                        status = BehaviorStatus.Committed;
                        break;

                    case DockStep.InLane:
                        status = BehaviorStatus.Committed;
                        break;

                    case DockStep.Docking:
                    {
                        status = BehaviorStatus.Committed;
                        Face.Update(DeltaTime);
                        IdeaStatus moved = Move.Update(DeltaTime);
                        if (DockTargetType == ObjectType.TradelaneRing)
                        {
                            if (moved != IdeaStatus.Done && !TurnHelper.IsClear(DockDirection * -25.0f + DockPosition, Owner, 0))
                            {
                                break;
                            }
                            Move.Stop();
                            Face.Stop();
                            Owner.SetTarget(null, SubObjectIds.None, ClientId.Local);
                            if (Owner.GoTradelane(Target.Get(), NextRing, false) == ObjectResult.Ok)
                            {
                                Manager.NotifyFollowers(Owner, FollowerOrder.Regroup, 0.0f);
                                Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                                SetDockState(DockStep.InLane);
                                Docked = true;
                                Requested = true;
                            }
                            else
                            {
                                SetDockState(DockStep.Failed);
                            }
                            break;
                        }
                        if (moved != IdeaStatus.Done)
                        {
                            break;
                        }
                        if (Terminal == TerminalType.MoorSmall || Terminal == TerminalType.MoorMedium || Terminal == TerminalType.MoorLarge)
                        {
                            Move.Stop();
                            Face.Stop();
                            Owner.SetTarget(null, SubObjectIds.None, ClientId.Local);
                            SetDockState(DockStep.Done);
                        }
                        else
                        {
                            SetDockState(DockStep.Retry);
                        }
                        break;
                    }

                    case DockStep.Retry:
                    {
                        RetryTimer += DeltaTime;
                        float delay = !GameMode.IsSinglePlayer() && Owner.IsPlayer() ? 10.0f : 3.0f;
                        if (delay < RetryTimer)
                        {
                            Deactivate();
                            Activate();
                        }
                        break;
                    }

                    case DockStep.Done:
                    case DockStep.Failed:
                        status = BehaviorStatus.Finished;
                        break;
                }
            }
        }
        else
        {
            Move.SetArrivalStyle(ArrivalStyle.Brake);
            Move.Stop();
            Face.Stop();
            status = BehaviorStatus.Running;
        }
        return Result = status;
    }

    public void SetFormationOffset(in Vector offset)
    {
        FormationOffset = offset;
    }

    protected void GetDockPoints()
    {
        if (DockIndex < -1 || Target.Get() == null)
        {
            return;
        }

        Transform dockHardpoint = Transform.Identity, approachHardpoint = Transform.Identity, enterHardpoint = Transform.Identity;
        RequiredTarget.GetDockHardpoints(DockIndex, ref Terminal, ref dockHardpoint, ref approachHardpoint, ref enterHardpoint, ref PortRadius);
        DockPosition = dockHardpoint.Translation;
        DockOrientation = dockHardpoint.Orientation;
        ApproachPoint.Position = approachHardpoint.Translation;
        ApproachPoint.Orientation = approachHardpoint.Orientation;
        EntryPoint.Position = enterHardpoint.Translation;
        EntryPoint.Orientation = enterHardpoint.Orientation;
        StraightIn = false;
        if (DockTargetType is not (ObjectType.Capital or ObjectType.Station))
        {
            Vector inbound = ApproachPoint.Position - EntryPoint.Position;
            Vector outbound = DockPosition - ApproachPoint.Position;
            Vector outboundDirection = TurnHelper.Normalized(outbound);
            Vector inboundDirection = TurnHelper.Normalized(inbound);
            if ((float)global::System.Math.Acos(TurnHelper.ClampedDot(inboundDirection, outboundDirection)) < MathConstants.Pi / 32.0f)
            {
                Vector back = -(DockOrientation.GetK() + ApproachPoint.Orientation.GetK() + EntryPoint.Orientation.GetK());
                if (TurnHelper.ClampedDot(outbound, back) > 0.9999f)
                {
                    StraightIn = true;
                }
            }
        }
        if (DockTargetType == ObjectType.JumpGate)
        {
            DockDirection = TurnHelper.Normalized(DockPosition - ApproachPoint.Position);
        }
    }

    public virtual bool DockResponse(ShipRequest type, DockHostResponse result, int port)
    {
        bool keep = false;
        if (type == ShipRequest.Dock)
        {
            if (result != DockHostResponse.DockInUse)
            {
                DockIndex = port;
                if (Target.Get() != null && port != -1)
                {
                    GetDockPoints();
                    SetDockState(DockTargetType is ObjectType.JumpHole or ObjectType.JumpGate ? DockStep.EntryHardpoint : DockStep.EntryPoint);
                }
                else
                {
                    SetDockState(DockStep.Failed);
                    Requested = false;
                }
            }
            else
            {
                keep = true;
            }
        }
        else if (type == ShipRequest.Lane)
        {
            if (result == DockHostResponse.ProceedDock)
            {
                if (port != -1)
                {
                    PortRadius = 16.0f;
                    SetDockState(DockStep.EntryHardpoint);
                }
                else
                {
                    SetDockState(DockStep.Failed);
                    Requested = false;
                }
            }
            else if (result == DockHostResponse.AccessDenied)
            {
                SetDockState(DockStep.Failed);
                Requested = false;
            }
        }
        return keep;
    }

    public override void Notify(BehaviorEvent @event)
    {
        if (@event is TradelaneEvent laneEvent)
        {
            if (!laneEvent.Enter && Owner.GetId() == laneEvent.Ship && Target.Get() is SpaceObject target && target.GetId() == laneEvent.EntryRing)
            {
                LeftLane = true;
                SetDockState(DockStep.Done);
            }
        }
        else if (@event is ObjectGoneEvent gone && gone.Ship == Pilot.OwnShip.GetId())
        {
            SetDockState(DockStep.Done);
        }
    }

    public override void UpdateDirection(in Vector direction)
    {
        if (Goto != null)
        {
            if (direction.MagnitudeSquared() == 0.0f)
            {
                DirectApproach(this);
            }
            else
            {
                Goto.UpdateDirection(direction);
            }
        }
    }

    public override void UpdateThrottle(float throttle)
    {
        if (Goto != null)
        {
            Goto.UpdateThrottle(throttle);
        }
    }

    public override void UpdateCruise(bool cruise)
    {
        if (Goto != null)
        {
            Goto.UpdateCruise(cruise);
        }
    }

    public override void UpdateAfterburner(bool engage)
    {
        if (Goto != null)
        {
            base.UpdateAfterburner(engage);
        }
    }

    public override void UpdateSlideStrafeBurst(StrafeDirection direction)
    {
        if (Goto != null)
        {
            base.UpdateSlideStrafeBurst(direction);
        }
    }

    protected void StartSpline()
    {
        Vector offset = new Vector(0.0f, 0.0f, 0.0f);
        if (Pilot.Formation.GetLeader() == null)
        {
            Owner.GetFormationOffset(ref offset);
            offset = Pilot.OwnShip.GetOrientation() * offset;
        }
        Path.Points[1] = Pilot.OwnShip.GetCenter() + offset;
        Path.Points[2] = ApproachPoint.Position + FormationOffset + offset;
        float startTangent = (Path.Points[2] - Path.Points[1]).Magnitude() * SplineTangentIn;
        float endTangent = (Path.Points[2] - Path.Points[1]).Magnitude() * SplineTangentOut;
        Path.Points[0] = -Pilot.OwnShip.GetHeading() * startTangent + Path.Points[1] + offset;
        Path.Points[3] = DockDirection * endTangent + Path.Points[2] + offset;
        Spline.Start(Path);
    }

    internal const float DefaultSpeedLimit = 1000.0f;

    internal const float EntryDistance = 64.0f;

    internal const float TargetSpeedLimitSquared = 0.3f;

    internal const float CorridorApproachDistance = 200.0f;

    internal const float PlayerDockRangeSquared = 100000000.0f;

    internal const float EntryHeightWander = 128.0f;

    internal const float SplineTangentIn = 0.5f;

    internal const float SplineTangentOut = 2.5f;

    internal const float GotoRange = 1000.0f;

    internal const float DockSpeed = 18.0f;

    internal const float EnterArriveDistance = 10.0f;

    internal const float ApproachArriveDistance = 15.0f;

    internal const float DockArriveDistance = 25.0f;

    internal static bool IsAlive(SpaceObject gameObject)
    {
        float hitPoints = 1.0f;
        gameObject.GetStatus(ref hitPoints);
        return hitPoints > 0.0f;
    }

    internal static bool InCylinder(in Vector point, in Vector origin, in Vector axis, float length, float radius)
    {
        Vector relative = point - origin;
        float along = Vector.Dot(axis, relative);
        return length >= along && (relative - axis * along).MagnitudeSquared() <= radius * radius;
    }

    internal static void DirectApproach(DockBehavior dock)
    {
        ShipAi.GotoDirective gotoDirective = new ShipAi.GotoDirective();
        gotoDirective.Range = DockBehavior.GotoRange;
        gotoDirective.KeepMoving = true;
        gotoDirective.PaceObject = dock.Pace.GetObjectId();
        gotoDirective.PaceNearDistance = dock.Pace.GetNearDistance(false);
        gotoDirective.PaceFarDistance = dock.Pace.GetFarDistance(false);
        if (dock.TargetsGateOrLane)
        {
            gotoDirective.GotoType = GotoType.Position;
            gotoDirective.Position = dock.ApproachPoint.Position;
        }
        else
        {
            gotoDirective.GotoType = GotoType.Object;
            gotoDirective.Target = dock.RequiredTarget.GetId();
        }
        dock.RequiredGoto.SetDirective(gotoDirective);
    }
}
