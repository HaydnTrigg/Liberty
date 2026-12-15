using System;

namespace Liberty.Game.Common.Ai;

public class MoveIdea : BaseIdea
{
    public Watcher<SpaceObject> Target = new();
    public Vector Position;
    public Vector Direction;
    public MoveEngine EngineMode;
    public float ThrustAngle;
    public float ArriveDistance;
    public float Throttle;
    public ArrivalStyle ArrivalStyle;
    public MoveTargetType TargetType;
    public Vector Approach;
    public bool EngineKillOnTurn;
    public float MaxSpeed;
    public float MaxTurnSpeed;
    public readonly StopIdea Stopper;

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public MoveIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager) : base(owner, pilot, manager)
    {
        Target.Set(null);
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Direction = new Vector(0.0f, 0.0f, 0.0f);
        EngineMode = MoveEngine.Main;
        ArrivalStyle = ArrivalStyle.Brake;
        TargetType = MoveTargetType.None;
        ThrustAngle = MathConstants.Pi;
        ArriveDistance = 200.0f;
        Throttle = 1.0f;
        EngineKillOnTurn = true;
        Approach = new Vector(0.0f, 0.0f, 0.0f);
        MaxTurnSpeed = owner.GetAngularSpeedXY(0.0f, 1.0f);
        MaxSpeed = owner.GetSpeed(1.0f, MotionEstimate.ThrustEquipType.Normal);
        Stopper = new(owner, pilot, manager);
    }

    private SpaceObject RequiredTarget => Target.Get() ?? throw new InvalidOperationException("The move has no target.");

    public override IdeaStatus Update(float deltaTime)
    {
        IdeaStatus result = IdeaStatus.Running;
        float distanceSquared = 1.7014117e38f;
        ref readonly Vector center = ref Pilot.OwnShip.GetCenter();
        Vector approachPosition = Pilot.OwnShip.GetOrientation() * Approach + center;
        switch (TargetType)
        {
            case MoveTargetType.Object:
            {
                float distance = TurnHelper.GetDistance(Pilot.OwnShip, RequiredTarget);
                distanceSquared = distance * distance;
                break;
            }

            case MoveTargetType.Point:
                distanceSquared = (approachPosition - Position).MagnitudeSquared();
                break;
        }
        if (distanceSquared < ArriveDistance * ArriveDistance)
        {
            Stop();
            return IdeaStatus.Done;
        }

        PathfindManager.Goal avoid = Manager.PathfindManager.SteeringGoal;
        Vector destination = new Vector(0.0f, 0.0f, 0.0f);
        bool avoiding = avoid.Mode == SteeringMode.Point;
        if (avoiding)
        {
            destination = avoid.Point;
        }
        else
        {
            switch (TargetType)
            {
                case MoveTargetType.Object:
                    destination = TurnHelper.GetCenter(Target.Get());
                    break;

                case MoveTargetType.Point:
                    destination = Position;
                    break;

                case MoveTargetType.Direction:
                    destination = Direction * 10000.0f + approachPosition;
                    break;
            }
        }

        float cruiseStopDistanceSquared = (float)((CruiseStopTime * 300.0) * (CruiseStopTime * 300.0));
        if (EngineMode == MoveEngine.Cruise && ArrivalStyle != ArrivalStyle.KeepMoving && distanceSquared < cruiseStopDistanceSquared)
        {
            EngineMode = MoveEngine.Main;
        }

        float stopDistance = 0.0f;
        switch (ArrivalStyle)
        {
            case ArrivalStyle.Brake:
                stopDistance = TurnHelper.GetStopDistance(Owner, Pilot.OwnShip.GetSpeed());
                break;

            case ArrivalStyle.Coast:
                stopDistance = TurnHelper.GetDistanceTraveled(Owner, -1.0f, Pilot.OwnShip.GetSpeed(), 0.0f,
                    EngineMode == MoveEngine.Nudge ? MotionEstimate.ThrustEquipType.Nudge : MotionEstimate.ThrustEquipType.Normal);
                break;
        }
        stopDistance *= 0.8f;

        MoveEngine engineModeThisFrame = EngineMode;
        if (avoiding && (avoid.Kind == SteeringKind.ProbeRays || avoid.Throttle < 1.0f))
        {
            engineModeThisFrame = MoveEngine.Main;
        }
        float range = stopDistance + ArriveDistance;
        bool close = distanceSquared < range * range;

        switch (engineModeThisFrame)
        {
            case MoveEngine.Main:
                if (close && Pilot.OwnShip.GetSpeed() > 0.1f)
                {
                    switch (ArrivalStyle)
                    {
                        case ArrivalStyle.Brake:
                            Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Engine);
                            Pilot.Thrust.SetEngine(true);
                            break;

                        case ArrivalStyle.Coast:
                            Stopper.Update(deltaTime);
                            break;
                    }
                }
                else if (TurnHelper.GetAngle(Owner, destination) < ThrustAngle)
                {
                    float throttle = Throttle;
                    if (avoid.Mode != SteeringMode.None)
                    {
                        if (avoid.Throttle < throttle)
                        {
                            throttle = avoid.Throttle;
                        }
                    }
                    else
                    {
                        float approachThrottle = TurnHelper.GetApproachThrottle(Owner, destination, MaxTurnSpeed, MaxSpeed);
                        if (approachThrottle < throttle)
                        {
                            throttle = approachThrottle;
                        }
                    }
                    if (!Pilot.Thrust.SetThrottle(throttle, ThrottleType.Engine))
                    {
                        result = IdeaStatus.Blocked;
                    }
                }
                else
                {
                    Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Engine);
                    Pilot.Thrust.SetEngine(!EngineKillOnTurn);
                }
                break;

            case MoveEngine.Nudge:
                if (close && Pilot.OwnShip.GetSpeed() > 0.1)
                {
                    Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
                }
                else
                {
                    Pilot.Thrust.SetNudgeVector(TurnHelper.Normalized(destination - approachPosition) * Throttle);
                }
                break;

            case MoveEngine.Cruise:
                if (close && Pilot.OwnShip.GetSpeed() > 0.1)
                {
                    Pilot.Thrust.EngageCruise(false);
                    switch (ArrivalStyle)
                    {
                        case ArrivalStyle.Brake:
                            Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Cruise);
                            break;

                        case ArrivalStyle.Coast:
                            Stopper.Update(deltaTime);
                            break;
                    }
                }
                else if (TurnHelper.GetAngle(Owner, destination) < ThrustAngle)
                {
                    Pilot.Thrust.SetThrottle(Throttle, ThrottleType.Cruise);
                }
                else
                {
                    Pilot.Thrust.EngageCruise(false);
                }
                break;
        }
        return result;
    }

    public override void Stop()
    {
        Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        if (EngineMode != MoveEngine.Nudge && ArrivalStyle >= ArrivalStyle.Brake && ArrivalStyle <= ArrivalStyle.Coast)
        {
            Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Engine);
            Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Cruise);
        }
        SetTargetObject(ObjectId.None);
        Manager.PathfindManager.GoalPosition = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void SetTarget(SpaceObject? target)
    {
        PathfindManager pathfind = Manager.PathfindManager;
        if (target != null)
        {
            TargetType = MoveTargetType.Object;
            Target.Set(target);
            SetTargetObject(target.GetId());
            pathfind.GoalPosition = target.GetPosition();
        }
        else
        {
            TargetType = MoveTargetType.None;
            Target.Set(null);
            SetTargetObject(ObjectId.None);
            pathfind.GoalPosition = new Vector(0.0f, 0.0f, 0.0f);
        }
    }

    public void SetTargetPosition(in Vector position)
    {
        TargetType = MoveTargetType.Point;
        Position = position;
        Manager.PathfindManager.GoalPosition = Position;
    }

    public void SetDirection(in Vector direction)
    {
        TargetType = MoveTargetType.Direction;
        Direction = direction;
        Direction.Normalize();
    }

    public void SetDirection(in Matrix3 orientation)
    {
        SetDirection(-orientation.GetK());
    }

    public void SetEngineMode(MoveEngine engineMode)
    {
        if (EngineMode != engineMode)
        {
            if (EngineMode == MoveEngine.Cruise)
            {
                Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Cruise);
            }
            else if (EngineMode == MoveEngine.Main && engineMode != MoveEngine.Cruise)
            {
                Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Engine);
            }
            else if (EngineMode == MoveEngine.Nudge)
            {
                Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
            }
        }
        EngineMode = engineMode;
    }

    public void SetSpeedLimit(float speed)
    {
        MotionEstimate.ThrustEquipType thrustType = MotionEstimate.ThrustEquipType.Normal;
        if (EngineMode == MoveEngine.Nudge)
        {
            thrustType = MotionEstimate.ThrustEquipType.Nudge;
        }
        else if (EngineMode == MoveEngine.Cruise)
        {
            thrustType = MotionEstimate.ThrustEquipType.Cruise;
        }
        Throttle = TurnHelper.GetProjectedThrottle(Owner, speed, thrustType);
    }

    public void SetEngineKillOnTurn(bool killOnTurn)
    {
        EngineKillOnTurn = killOnTurn;
    }

    public void SetApproach(in Vector offset)
    {
        Approach = offset;
    }

    public void SetArriveDistance(float distance)
    {
        ArriveDistance = distance;
    }

    public void SetThrustAngle(float angle)
    {
        ThrustAngle = angle;
    }

    public void SetThrottle(float throttle)
    {
        Throttle = throttle;
    }

    public void SetArrivalStyle(ArrivalStyle arrivalStyle)
    {
        ArrivalStyle = arrivalStyle;
    }

    internal const float CruiseStopTime = 3.0f;
}
