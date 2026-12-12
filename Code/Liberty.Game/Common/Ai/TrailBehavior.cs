namespace Liberty.Game.Common.Ai;

public class TrailBehavior : Behavior
{
    public MatchThrottleIdea Match = new();
    public FaceIdea Face = new();
    public MoveIdea Move = new();
    public AfterburnerIdea Afterburner = new();
    public Watcher<SpaceObject> Target = new();
    public uint TargetId;
    public bool HasDirective;
    public float TrailOffset;
    public float TrailDistance;
    public bool Locked;
    public float LockConeCosine;
    public float BreakTimer;
    public float LockTimer;
    public float BreakTime;
    public float BreakRollWindow;
    public float MinNoLockTime;
    public float BreakRollThrottle;
    public bool BreakAfterburner;
    public float MaxTurnThrottle;
    public bool WasLocked;
    public float SightsTimer;
    public float SightsTime;
    public bool Facing;
    public float CatchUpDistance;

    protected override void Destruct()
    {
        Target.Delete();
        Move.Delete();
        Face.Delete();
        Match.Delete();
        base.Destruct();
    }

    public TrailBehavior() : base()
    {
        TrailOffset = 0.0f;
        TrailDistance = 50.0f;
        SightsTime = 4.0f;
        BreakTime = 2.5f;
        MinNoLockTime = 3.0f;
        BreakRollWindow = 5.0f;
        BreakRollThrottle = 0.0f;
        BreakAfterburner = false;
        MaxTurnThrottle = 1.0f;
        TargetId = 0;
        LockConeCosine = (float)global::System.Math.Cos(MathConstants.Pi / 6.0);
        Target.Set(null);
        WasLocked = false;
        Facing = false;
        CatchUpDistance = 1500.0f;
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            HasDirective = false;
            Face.Initialize(Owner, Pilot, manager);
            Match.Initialize(Owner, Pilot, manager);
            Match.SetThrustAngle(MathConstants.Pi);
            Match.SetCatchUpDistance(CatchUpDistance);
            if (!Owner.IsPlayer())
            {
                Match.SetUseAfterburner(true);
            }
            Move.Initialize(Owner, Pilot, manager);
            Move.SetEngineMode(1);
            Afterburner.Initialize(Owner, Pilot, manager);
        }
        return initialized;
    }

    public override void Activate()
    {
        base.Activate();
        SetAvoidance(true, 3);
        SpaceObject? target = Pilot.Targets.GetTarget();
        if (target == null)
        {
            target = Target.Get();
        }
        Locked = false;
        BreakTimer = 0.0f;
        LockTimer = 0.0f;
        if (Pilot.OwnShip.IsPlayer())
        {
            bool cruise = false;
            Owner.IsCruiseActive(ref cruise);
            Match.SetMatchCruise(cruise);
        }
        SightsTimer = 0.0f;
        if (target != null)
        {
            Move.SetTargetObject(target.GetId());
            Face.SetTargetObject(target.GetId());
            TargetId = target.GetId();
        }
        else
        {
            Move.SetTargetObject(0);
            TargetId = 0;
        }
        ShipAi.Personality.TrailUse trail = Pilot.Personality.Trail;
        LockConeCosine = (float)global::System.Math.Cos(trail.TrailLockConeAngle);
        BreakTime = trail.TrailBreakTime;
        MinNoLockTime = trail.TrailMinNoLockTime;
        BreakRollThrottle = trail.TrailBreakRollThrottle;
        BreakAfterburner = trail.TrailBreakAfterburner;
        MaxTurnThrottle = trail.TrailMaxTurnThrottle;
        Face.SetThrottle(MaxTurnThrottle);
        WasLocked = false;
        Facing = false;
    }

    public override void Deactivate()
    {
        HasDirective = false;
        Target.Set(null);
        Face.Stop();
        Match.SetKeepThrottle(true);
        Match.Stop();
        Move.Stop();
        Afterburner.Stop();
        base.Deactivate();
    }

    public override int Evaluate()
    {
        int status = 2;
        if (!Pilot.Formation.IsFollowing())
        {
            SpaceObject? target = Pilot.Targets.GetTarget();
            if (target != null && TurnHelper.GetCurrentSpeed(Pilot.Targets.GetTarget()) >= 20.0f)
            {
                ObjectType type = ObjectType.None;
                target.QueryObjectType(ref type);
                if ((type & (ObjectType.Cruiser | ObjectType.Transport | ObjectType.Capital)) != 0)
                {
                    return status;
                }
                if ((Pilot.OwnShip.GetObjectType() & ObjectType.Ships) != 0)
                {
                    status = 1;
                }
                if (TurnHelper.GetAngle(target, Owner) < MathConstants.Pi / 2)
                {
                    return 2;
                }
            }
            if (HasDirective)
            {
                status = 1;
            }
        }
        return status;
    }

    public override int EvaluateForPlayer()
    {
        if (PlayerTrailAvailable)
        {
            SpaceObject? target = null;
            Owner.GetTarget(ref target);
            if (target != null)
            {
                bool inLane = false;
                Owner.IsUsingTradelane(ref inLane);
                if (!inLane && CanTrail(target))
                {
                    ObjectType flags = TurnHelper.GetObjectType(target);
                    if ((flags & ObjectType.Ships) != 0 && (flags & DockableTypes) == 0)
                    {
                        Pilot.Targets.SetTarget(target, SubObjectIds.None);
                        return 1;
                    }
                }
            }
        }
        return 2;
    }

    public override void FrameUpdate()
    {
        if (Facing)
        {
            Match.UpdateCruise();
        }
    }

    public override int Update()
    {
        if (Owner == null)
        {
            return Result = 3;
        }
        if (Pilot.Surroundings.EvadeBreakActive())
        {
            return Result = 2;
        }

        SpaceObject? target = null;
        bool fromTargets = false;
        if (HasDirective && Target.Get() != null)
        {
            target = Target.Get();
        }
        else if (Pilot.Targets.GetTarget() != null)
        {
            target = Pilot.Targets.GetTarget();
            if (!Pilot.OwnShip.IsPlayer() && target != null && TurnHelper.GetCurrentSpeed(Pilot.Targets.GetTarget()) < 20.0f)
            {
                return Result = 3;
            }
            fromTargets = true;
        }
        if (target == null)
        {
            return Result = 2;
        }

        Match.SetTargetObject(target.GetId());
        Face.SetTargetObject(target.GetId());
        Move.SetTargetObject(target.GetId());
        if (target.GetId() != TargetId)
        {
            Activate();
        }
        TargetId = target.GetId();

        if (fromTargets && !Pilot.OwnShip.IsPlayer())
        {
            Vector toTarget = TurnHelper.Normalized(TurnHelper.GetCenter(target) - Pilot.OwnShip.GetCenter());
            float dot = TurnHelper.ClampedDot(toTarget, -Pilot.OwnShip.GetOrientation().GetK());
            if (WasLocked && !Locked && LockTimer < BreakRollWindow + MinNoLockTime)
            {
                if (LockTimer > MinNoLockTime)
                {
                    LockTimer += DeltaTime;
                    WasLocked = false;
                    Face.Turn(new Vector(0.0f, 0.0f, BreakRollThrottle));
                    Face.Update(DeltaTime);
                    return Result = 1;
                }
                LockTimer += DeltaTime;
            }
            else
            {
                LockTimer = 0.0f;
            }

            if (Locked && dot < LockConeCosine && BreakTimer < BreakTime)
            {
                BreakTimer += DeltaTime;
                Face.Turn(new Vector(0.0f, 0.0f, BreakRollThrottle));
                if (BreakAfterburner)
                {
                    Afterburner.Update(DeltaTime);
                }
                Face.Update(DeltaTime);
                Move.SetEngineMode(0);
                Move.SetThrottle(1.0f);
                Move.SetDirection(Pilot.OwnShip.GetOrientation());
                Move.SetThrustAngle(MathConstants.Pi);
                Move.Update(DeltaTime);
                return Result = 0;
            }

            Afterburner.Stop();
            BreakTimer = 0.0f;
            Locked = dot > LockConeCosine;
            if (Locked)
            {
                WasLocked = true;
                bool before = SightsTimer < SightsTime;
                SightsTimer += DeltaTime;
                if (SightsTimer > SightsTime && before)
                {
                    if (Pilot.Manager.ContentCallback is ShipAi.IContentCallback callback)
                    {
                        callback.ShipInSightsEvent(target.GetId());
                    }
                }
            }
            else
            {
                SightsTimer = 0.0f;
            }
        }

        if (!Pilot.OwnShip.IsPlayer())
        {
            TrailDistance = Pilot.Personality.Trail.TrailDistance;
        }
        TrailOffset = TurnHelper.GetRadius(target) + TrailDistance;
        Matrix3 targetOrientation = TurnHelper.GetOrientation(target);
        Vector trailPoint = targetOrientation * new Vector(0.0f, 0.0f, TrailOffset) + TurnHelper.GetCenter(target);
        Facing = TurnHelper.IsFacing(Pilot.OwnShip, target, 0.0f);
        if (Facing)
        {
            Match.SetTarget(target, trailPoint);
            Match.Update(DeltaTime);
        }
        else
        {
            Move.SetEngineMode(0);
            Move.SetThrottle(1.0f);
            Move.SetTarget(target);
            Move.SetThrustAngle(MathConstants.Pi);
            Move.SetArriveDistance(TrailDistance);
            Move.Update(DeltaTime);
        }
        Face.FaceObject(target);
        if (Pilot.Surroundings.RollActive())
        {
            Face.SetUpDirection(new Vector(0.0f, 0.0f, 1.0f));
        }
        Face.Update(DeltaTime);
        return Result = 1;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        if (directive != null)
        {
            ShipAi.TrailDirective trail = (ShipAi.TrailDirective)directive;
            TrailDistance = trail.Distance;
            if (Pilot.Surroundings.Find(trail.Target) is SpaceObject target)
            {
                Target.Set(target);
                HasDirective = true;
                Directed = true;
                return true;
            }
        }
        Directed = false;
        return false;
    }

    public override void UpdateDirection(in Vector direction)
    {
        if (direction.Z > 0.0f)
        {
            TrailDistance = direction.Z;
        }
    }

    public override void UpdateCruise(bool cruise)
    {
        Match.SetMatchCruise(cruise);
    }

    internal static bool CanTrail(SpaceObject? target)
    {
        if (target == null)
        {
            return false;
        }
        ObjectType type = ObjectType.None;
        if (target.QueryObjectType(ref type) != 0)
        {
            return false;
        }
        if ((type & ObjectType.Ships) == 0 || (type & ObjectType.Capital) != 0)
        {
            return false;
        }
        int behavior = target.GetBehaviorId();
        return behavior != BehaviorTypes.Guide && behavior != BehaviorTypes.Follow && behavior != BehaviorTypes.Launch;
    }
}
