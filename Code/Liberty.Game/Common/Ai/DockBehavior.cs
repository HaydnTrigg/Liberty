namespace Liberty.Game.Common.Ai;

public class DockBehavior : Behavior, IRequestCallback
{
    public class Waypoint
    {
        public Vector Position;
        public Matrix3 Orientation;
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

    public override bool AllowSteering()
    {
        if (DockState == 6 || DockState == 7 || DockState == 8 || DockState == 10)
        {
            return false;
        }
        return true;
    }

    public MoveIdea Move = new();
    public FaceIdea Face = new();
    public SplineMoveIdea Spline = new();
    public AfterburnerIdea Afterburner = new();
    public GotoBehavior? Goto;
    public ShipAi.DockDirective Directive = new();
    public int DockState;
    public Watcher<SpaceObject> Target = new();
    public ObjectType DockFlags;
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

    protected override void Destruct()
    {
        Pace.Delete();
        Target.Delete();
        Spline.Delete();
        Face.Delete();
        Move.Delete();
        base.Destruct();
    }

    public DockBehavior() : base()
    {
        DockState = 0;
        DockFlags = 0;
        RingDisabled = false;
    }

    public override SpaceObject? GetDockTarget()
    {
        return Target.Get();
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool succeeded = base.Initialize(ship, manager, pilotState);
        if (succeeded)
        {
            Docked = false;
            RingDisabled = false;
            Move.Initialize(Owner, Pilot, manager);
            Move.SetEngineMode(0);
            Afterburner.Initialize(Owner, Pilot, manager);
            Face.Initialize(Owner, Pilot, manager);
            Spline.Initialize(Owner, Pilot, manager);
            FormationOffset = default;
            Directed = false;
            Vector mount = default;
            if (Owner.GetHardpoint("hpmount", ref mount) == 0)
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
        return succeeded;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        CopyDirective(Directive, (ShipAi.DockDirective)directive);
        DockState = 0;
        DockFlags = 0;
        Target.Set(Pilot.Surroundings.Find(Directive.Target));
        if (Target.Get() != null)
        {
            if (Pilot.Surroundings.GetDockParent(Target.Get()) is SpaceObject parent)
            {
                Target.Set(parent);
            }
            DockFlags = TurnHelper.GetObjectType(Target.Get());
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

    public override int Evaluate()
    {
        return Directed ? 1 : 2;
    }

    protected bool CanDockWith(SpaceObject? candidate)
    {
        ObjectType type = ObjectType.None;
        candidate.QueryObjectType(ref type);
        if ((type & DockableTypes) != 0)
        {
            if ((type & (ObjectType.JumpHole | ObjectType.TradelaneRing | ObjectType.JumpGate)) != 0)
            {
                return true;
            }
            if ((type & (ObjectType.DockingRing | ObjectType.Station)) == 0)
            {
                return false;
            }
            return candidate.HasDockHardpoints();
        }
        if ((type & (ObjectType.Moon | ObjectType.Planet)) != 0)
        {
            uint baseId = 0;
            candidate.GetBase(ref baseId);
            if (baseId != 0 && Pilot.Surroundings.GetDockParent(candidate) != null)
            {
                return true;
            }
        }
        return false;
    }

    public override int EvaluateForPlayer()
    {
        if (Docked)
        {
            return 1;
        }

        SpaceObject? currentTarget = null;
        Owner.GetTarget(ref currentTarget);
        if (currentTarget != null && CanDockWith(currentTarget))
        {
            if (IsAlive(currentTarget) && currentTarget.GetVelocity().MagnitudeSquared() < TargetSpeedLimitSquared)
            {
                return 1;
            }
        }
        return 2;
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
            SetDockState(13);
            return;
        }

        DockIndex = -1;
        StraightIn = false;
        SetAvoidance(true, 3);
        if ((DockFlags & ObjectType.TradelaneRing) != 0)
        {
            ReadOnlySpaceObject? start = NextRing;
            Owner.GetLaneStart(Target.Get(), ref start, ref ApproachPoint.Position, ref DockDirection);
            NextRing = (SpaceObject?)start;
            ApproachPoint.Orientation = OrientationMatrices.LookYUp(DockDirection);
            Move.SetTargetObject(Target.Get().GetId());
        }
        else if ((DockFlags & ObjectType.JumpGate) != 0)
        {
            DockIndex = 0;
            GetDockPoints();
        }

        if (Owner.IsPlayer() &&
            !((Target.Get().GetPosition() - Owner.GetPosition()).MagnitudeSquared() < PlayerDockRangeSquared))
        {
            Owner.RequestDockCancel(0);
            SetDockState(13);
        }
        else
        {
            SetDockState(1);
        }
        Move.SetApproach(new Vector(0.0f, 0.0f, 0.0f));
        Move.SetThrustAngle(MathConstants.Pi);
        MaxSpeed = DefaultSpeedLimit;
    }

    protected uint GetTargetId()
    {
        return Target.Get() != null ? Target.Get().GetId() : 0;
    }

    protected void ReleasePort()
    {
        Terminal = TerminalType.None;
        PortFromDirective = false;
        uint id = GetTargetId();
        Owner.RequestCancel(0, id, 0);
    }

    public override void Deactivate()
    {
        if (DockState != 0)
        {
            Manager.LockManeuvers(false);
            if (Goto != null)
            {
                Goto.Deactivate();
                Goto.Finish();
                Goto = null;
            }
            if ((DockFlags & ObjectType.TradelaneRing) != 0)
            {
                Move.SetArrivalStyle(2);
                if (Docked && !LeftLane)
                {
                    Ship.Cast(Owner.GetCommonObject()).RequestExitTradelane();
                }
                if (Requested)
                {
                    uint id = GetTargetId();
                    Owner.RequestCancel(2, id, 0);
                }
            }
            else
            {
                Move.SetArrivalStyle(Pilot.OwnShip.IsPlayer() && DockState == 1 ? 2 : 0);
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
            SetAvoidance(true, 3);
            Pilot.Weapons.EnableShield(true);
            base.Deactivate();
            DockState = 0;
        }
        else if (PortFromDirective)
        {
            ReleasePort();
        }
    }

    public override int Update()
    {
        if (Finished)
        {
            return Result = 2;
        }
        if (Owner == null || Target.Get() == null)
        {
            return Result = 3;
        }

        if (Owner.IsPlayer() && (DockFlags & ObjectType.TradelaneRing) != 0)
        {
            if (!IsAlive(Target.Get()))
            {
                if (!RingDisabled)
                {
                    RingDisabled = true;
                    Owner.RequestDockCancel(1);
                }
            }
            else
            {
                RingDisabled = false;
            }
        }
        if (Target.Get().GetVelocity().MagnitudeSquared() > TargetSpeedLimitSquared)
        {
            Face.Stop();
            Move.SetArrivalStyle(0);
            Move.Stop();
            return Result = 1;
        }
        Pace.Update(Pilot, Target.Get().GetPosition());
        Pace.ReportPaceEvents(Pilot, Manager, Target.Get().GetPosition());
        return UpdateDocking();
    }

    protected void SetDockState(int newState)
    {
        if (newState != 1 && DockState == 1)
        {
            Goto.Deactivate();
            Goto.Finish();
            Goto = null;
            Pilot.Thrust.EngageCruise(false);
            Afterburner.Stop();
        }
        MaxSpeed = DefaultSpeedLimit;
        DockState = newState;

        switch (newState)
        {
            case 1:
                Goto = (GotoBehavior?)Manager.Behaviors[2];
                DirectApproach(this);
                Goto.Activate();
                Goto.WaitForFacing = false;
                break;

            case 2:
                SetAvoidance(true, 3);
                if ((DockFlags & (ObjectType.JumpGate | ObjectType.TradelaneRing)) != 0)
                {
                    Vector fromApproach = Pilot.OwnShip.GetCenter() - ApproachPoint.Position;
                    Vector side = Target.Get().GetOrientation().GetI() * TurnHelper.GetRadius(Target.Get()) * 2.0f / 3.0f;
                    if (Vector.Dot(fromApproach, side) <= 0.0f)
                    {
                        side = -side;
                    }
                    side += Target.Get().GetOrientation().GetJ() * GameRandom.NextSingle(-EntryHeightWander, EntryHeightWander);
                    EntryPoint.Position = DockDirection * (EntryDistance - CorridorApproachDistance) + ApproachPoint.Position + side;
                    if ((DockFlags & ObjectType.TradelaneRing) != 0)
                    {
                        ApproachDistance = TurnHelper.GetRadius(Target.Get()) * 0.5f;
                    }
                    else if ((DockFlags & ObjectType.JumpGate) != 0)
                    {
                        ApproachDistance = TurnHelper.GetRadius(Target.Get()) * (1.0f / 3.0f);
                    }
                }
                Move.SetEngineMode(0);
                Move.SetArriveDistance(EntryDistance);
                Move.SetTargetPosition(EntryPoint.Position);
                Face.FacePosition(EntryPoint.Position);
                Move.SetArrivalStyle(0);
                break;

            case 4:
                Move.SetArrivalStyle(0);
                Move.Stop();
                Face.Stop();
                break;

            case 6:
                if ((DockFlags & (ObjectType.JumpGate | ObjectType.TradelaneRing)) != 0)
                {
                    Face.SetTolerance(MathConstants.Pi / 8.0f);
                    Face.FacePosition(ApproachPoint.Position);
                    Move.SetTargetPosition(ApproachPoint.Position);
                    Move.SetArriveDistance(10.0f);
                    Move.SetArrivalStyle(2);
                    MaxSpeed = 10.0f;
                }
                else if ((DockFlags & ObjectType.JumpHole) == 0)
                {
                    Face.FaceOrientation(EntryPoint.Orientation);
                    Move.SetTargetPosition(EntryPoint.Position);
                    Move.SetArriveDistance(EnterArriveDistance);
                    Move.SetEngineMode(1);
                    MaxSpeed = DockSpeed;
                    Move.SetApproach(MountOffset);
                }
                break;

            case 7:
                SetAvoidance(false, 3);
                Move.SetArrivalStyle(2);
                Move.SetApproach(MountOffset);
                if (StraightIn)
                {
                    Face.FacePosition(DockPosition);
                    Move.SetEngineMode(0);
                    Move.SetTargetPosition(DockPosition);
                    Move.SetArriveDistance(DockArriveDistance);
                }
                else
                {
                    Face.FaceOrientation(ApproachPoint.Orientation);
                    Move.SetTargetPosition(ApproachPoint.Position);
                    Move.SetArriveDistance(ApproachArriveDistance);
                    Move.SetEngineMode(1);
                    MaxSpeed = DockSpeed;
                }
                break;

            case 8:
                StartSpline();
                SetAvoidance(false, 3);
                Spline.SetEndArrivalStyle(2);
                break;

            case 9:
                SetAvoidance(false, 3);
                Move.SetTargetPosition(DockPosition);
                Move.SetApproach(MountOffset);
                Move.SetArriveDistance((float)(PortRadius * 0.6));
                if ((DockFlags & (ObjectType.JumpGate | ObjectType.TradelaneRing)) != 0)
                {
                    Face.FaceDirection(DockDirection);
                    Move.SetArrivalStyle(2);
                }
                else if ((DockFlags & ObjectType.JumpHole) != 0)
                {
                    Move.SetEngineMode(0);
                    Move.SetEngineKillOnTurn(false);
                    Move.SetThrustAngle(MathConstants.Pi / 9.0f);
                    Move.SetArrivalStyle(2);
                    Face.FacePosition(DockPosition);
                }
                else
                {
                    Manager.LockManeuvers(true);
                    Move.SetArrivalStyle(0);
                    if (StraightIn)
                    {
                        Face.FacePosition(DockPosition);
                        Move.SetEngineMode(0);
                    }
                    else
                    {
                        Face.FaceOrientation(DockOrientation);
                        Move.SetEngineMode(1);
                        MaxSpeed = DockSpeed;
                        if ((DockFlags & ObjectType.DockingRing) == 0)
                        {
                            Pilot.Weapons.EnableShield(false);
                        }
                    }
                }
                break;

            case 11:
                RetryTimer = 0.0f;
                break;

            case 13:
                Finished = true;
                Deactivate();
                Directed = false;
                Manager.SetBehaviorResult(7);
                break;

            case 12:
                Finished = true;
                Deactivate();
                Directed = false;
                Manager.SetBehaviorResult(7);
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
            case 8:
                if (!Requested && !PortFromDirective)
                {
                    return false;
                }
                return TurnHelper.IsReachable(Pilot.OwnShip, Target.Get(), range);

            case 3:
            case 6:
                if ((DockFlags & (ObjectType.JumpGate | ObjectType.TradelaneRing)) != 0 && !InCorridor())
                {
                    return false;
                }
                return TurnHelper.IsReachable(Pilot.OwnShip, Target.Get(), range);

            case 2:
                return TurnHelper.IsReachable(Pilot.OwnShip, Target.Get(), range);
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
            float paceSpeed = Pace.GetSpeed(Owner, Pilot, 1, 1.0f);
            speed = paceSpeed < speed ? paceSpeed : speed;
        }
        Move.SetSpeedLimit(speed);
        Face.SetSpeedLimit(distance);
        Spline.SetSpeedLimit(speed);
    }

    protected int UpdateDocking()
    {
        int status = 1;
        UpdateSpeed();
        if (DockState == 1)
        {
            Goto.SetDeltaTime(DeltaTime);
            if (Goto.Update() == 2)
            {
                SetDockState((DockFlags & (ObjectType.JumpGate | ObjectType.TradelaneRing)) != 0 ? 2 : 3);
            }
        }
        else if ((DockState == 12 || IsAlive(Target.Get())) && (Pace.PacedObject.Get() == null || (Pace.Zone & 2) != 0))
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
                    case 2:
                    {
                        if (NextRing == null && !Owner.IsPlayer() && (DockFlags & ObjectType.TradelaneRing) != 0)
                        {
                            SetDockState(12);
                            break;
                        }
                        bool ready = (DockFlags & (ObjectType.JumpGate | ObjectType.TradelaneRing)) != 0 && InCorridor();
                        if (!ready)
                        {
                            Face.Update(DeltaTime);
                            ready = Move.Update(DeltaTime) == 1;
                        }
                        if (ready)
                        {
                            SetDockState((DockFlags & (ObjectType.JumpHole | ObjectType.JumpGate | ObjectType.TradelaneRing)) != 0 ? 3 : 6);
                        }
                        break;
                    }

                    case 3:
                    {
                        int requestType = 0;
                        uint ringId = 0;
                        if ((DockFlags & ObjectType.TradelaneRing) != 0)
                        {
                            DockPosition = ApproachPoint.Position;
                            ringId = NextRing.GetId();
                            requestType = 2;
                        }
                        if (!PortFromDirective)
                        {
                            SetDockState(4);
                            Requested = true;
                            Owner.RequestEvent((uint)requestType, Target.Get().GetId(), ringId, false, this);
                            break;
                        }
                        SetDockState(6);
                        break;
                    }

                    case 6:
                    {
                        if ((DockFlags & ObjectType.JumpHole) == 0)
                        {
                            int moved = Move.Update(DeltaTime);
                            int faced = Face.Update(DeltaTime);
                            if ((DockFlags & (ObjectType.JumpGate | ObjectType.TradelaneRing)) != 0 && faced == 1)
                            {
                                SetDockState(8);
                                break;
                            }
                            if (moved == 1)
                            {
                                SetDockState(StraightIn ? 9 : 7);
                            }
                            break;
                        }
                        SetDockState(9);
                        break;
                    }

                    case 8:
                        if (Spline.Update(DeltaTime) == 1)
                        {
                            Spline.Stop();
                            SetDockState(9);
                            break;
                        }
                        if (Spline.GetRemainingTurnAngle() >= MathConstants.Pi / 16.0f)
                        {
                            StartSpline();
                        }
                        break;

                    case 7:
                        Face.Update(DeltaTime);
                        if (Move.Update(DeltaTime) == 1)
                        {
                            SetDockState(9);
                        }
                        status = 0;
                        break;

                    case 10:
                        status = 0;
                        break;

                    case 9:
                    {
                        status = 0;
                        Face.Update(DeltaTime);
                        int moved = Move.Update(DeltaTime);
                        if ((DockFlags & ObjectType.TradelaneRing) != 0)
                        {
                            if (moved != 1 && !TurnHelper.IsClear(DockDirection * -25.0f + DockPosition, Owner, 0))
                            {
                                break;
                            }
                            Move.Stop();
                            Face.Stop();
                            Owner.SetTarget(null, SubObjectIds.None, -1);
                            if (Owner.GoTradelane(Target.Get(), NextRing, false) == 0)
                            {
                                Manager.NotifyFollowers(Owner, 0, 0.0f);
                                Move.SetArrivalStyle(2);
                                SetDockState(10);
                                Docked = true;
                                Requested = true;
                            }
                            else
                            {
                                SetDockState(13);
                            }
                            break;
                        }
                        if (moved != 1)
                        {
                            break;
                        }
                        if (Terminal == TerminalType.MoorSmall || Terminal == TerminalType.MoorMedium || Terminal == TerminalType.MoorLarge)
                        {
                            Move.Stop();
                            Face.Stop();
                            Owner.SetTarget(null, SubObjectIds.None, -1);
                            SetDockState(12);
                        }
                        else
                        {
                            SetDockState(11);
                        }
                        break;
                    }

                    case 11:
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

                    case 12:
                    case 13:
                        status = 2;
                        break;
                }
            }
        }
        else
        {
            Move.SetArrivalStyle(0);
            Move.Stop();
            Face.Stop();
            status = 1;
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
        Target.Get().GetDockHardpoints(DockIndex, ref Terminal, ref dockHardpoint, ref approachHardpoint, ref enterHardpoint, ref PortRadius);
        DockPosition = dockHardpoint.Translation;
        DockOrientation = dockHardpoint.Orientation;
        ApproachPoint.Position = approachHardpoint.Translation;
        ApproachPoint.Orientation = approachHardpoint.Orientation;
        EntryPoint.Position = enterHardpoint.Translation;
        EntryPoint.Orientation = enterHardpoint.Orientation;
        StraightIn = false;
        if ((DockFlags & (ObjectType.Capital | ObjectType.Station)) == 0)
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
        if ((DockFlags & ObjectType.JumpGate) != 0)
        {
            DockDirection = TurnHelper.Normalized(DockPosition - ApproachPoint.Position);
        }
    }

    public virtual bool Response(uint type, uint result, uint parameter)
    {
        bool keep = false;
        if (type == 0)
        {
            if (result != 3)
            {
                DockIndex = (int)parameter;
                if (Target.Get() != null && parameter != unchecked((uint)-1))
                {
                    GetDockPoints();
                    SetDockState((DockFlags & (ObjectType.JumpHole | ObjectType.JumpGate)) != 0 ? 6 : 2);
                }
                else
                {
                    SetDockState(13);
                    Requested = false;
                }
            }
            else
            {
                keep = true;
            }
        }
        else if (type == 2)
        {
            if (result == 4)
            {
                if (parameter != unchecked((uint)-1))
                {
                    PortRadius = 16.0f;
                    SetDockState(6);
                }
                else
                {
                    SetDockState(13);
                    Requested = false;
                }
            }
            else if (result == 1)
            {
                SetDockState(13);
                Requested = false;
            }
        }
        return keep;
    }

    public override void Notify(BehaviorEvent @event)
    {
        if (@event.Type == 4)
        {
            TradelaneEvent laneEvent = (TradelaneEvent)@event.Data;
            if (!laneEvent.Enter && Owner.GetId() == laneEvent.Ship && Target.Get() != null && Target.Get().GetId() == laneEvent.EntryRing)
            {
                LeftLane = true;
                SetDockState(12);
            }
        }
        else if (@event.Type == 3)
        {
            ObjectGoneEvent? goneEvent = (ObjectGoneEvent?)@event.Data;
            if (goneEvent != null && goneEvent.Ship == Pilot.OwnShip.GetId())
            {
                SetDockState(12);
            }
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

    internal static bool IsAlive(SpaceObject? gameObject)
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
        if ((dock.DockFlags & (ObjectType.JumpGate | ObjectType.TradelaneRing)) != 0)
        {
            gotoDirective.GotoType = 1;
            gotoDirective.Position = dock.ApproachPoint.Position;
        }
        else
        {
            gotoDirective.GotoType = 0;
            gotoDirective.Target = dock.Target.Get().GetId();
        }
        dock.Goto.SetDirective(gotoDirective);
    }
}
