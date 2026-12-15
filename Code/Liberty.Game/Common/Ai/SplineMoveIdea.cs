namespace Liberty.Game.Common.Ai;

public class SplineMoveIdea : BaseIdea
{
    public readonly MoveIdea Move;
    public readonly FaceIdea Face;
    public CatmullRomSplineSegment? Spline;
    public bool CruiseEngine;
    public float Throttle;
    public ArrivalStyle EndArrivalStyle;
    public float TopSpeed;
    public float StopDistance;
    public float SplineLength;
    public float SearchStep;
    public float ArriveDistance;
    public float SplineParameter;

    protected virtual void Destruct()
    {
        Face.Delete();
        Move.Delete();
    }

    public void Delete() => Destruct();

    public SplineMoveIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager) : base(owner, pilot, manager)
    {
        CruiseEngine = false;
        EndArrivalStyle = ArrivalStyle.Brake;
        SearchStep = 10.0f;
        ArriveDistance = 50.0f;
        Throttle = 1.0f;
        Move = new(owner, pilot, manager);
        Face = new(owner, pilot, manager);
        SetTargetObject(ObjectId.None);
    }

    public override IdeaStatus Update(float deltaTime)
    {
        if (Spline == null)
        {
            return IdeaStatus.Failed;
        }

        SpeedLimit limit = new SpeedLimit();
        if (Pilot.Formation.GetSpeedLimit(limit))
        {
            Move.SetThrottle(limit.Throttle);
        }

        Vector position = Pilot.OwnShip.GetCenter();
        float currentParameter = Spline.FindFractionNearPoint(position, SplineParameter, SearchStep / SplineLength);
        SplineParameter = currentParameter;
        Vector velocity = Owner.GetVelocity();
        Vector direction = velocity.Magnitude() < 1.0f ? Pilot.OwnShip.GetHeading() : TurnHelper.Normalized(velocity);
        Vector lookAhead = direction * StopDistance + position;
        float lookAheadParameter = Spline.FindFractionNearPoint(lookAhead, currentParameter, SearchStep / SplineLength);

        float throttle = 1.0f;
        Vector nextPoint = default;
        if (!CruiseEngine)
        {
            nextPoint = Spline.CalculateSplineVector((Pilot.OwnShip.GetRadius() + 50.0f) / SplineLength + lookAheadParameter);
            Vector toNext = nextPoint - lookAhead;
            float bendFactor;
            if (toNext.Magnitude() < 0.9999f)
            {
                bendFactor = 1.0f;
            }
            else
            {
                bendFactor = TurnHelper.ClampedDot(TurnHelper.Normalized(toNext), direction);
                if (bendFactor < 0.1f)
                {
                    bendFactor = 0.1f;
                }
            }
            float speed = TurnHelper.GetCoastSpeed(Owner, bendFactor * StopDistance);
            throttle = TurnHelper.GetProjectedThrottle(Owner, speed, MotionEstimate.ThrustEquipType.Normal);
        }
        else
        {
            nextPoint = Spline.CalculateSplineVector((Pilot.OwnShip.GetRadius() + 200.0f) / SplineLength + lookAheadParameter);
            Move.SetEngineMode(MoveEngine.Cruise);
        }
        if (throttle >= limit.Throttle)
        {
            throttle = limit.Throttle;
        }
        if (throttle > Throttle)
        {
            throttle = Throttle;
        }
        Move.SetThrottle(throttle);
        Move.SetThrustAngle(MathConstants.Pi);
        Move.SetTargetPosition(Spline.Points[2]);
        Move.Manager.PathfindManager.ObstacleTypes = [ObjectType.Satellite, ObjectType.MissionSatellite, ObjectType.Fighter,
            ObjectType.Freighter, ObjectType.Loot, ObjectType.Asteroid];
        IdeaStatus moveResult = Move.Update(deltaTime);
        if (lookAheadParameter < 1.0)
        {
            Face.FacePosition(nextPoint);
        }
        else
        {
            Face.FaceDirection(Spline.Points[3] - Spline.Points[2]);
        }
        Face.Update(deltaTime);
        if (moveResult == IdeaStatus.Done || currentParameter > 1.0)
        {
            Vector exitDirection = TurnHelper.Normalized(Spline.Points[3] - Spline.Points[2]);
            float backDistance = -ArriveDistance - 1.0f;
            if (TurnHelper.IsClear(new Vector(exitDirection.X * backDistance, exitDirection.Y * backDistance, exitDirection.Z * backDistance) + Spline.Points[2], Owner, 0.0f))
            {
                Move.SetArrivalStyle(EndArrivalStyle);
                Stop();
                return IdeaStatus.Done;
            }
        }
        return IdeaStatus.Running;
    }

    public override void Stop()
    {
        SetTargetObject(ObjectId.None);
        Move.Stop();
        Face.Stop();
        Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        SplineParameter = 0.0f;
    }

    public void Start(CatmullRomSplineSegment spline)
    {
        Move.SetArriveDistance(ArriveDistance);
        Spline = spline;
        Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
        Move.SetEngineKillOnTurn(false);
        TopSpeed = TurnHelper.GetSpeed(Owner, 1.0f, MotionEstimate.ThrustEquipType.Normal);
        StopDistance = TurnHelper.GetStopDistance(Owner, TopSpeed);
        SplineLength = spline.GetSplineLength();
    }

    public float GetRemainingTurnAngle()
    {
        return Face.RemainingAngle;
    }

    public void SetEndArrivalStyle(ArrivalStyle arrivalStyle)
    {
        EndArrivalStyle = arrivalStyle;
    }

    public void SetCruiseEngine(bool cruiseEngine)
    {
        CruiseEngine = cruiseEngine;
        Move.SetEngineMode(cruiseEngine ? MoveEngine.Cruise : MoveEngine.Main);
    }

    public void SetThrottle(float throttle)
    {
        Throttle = throttle;
    }

    public void SetSpeedLimit(float speed)
    {
        Throttle = TurnHelper.GetProjectedThrottle(Owner, speed, MotionEstimate.ThrustEquipType.Normal);
    }
}
