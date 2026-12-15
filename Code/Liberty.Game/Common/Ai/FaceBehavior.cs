using System;

namespace Liberty.Game.Common.Ai;

public class FaceBehavior : Behavior
{
    public override void UpdateAfterburner(bool engaged)
    {
    }

    public override void ObjectDestroyed(ObjectId id)
    {
        if (Target.Get() is SpaceObject target && target.GetId() == id)
        {
            Target.Set(null);
        }
    }

    public FaceType FaceType;
    public Watcher<SpaceObject> Target = new();
    public Matrix3 Orientation;
    public Vector Position;
    public readonly FaceIdea Face;
    public readonly AfterburnerIdea Afterburner;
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

    public FaceBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        FaceType = FaceType.None;
        Target.Set(null);
        EngineKillFacing = false;
        EngineKillTimer = 0.0f;
        Turning = false;
        EngineOffWhileFacing = true;
        TurnInput = new Vector(0.0f, 0.0f, 0.0f);
        ThrottleChanged = false;
        AfterburnerTimer = 0.0f;
        Face = new(owner, pilot, manager);
        Afterburner = new(owner, pilot, manager);
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        if (directive != null)
        {
            ShipAi.FaceDirective faceDirective = (ShipAi.FaceDirective)directive;
            EngineOffWhileFacing = faceDirective.EngineKill;
            FaceType = faceDirective.FaceType;
            switch (FaceType)
            {
                case FaceType.Object:
                    Target.Set(Pilot.Surroundings.Find(faceDirective.Target));
                    if (Target.Get() == null)
                    {
                        break;
                    }
                    Directed = true;
                    return true;

                case FaceType.Orientation:
                    Orientation = faceDirective.Orientation;
                    Directed = true;
                    return true;

                case FaceType.Position:
                    Position = faceDirective.Position;
                    Directed = true;
                    return true;

                case FaceType.Ahead:
                    Directed = true;
                    return true;
            }
        }
        Directed = false;
        return false;
    }

    public override EvaluateResult Evaluate()
    {
        EvaluateResult status = EvaluateResult.Refused;
        if (Directed && FaceType == FaceType.Object && Target.Get() != null)
        {
            return EvaluateResult.Allowed;
        }
        if (Pilot.Formation.IsFollowing() || Manager.PathfindManager.IsAvoidingObstacle())
        {
            return status;
        }
        Target.Set(Pilot.Surroundings.FindThreat(Pilot.Personality.EngineKill.EngineKillMaxTargetDistance));
        if (Target.Get() is { } target)
        {
            ObjectType type = ObjectType.None;
            target.QueryObjectType(ref type);
            if (type.IsFighterOrFreighter)
            {
                if (Pilot.OwnShip.GetVelocity().MagnitudeSquared() > 2500.0f)
                {
                    status = !Pilot.Surroundings.EngineKillFaceActive() ? EvaluateResult.Allowed : EvaluateResult.Required;
                }
            }
        }
        return status;
    }

    public override EvaluateResult EvaluateForPlayer()
    {
        if (PlayerTrailAvailable)
        {
            SpaceObject? target = null;
            Owner.GetTarget(ref target);
            Pilot.Targets.SetTarget(target, SubObjectIds.None);
            return EvaluateResult.Allowed;
        }
        return EvaluateResult.Refused;
    }

    public override BehaviorStatus Update()
    {
        if (ThrottleChanged)
        {
            ThrottleChanged = false;
            return Result = BehaviorStatus.Finished;
        }

        BehaviorStatus result = BehaviorStatus.Failed;
        if (!Pilot.OwnShip.IsPlayer())
        {
            ShipAi.Personality.EngineKillUse engineKill = Pilot.Personality.EngineKill;
            if (Target.Get() != null && engineKill.EngineKillUseAfterburner &&
                AfterburnerTimer < engineKill.EngineKillAfterburnerTime &&
                TurnHelper.GetAngle(Owner, Target.Get()) > MathConstants.Pi / 2.0)
            {
                AfterburnerTimer += DeltaTime;
                Afterburner.Update(DeltaTime);
                Face.Turn(new Vector(0.0f, 0.0f, 0.0f));
                Face.Update(DeltaTime);
                return Result = BehaviorStatus.Committed;
            }
            Afterburner.Stop();
            if (EngineKillFacing)
            {
                if (EngineKillTimer < engineKill.EngineKillFaceTime)
                {
                    result = BehaviorStatus.Committed;
                    EngineKillTimer += DeltaTime;
                }
                else
                {
                    EngineKillTimer = 0.0f;
                    Target.Set(null);
                    result = BehaviorStatus.Finished;
                }
            }
            else if (Target.Get() is { } target)
            {
                FaceType = FaceType.Object;
                if (TurnHelper.GetAngle(target, Owner) > MathConstants.Pi / 16.0)
                {
                    if (EngineKillTimer < engineKill.EngineKillSearchTime)
                    {
                        result = BehaviorStatus.Committed;
                        EngineKillTimer += DeltaTime;
                    }
                    else
                    {
                        result = BehaviorStatus.Failed;
                    }
                }
                else
                {
                    EngineKillFacing = true;
                    EngineKillTimer = 0.0f;
                    result = BehaviorStatus.Running;
                    if (TurnHelper.GetDistance(Pilot.OwnShip, target) > engineKill.EngineKillMaxTargetDistance)
                    {
                        result = BehaviorStatus.Finished;
                    }
                }
            }
        }

        switch (FaceType)
        {
            case FaceType.Object:
                if (Turning)
                {
                    Face.Turn(TurnInput);
                }
                else
                {
                    Face.FaceObject(Target.Get());
                    if (Target.Get() == null)
                    {
                        return Result = BehaviorStatus.Failed;
                    }
                }
                break;

            case FaceType.Orientation:
                Face.FaceOrientation(Orientation);
                break;

            case FaceType.Ahead:
                Face.FaceDirection(-Pilot.OwnShip.GetOrientation().GetK());
                break;

            case FaceType.Position:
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
        return Result = !Pilot.OwnShip.IsPlayer() ? result : BehaviorStatus.Running;
    }

    public override void Activate()
    {
        base.Activate();
        EngineKillFacing = false;
        EngineKillTimer = 0.0f;
        SetAvoidance(false);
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
        if (FaceType == FaceType.Position || (FaceType == FaceType.Object && direction.MagnitudeSquared() > 0.0f))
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
