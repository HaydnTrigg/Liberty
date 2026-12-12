namespace Liberty.Game.Common.Ai;

public class MoveIdea : BaseIdea
{
    public Watcher<SpaceObject> Target = new();
    public Vector Position;
    public Vector Direction;
    public int EngineMode;
    public float ThrustAngle;
    public float ArriveDistance;
    public float Throttle;
    public int ArrivalStyle;
    public int TargetType;
    public Vector Approach;
    public bool EngineKillOnTurn;
    public float MaxSpeed;
    public float MaxTurnSpeed;
    public StopIdea Stopper = new();

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public MoveIdea()
    {
        Target.Set(null);
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Direction = new Vector(0.0f, 0.0f, 0.0f);
        EngineMode = 0;
        ArrivalStyle = 0;
        TargetType = 0;
        ThrustAngle = MathConstants.Pi;
        ArriveDistance = 200.0f;
        Throttle = 1.0f;
        EngineKillOnTurn = true;
        Approach = new Vector(0.0f, 0.0f, 0.0f);
        MaxSpeed = 0.0f;
        MaxTurnSpeed = 0.0f;
    }

    public override bool Initialize(SpaceObject? ship, PilotState? pilotState, BehaviorManager? manager)
    {
        bool succeeded = base.Initialize(ship, pilotState, manager);
        if (succeeded)
        {
            MaxTurnSpeed = ship.GetAngularSpeedXY(0.0f, 1.0f);
            MaxSpeed = ship.GetSpeed(1.0f, MotionEstimate.ThrustEquipType.Normal);
            Stopper.Initialize(Owner, Pilot, Manager);
        }
        return succeeded;
    }

