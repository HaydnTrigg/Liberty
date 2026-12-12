namespace Liberty.Game.Common.Ai;

public class FaceBehavior : Behavior
{
    public override void UpdateAfterburner(bool engaged)
    {
    }

    public override void ObjectDestroyed(uint id)
    {
        if (Target.Get() != null && Target.Get().GetId() == id)
        {
            Target.Set(null);
        }
    }

    public int FaceType;
    public Watcher<SpaceObject> Target = new();
    public Matrix3 Orientation;
    public Vector Position;
    public FaceIdea Face = new();
    public AfterburnerIdea Afterburner = new();
    public bool Turning;
    public Vector TurnInput;
    public bool EngineOffWhileFacing;
    public bool EngineKillFacing;
    public float EngineKillTimer;
    public bool ThrottleChanged;
    public float AfterburnerTimer;

    protected override void Destruct()
    {
        Face.Delete();
        Target.Delete();
        base.Destruct();
    }

    public FaceBehavior() : base()
    {
        FaceType = 0;
        Target.Set(null);
        EngineKillFacing = false;
        EngineKillTimer = 0.0f;
        Turning = false;
        EngineOffWhileFacing = true;
        TurnInput = new Vector(0.0f, 0.0f, 0.0f);
        ThrottleChanged = false;
        AfterburnerTimer = 0.0f;
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Face.Initialize(ship, pilotState, manager);
            Afterburner.Initialize(ship, pilotState, manager);
        }
        return initialized;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        if (directive != null)
        {
            ShipAi.FaceDirective faceDirective = (ShipAi.FaceDirective)directive;
            EngineOffWhileFacing = faceDirective.EngineKill;
            FaceType = faceDirective.FaceType;
            switch (FaceType)
            {
                case 1:
                    Target.Set(Pilot.Surroundings.Find(faceDirective.Target));
                    if (Target.Get() == null)
                    {
                        break;
                    }
                    Directed = true;
                    return true;

                case 3:
                    Orientation = faceDirective.Orientation;
                    Directed = true;
                    return true;

                case 2:
                    Position = faceDirective.Position;
                    Directed = true;
                    return true;

                case 4:
                    Directed = true;
                    return true;
            }
        }
        Directed = false;
        return false;
    }

    public override int Evaluate()
    {
        int status = 2;
        if (Directed && FaceType == 1 && Target.Get() != null)
        {
            return 1;
        }
        if (Pilot.Formation.IsFollowing() || Manager.PathfindManager.IsAvoidingObstacle())
        {
            return status;
        }
        Target.Set(Pilot.Surroundings.FindThreat(Pilot.Personality.EngineKill.EngineKillMaxTargetDistance));
        if (Target.Get() != null)
        {
            ObjectType type = ObjectType.None;
            Target.Get().QueryObjectType(ref type);
            if ((type & (ObjectType.Fighter | ObjectType.Freighter)) != 0)
            {
                if (Pilot.OwnShip.GetVelocity().MagnitudeSquared() > 2500.0f)
                {
                    status = !Pilot.Surroundings.EngineKillFaceActive() ? 1 : 0;
                }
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
            Pilot.Targets.SetTarget(target, SubObjectIds.None);
            return 1;
        }
        return 2;
    }

    public override int Update()
    {
        if (ThrottleChanged)
        {
            ThrottleChanged = false;
            return Result = 2;
        }

        int result = 3;
        if (!Pilot.OwnShip.IsPlayer())
        {
            ShipAi.Personality.EngineKillUse engineKill = Pilot.Personality.EngineKill;
            if (Target.Get() != null && engineKill.EngineKillUseAfterburner != 0.0f &&
                AfterburnerTimer < engineKill.EngineKillAfterburnerTime &&
                TurnHelper.GetAngle(Owner, Target.Get()) > MathConstants.Pi / 2.0)
            {
                AfterburnerTimer += DeltaTime;
                Afterburner.Update(DeltaTime);
                Face.Turn(new Vector(0.0f, 0.0f, 0.0f));
                Face.Update(DeltaTime);
                return Result = 0;
            }
            Afterburner.Stop();
            if (EngineKillFacing)
            {
                if (EngineKillTimer < engineKill.EngineKillFaceTime)
                {
                    result = 0;
                    EngineKillTimer += DeltaTime;
                }
                else
                {
                    EngineKillTimer = 0.0f;
                    Target.Set(null);
                    result = 2;
                }
            }
            else if (Target.Get() != null)
            {
                FaceType = 1;
                if (TurnHelper.GetAngle(Target.Get(), Owner) > MathConstants.Pi / 16.0)
                {
                    if (EngineKillTimer < engineKill.EngineKillSearchTime)
                    {
                        result = 0;
                        EngineKillTimer += DeltaTime;
                    }
                    else
                    {
                        result = 3;
                    }
                }
                else
                {
                    EngineKillFacing = true;
                    EngineKillTimer = 0.0f;
                    result = 1;
                    if (TurnHelper.GetDistance(Pilot.OwnShip, Target.Get()) > engineKill.EngineKillMaxTargetDistance)
                    {
                        result = 2;
                    }
                }
            }
        }

        switch (FaceType)
        {
            case 1:
                if (Turning)
                {
                    Face.Turn(TurnInput);
                }
                else
                {
                    Face.FaceObject(Target.Get());
                    if (Target.Get() == null)
                    {
                        return Result = 3;
                    }
                }
                break;

            case 3:
                Face.FaceOrientation(Orientation);
                break;

            case 4:
                Face.FaceDirection(-Pilot.OwnShip.GetOrientation().GetK());
                break;

            case 2:
                if (Turning)
                {
                    if (TurnInput.MagnitudeSquared() > 0.0f)
                    {
                        Face.Turn(TurnInput);
                    }
                    else
                    {
                        Face.FaceDirection(-Pilot.OwnShip.GetOrientation().GetK());
                    }
                }
                else
                {
                    Vector toPosition = Position - Pilot.OwnShip.GetCenter();
                    if (Pilot.Thrust.GetLevelStatus() || !TurnHelper.TryBuildLevelOrientation(toPosition, ref Orientation, 0.999f, null))
                    {
                        Orientation = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), toPosition, null);
                    }
                    Face.FaceOrientation(Orientation);
                }
                break;
        }
        Pilot.Thrust.SetEngine(!EngineOffWhileFacing);
        Face.Update(DeltaTime);
        return Result = !Pilot.OwnShip.IsPlayer() ? result : 1;
    }

    public override void Activate()
    {
        base.Activate();
        EngineKillFacing = false;
        EngineKillTimer = 0.0f;
        SetAvoidance(false, 3);
        Pilot.Thrust.SetEngine(!EngineOffWhileFacing);
        Turning = false;
        TurnInput = new Vector(0.0f, 0.0f, 0.0f);
        AfterburnerTimer = 0.0f;
    }

    public override void Deactivate()
    {
        if (!Directed)
        {
            Target.Set(null);
        }
        Face.Stop();
        Afterburner.Stop();
        base.Deactivate();
    }

    public override void UpdateDirection(in Vector direction)
    {
        if (FaceType == 2 || (FaceType == 1 && direction.MagnitudeSquared() > 0.0f))
        {
            Turning = true;
            TurnHelper.GetInputTurnThrottle(Manager, direction, ref TurnInput);
            TurnInput.Z = direction.Z;
        }
        else
        {
            Turning = false;
        }
    }

    public override void UpdateThrottle(float throttle)
    {
        ThrottleChanged = true;
    }
}
