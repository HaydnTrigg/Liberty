using System;

namespace Liberty.Game.Common.Ai;

public class FaceIdea : BaseIdea
{
    public Watcher<SpaceObject> Target = new();
    public Vector Position;
    public Vector Direction;
    public Matrix3 Orientation;
    public Vector TurnThrottle;
    public float Tolerance;
    public float MaxThrottle;
    public float EaseAngle;
    public FaceMode FaceMode;
    public float RemainingAngle;
    public bool HasUpDirection;
    public Vector UpDirection;

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public FaceIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager) : base(owner, pilot, manager)
    {
        Target.Set(null);
        Direction = new Vector(0.0f, 0.0f, 0.0f);
        Orientation = default;
        Tolerance = MathConstants.Pi / 32;
        FaceMode = FaceMode.None;
        MaxThrottle = 1.0f;
        RemainingAngle = MathConstants.Pi;
        float speed = TurnHelper.GetTurnSpeed(owner, 1.0f, 0.0f);
        EaseAngle = TurnHelper.GetAngularDistanceTraveled(owner, 0.0f, 0.0f, speed, TurnTimeLimit);
        HasUpDirection = false;
    }

    public override IdeaStatus Update(float deltaTime)
    {
        PathfindManager.Goal avoid = Manager.PathfindManager.SteeringGoal;
        Vector throttle = new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 targetOrientation = new Matrix3();
        switch (FaceMode)
        {
            case FaceMode.None:
                return IdeaStatus.Failed;

            case FaceMode.Object:
            {
                if (Target.Get() == null)
                {
                    return IdeaStatus.Blocked;
                }
                Vector toTarget = TurnHelper.GetCenter(Target.Get()) - Pilot.OwnShip.GetCenter();
                if (Pilot.Thrust.GetLevelStatus())
                {
                    targetOrientation = TurnHelper.GetLevelOrientation(Pilot.OwnShip.GetOrientation(), toTarget,
                        Manager.GetShipUpDirection());
                }
                else
                {
                    targetOrientation = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), toTarget,
                        null);
                }
                break;
            }

            case FaceMode.Point:
            {
                Vector toPosition = Position - Pilot.OwnShip.GetCenter();
                if (Pilot.Thrust.GetLevelStatus())
                {
                    targetOrientation = TurnHelper.GetLevelOrientation(Pilot.OwnShip.GetOrientation(), toPosition,
                        Manager.GetShipUpDirection());
                }
                else
                {
                    targetOrientation = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), toPosition,
                        null);
                }
                break;
            }

            case FaceMode.Direction:
                if (Pilot.Thrust.GetLevelStatus())
                {
                    targetOrientation = TurnHelper.GetLevelOrientation(Pilot.OwnShip.GetOrientation(), Direction,
                        Manager.GetShipUpDirection());
                }
                else
                {
                    targetOrientation = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), Direction,
                        null);
                }
                break;

            case FaceMode.Orientation:
                targetOrientation = Orientation;
                break;

            case FaceMode.Turn:
                targetOrientation = Pilot.OwnShip.GetOrientation();
                if (Pilot.OwnShip.IsPlayer() && !(Manager.GetCameraLevelStatus() && Pilot.Thrust.GetLevelStatus()))
                {
                    throttle = TurnHelper.Rotate(Pilot.OwnShip.GetOrientation(), TurnThrottle.X, TurnThrottle.Y,
                        TurnThrottle.Z);
                }
                else
                {
                    throttle = TurnThrottle;
                    TurnHelper.AddRoll(Pilot.OwnShip, Manager.GetShipUpDirection(), ref targetOrientation, ref throttle, false);
                }
                Pilot.Thrust.SetAxisThrottle(throttle);
                return IdeaStatus.Running;
        }

        if (avoid.Mode == SteeringMode.Point)
        {
            Vector toAvoidPoint = avoid.Point - Pilot.OwnShip.GetCenter();
            if (Pilot.Thrust.GetLevelStatus())
            {
                targetOrientation = TurnHelper.GetLevelOrientation(Pilot.OwnShip.GetOrientation(), toAvoidPoint,
                    Manager.GetShipUpDirection());
            }
            else
            {
                targetOrientation = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), toAvoidPoint,
                    null);
            }
        }
        if (Pilot.OwnShip.IsPlayer())
        {
            Manager.LevelShipUp(true);
        }
        throttle = TurnHelper.GetAngularThrottle(Pilot.OwnShip.GetOrientation(), targetOrientation, out RemainingAngle);
        if ((Pilot.OwnShip.IsPlayer() && Manager.GetCameraLevelStatus() && Pilot.Thrust.GetLevelStatus()) ||
            !Pilot.OwnShip.IsPlayer())
        {
            TurnHelper.AddRoll(Pilot.OwnShip, Manager.GetShipUpDirection(), ref targetOrientation, ref throttle, true);
        }

        if (Target.Get() is { } target && TurnHelper.GetCurrentSpeed(target) > 1.0)
        {
            ref readonly Vector center = ref Pilot.OwnShip.GetCenter();
            Vector targetDirection = TurnHelper.Normalized(TurnHelper.GetCenter(target) - center);
            Vector ahead = TurnHelper.Normalized(TurnHelper.GetCenter(target) + target.GetVelocity() - center);
            float targetAngularSpeed = (float)global::System.Math.Acos(TurnHelper.ClampedDot(targetDirection, ahead));
            throttle = TurnHelper.GetTurnThrottle(Owner, throttle, targetOrientation, targetAngularSpeed, 0.35f, true);
        }
        else
        {
            throttle = TurnHelper.GetTurnThrottle(Owner, throttle, targetOrientation, 0.0f, EaseAngle, true);
        }
        float throttleSquared = Vector.Dot(throttle, throttle);
        if (throttleSquared > MaxThrottle * MaxThrottle)
        {
            throttle *= 1.0f / (float)global::System.Math.Sqrt(throttleSquared);
            throttle = MaxThrottle * throttle;
        }
        if (HasUpDirection)
        {
            throttle += TurnHelper.Rotate(Pilot.OwnShip.GetOrientation(), UpDirection.X, UpDirection.Y, UpDirection.Z);
        }
        HasUpDirection = false;
        Pilot.Thrust.SetAxisThrottle(throttle);
        return RemainingAngle < Tolerance ? IdeaStatus.Done : IdeaStatus.Running;
    }

    public override void Stop()
    {
        Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
    }

    public void FaceObject(SpaceObject? target)
    {
        if (target != null)
        {
            FaceMode = FaceMode.Object;
            Target.Set(target);
        }
        else
        {
            FaceMode = FaceMode.None;
            Target.Set(null);
        }
    }

    public void FacePosition(in Vector position)
    {
        FaceMode = FaceMode.Point;
        Position = position;
    }

    public void FaceDirection(in Vector direction)
    {
        FaceMode = FaceMode.Direction;
        Direction = direction;
    }

    public void FaceOrientation(in Matrix3 orientation)
    {
        FaceMode = FaceMode.Orientation;
        Orientation = orientation;
    }

    public void Turn(in Vector turnThrottle)
    {
        FaceMode = FaceMode.Turn;
        TurnThrottle = turnThrottle;
    }

    public void SetSpeedLimit(float speed)
    {
        MaxThrottle = TurnHelper.GetProjectedTurnThrottle(Owner, speed);
    }

    public void SetUpDirection(in Vector upDirection)
    {
        if (upDirection.X == 0.0f && upDirection.Y == 0.0f && upDirection.Z == 0.0f)
        {
            HasUpDirection = false;
        }
        else
        {
            HasUpDirection = true;
            UpDirection = upDirection;
        }
    }

    public void SetTolerance(float tolerance)
    {
        Tolerance = tolerance;
    }

    public void SetThrottle(float throttle)
    {
        MaxThrottle = throttle;
    }

    internal const float TurnTimeLimit = 1000.0f;
}