    public override int Update(float deltaTime)
    {
        int result = 0;
        if (Owner == null)
        {
            return 3;
        }

        float distanceSquared = 1.7014117e38f;
        ref readonly Vector center = ref Pilot.OwnShip.GetCenter();
        Vector approachPosition = Pilot.OwnShip.GetOrientation() * Approach + center;
        switch (TargetType)
        {
            case 1:
            {
                float distance = TurnHelper.GetDistance(Pilot.OwnShip, Target.Get());
                distanceSquared = distance * distance;
                break;
            }

            case 2:
                distanceSquared = (approachPosition - Position).MagnitudeSquared();
                break;
        }
        if (distanceSquared < ArriveDistance * ArriveDistance)
        {
            Stop();
            return 1;
        }

        PathfindManager.Goal avoid = Manager.PathfindManager.SteeringGoal;
        Vector destination = new Vector(0.0f, 0.0f, 0.0f);
        bool avoiding = (avoid.Flags & 2) != 0;
        if (avoiding)
        {
            destination = avoid.Point;
        }
        else
        {
            switch (TargetType)
            {
                case 1:
                    destination = TurnHelper.GetCenter(Target.Get());
                    break;

                case 2:
                    destination = Position;
                    break;

                case 3:
                    destination = Direction * 10000.0f + approachPosition;
                    break;
            }
        }

        float cruiseStopDistanceSquared = (float)((CruiseStopTime * 300.0) * (CruiseStopTime * 300.0));
        if (EngineMode == 2 && ArrivalStyle != 2 && distanceSquared < cruiseStopDistanceSquared)
        {
            EngineMode = 0;
        }

        float stopDistance = 0.0f;
        switch (ArrivalStyle)
        {
            case 0:
                stopDistance = TurnHelper.GetStopDistance(Owner, Pilot.OwnShip.GetSpeed());
                break;

            case 1:
                stopDistance = TurnHelper.GetDistanceTraveled(Owner, -1.0f, Pilot.OwnShip.GetSpeed(), 0.0f,
                    EngineMode == 1 ? 3 : 1);
                break;
        }
        stopDistance *= 0.8f;

        int engineModeThisFrame = EngineMode;
        if (avoiding && (avoid.Kind == 1 || avoid.Throttle < 1.0f))
        {
            engineModeThisFrame = 0;
        }
        float range = stopDistance + ArriveDistance;
        bool close = distanceSquared < range * range;

        switch (engineModeThisFrame)
        {
            case 0:
                if (close && Pilot.OwnShip.GetSpeed() > 0.1f)
                {
                    switch (ArrivalStyle)
                    {
                        case 0:
                            Pilot.Thrust.SetThrottle(0.0f, ThrustManager.EngineThrottle);
                            Pilot.Thrust.SetEngine(true);
                            break;

                        case 1:
                            Stopper.Update(deltaTime);
                            break;
                    }
                }
                else if (TurnHelper.GetAngle(Owner, destination) < ThrustAngle)
                {
                    float throttle = Throttle;
                    if (avoid.Flags != 0)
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
                    if (!Pilot.Thrust.SetThrottle(throttle, ThrustManager.EngineThrottle))
                    {
                        result = 2;
                    }
                }
                else
                {
                    Pilot.Thrust.SetThrottle(0.0f, ThrustManager.EngineThrottle);
                    Pilot.Thrust.SetEngine(!EngineKillOnTurn);
                }
                break;

            case 1:
                if (close && Pilot.OwnShip.GetSpeed() > 0.1)
                {
                    Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
                }
                else
                {
                    Pilot.Thrust.SetNudgeVector(TurnHelper.Normalized(destination - approachPosition) * Throttle);
                }
                break;

            case 2:
                if (close && Pilot.OwnShip.GetSpeed() > 0.1)
                {
                    Pilot.Thrust.EngageCruise(false);
                    switch (ArrivalStyle)
                    {
                        case 0:
                            Pilot.Thrust.SetThrottle(0.0f, ThrustManager.CruiseThrottle);
                            break;

                        case 1:
                            Stopper.Update(deltaTime);
                            break;
                    }
                }
                else if (TurnHelper.GetAngle(Owner, destination) < ThrustAngle)
                {
                    Pilot.Thrust.SetThrottle(Throttle, ThrustManager.CruiseThrottle);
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
        if (EngineMode != 1 && ArrivalStyle >= 0 && ArrivalStyle <= 1)
        {
            Pilot.Thrust.SetThrottle(0.0f, ThrustManager.EngineThrottle);
            Pilot.Thrust.SetThrottle(0.0f, ThrustManager.CruiseThrottle);
        }
        SetTargetObject(0);
        Manager.PathfindManager.GoalPosition = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void SetTarget(SpaceObject? target)
    {
        PathfindManager? pathfind = Manager.PathfindManager;
        if (target != null)
        {
            TargetType = 1;
            Target.Set(target);
            SetTargetObject(Target.Get().GetId());
            pathfind.GoalPosition = Target.Get().GetPosition();
        }
        else
        {
            TargetType = 0;
            Target.Set(null);
            SetTargetObject(0);
            pathfind.GoalPosition = new Vector(0.0f, 0.0f, 0.0f);
        }
    }

    public void SetTargetPosition(in Vector position)
    {
        TargetType = 2;
        Position = position;
        Manager.PathfindManager.GoalPosition = Position;
    }

    public void SetDirection(in Vector direction)
    {
        TargetType = 3;
        Direction = direction;
        Direction.Normalize();
    }

    public void SetDirection(in Matrix3 orientation)
    {
        SetDirection(-orientation.GetK());
    }

    public void SetEngineMode(int engineMode)
    {
        if (EngineMode != engineMode)
        {
            if (EngineMode == 2)
            {
                Pilot.Thrust.SetThrottle(0.0f, ThrustManager.CruiseThrottle);
            }
            else if (EngineMode == 0 && engineMode != 2)
            {
                Pilot.Thrust.SetThrottle(0.0f, ThrustManager.EngineThrottle);
            }
            else if (EngineMode == 1)
            {
                Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
            }
        }
        EngineMode = engineMode;
    }

    public void SetSpeedLimit(float speed)
    {
        int thrustType = 1;
        if (EngineMode == 1)
        {
            thrustType = 3;
        }
        else if (EngineMode == 2)
        {
            thrustType = 4;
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

    public void SetArrivalStyle(int arrivalStyle)
    {
        ArrivalStyle = arrivalStyle;
    }

    internal const float CruiseStopTime = 3.0f;
}
