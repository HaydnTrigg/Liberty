namespace Liberty.Game.Common.Ai;

public class MatchThrottleIdea : BaseIdea
{
    public Watcher<SpaceObject> Target = new();
    public Vector Offset;
    public float FollowDistance;
    public float CorrectionScale;
    public float ThrottleCorrection;
    public float ThrustAngle;
    public bool MatchCruise;
    public bool KeepThrottle;
    public bool MatchNudge;
    public bool UseAfterburner;
    public bool CruiseToCatchUp;
    public bool CatchingUp;
    public float OvershootDistance;
    public float OvershootCorrection;
    public float CruiseCorrectionScale;
    public float EngineCorrectionScale;
    public float CorrectionDeadZone;
    public float CatchUpDistance;

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public MatchThrottleIdea()
    {
        Target.Set(null);
        Offset = new Vector(0.0f, 0.0f, 0.0f);
        CorrectionScale = 0.0f;
        ThrottleCorrection = 0.0f;
        KeepThrottle = false;
        MatchNudge = false;
        UseAfterburner = false;
        CatchingUp = false;
        MatchCruise = true;
        CruiseToCatchUp = true;
        ThrustAngle = MathConstants.Pi / 4;
        OvershootDistance = -200.0f;
        OvershootCorrection = -0.5f;
        CorrectionDeadZone = 5.0f;
        CatchUpDistance = 500.0f;
    }

    public override bool Initialize(SpaceObject? ship, PilotState? pilotState, BehaviorManager? manager)
    {
        bool succeeded = base.Initialize(ship, pilotState, manager);
        if (succeeded)
        {
            float cruiseSpeed = TurnHelper.GetSpeed(ship, 1.0f, 4);
            CruiseCorrectionScale = TurnHelper.GetTimeToAccelerate(Owner, 0.0f, cruiseSpeed, 0.0f, 4) + 300.0f;
            float speed = TurnHelper.GetSpeed(Owner, 1.0f, 1);
            EngineCorrectionScale = TurnHelper.GetTimeToAccelerate(Owner, 0.0f, speed, 0.0f, 1) + 50.0f;
        }
        return succeeded;
    }

    public override void UpdateCruise()
    {
        if (Target.Get() == null || Owner == null)
        {
            return;
        }
        if (MatchCruise)
        {
            bool cruising = false;
            Target.Get().IsCruiseActive(ref cruising);
            Vector targetVelocity = Target.Get().GetVelocity();
            bool ownCruise = Pilot.Thrust.CruiseOn;
            if (cruising)
            {
                if (targetVelocity.MagnitudeSquared() > 900.0f && !ownCruise)
                {
                    Pilot.Thrust.EngageCruise(true);
                }
            }
            else if (ownCruise && !CatchingUp)
            {
                Pilot.Thrust.EngageCruise(true);
            }
        }
        else
        {
            Pilot.Thrust.EngageCruise(false);
        }
    }

    public override int Update(float deltaTime)
    {
        CatchingUp = false;
        if (Target.Get() == null || Owner == null)
        {
            return 3;
        }

        SpaceObject? target = Target.Get();
        Vector fromTarget = Pilot.OwnShip.GetCenter() - target.GetPosition();
        float distanceSquared = fromTarget.MagnitudeSquared();
        float distanceToTarget = FastMath.InverseSquareRoot(distanceSquared) * distanceSquared;
        bool cruising = false;
        bool charging = false;
        if (MatchCruise)
        {
            Target.Get().IsCruiseActive(ref cruising, ref charging);
        }
        float speed = Target.Get().GetVelocity().Magnitude();
        float ownSpeed = Owner.GetVelocity().Magnitude();
        float throttle = TurnHelper.GetProjectedThrottle(Owner, speed, cruising && !charging ? 4 : 1);

        Vector toGoal = default;
        if (FollowDistance > 0.0f)
        {
            Vector targetCenter = TurnHelper.GetCenter(Target.Get());
            float range = FollowDistance;
            if (distanceToTarget < range * 0.95)
            {
                toGoal = new Vector(0.0f, 0.0f, 0.0f);
            }
            else
            {
                range = Pilot.OwnShip.GetRadius() + TurnHelper.GetRadius(Target.Get()) + range;
                toGoal = TurnHelper.Normalized(Pilot.OwnShip.GetCenter() - targetCenter) * range;
                toGoal += targetCenter;
                toGoal -= Pilot.OwnShip.GetCenter();
            }
            Offset = targetCenter;
        }
        else
        {
            toGoal = Offset - Pilot.OwnShip.GetCenter();
        }

        Vector heading = TurnHelper.GetHeading(Target.Get());
        float correctedThrottle;
        int thrustType;
        if (Vector.Dot(heading, Pilot.OwnShip.GetHeading()) > 0.0f || FollowDistance > 0.0f)
        {
            float dot = TurnHelper.ClampedDot(heading, TurnHelper.Normalized(toGoal));
            float closing = dot * toGoal.Magnitude();
            if (cruising)
            {
                thrustType = 4;
                CorrectionScale = CruiseCorrectionScale;
            }
            else
            {
                thrustType = 1;
                CorrectionScale = EngineCorrectionScale;
            }
            ThrottleCorrection = 0.0f;
            if (global::System.Math.Abs((double)closing) > CorrectionDeadZone)
            {
                ThrottleCorrection = closing / CorrectionScale;
                if (speed > 0.01 && ownSpeed > speed && closing > 0.0f)
                {
                    float time = TurnHelper.GetTimeToAccelerate(Owner, 0.0f, ownSpeed, speed, thrustType);
                    CorrectionScale = TurnHelper.GetDistanceTraveled(Owner, 0.0f, ownSpeed, time, thrustType);
                    if (closing <= CorrectionScale && CorrectionScale > 0.01)
                    {
                        ThrottleCorrection = 0.0f;
                    }
                }
                if (closing < OvershootDistance)
                {
                    ThrottleCorrection = OvershootCorrection;
                }
            }
            correctedThrottle = throttle + ThrottleCorrection;
            if (correctedThrottle < 0.0f)
            {
                correctedThrottle = 0.0f;
            }
        }
        else
        {
            correctedThrottle = 1.0f;
        }

        if (cruising)
        {
            thrustType = ThrustManager.CruiseThrottle;
            if (throttle > 0.8f && correctedThrottle < 0.8f)
            {
                correctedThrottle = 0.8f;
            }
        }
        else
        {
            thrustType = ThrustManager.EngineThrottle;
        }

        if (TurnHelper.GetAngle(Owner, Offset) > ThrustAngle && TurnHelper.GetClearance(Pilot.OwnShip, Offset) > 200.0f)
        {
            Pilot.Thrust.SetThrottle(thrustType == ThrustManager.CruiseThrottle ? correctedThrottle : 0.0f, thrustType);
        }
        else
        {
            if (CruiseToCatchUp && distanceToTarget > CatchUpDistance)
            {
                CatchingUp = true;
                correctedThrottle = 1.2f;
                thrustType = ThrustManager.CruiseThrottle;
            }
            if (UseAfterburner || Pilot.Surroundings.AfterburnerActive())
            {
                if (!Pilot.OwnShip.IsPlayer() && thrustType == ThrustManager.EngineThrottle)
                {
                    Pilot.Thrust.EngageAfterburner(correctedThrottle > 2.0f);
                }
            }
            else
            {
                Pilot.Thrust.EngageAfterburner(false);
            }
            Pilot.Thrust.SetThrottle(correctedThrottle, thrustType);
        }

        if ((Manager.PathfindManager.SteeringGoal.Flags & 1) == 0 && MatchNudge)
        {
            Vector nudge = new Vector(0.0f, 0.0f, 0.0f);
            Target.Get().GetNudgeVector(ref nudge);
            float nudgeLength = nudge.Magnitude();
            if (nudgeLength > 0.1f)
            {
                float targetNudgeSpeed = Target.Get().GetSpeed(nudgeLength, MotionEstimate.ThrustEquipType.Nudge);
                float ownNudgeThrottle = Owner.GetProjectedThrottle(targetNudgeSpeed, MotionEstimate.ThrustEquipType.Nudge);
                Owner.SetNudgeVector(ownNudgeThrottle * TurnHelper.Normalized(nudge));
            }
            else
            {
                Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
            }
        }
        return 0;
    }

    public override void Stop()
    {
        Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        if (!KeepThrottle)
        {
            Pilot.Thrust.SetThrottle(0.0f, ThrustManager.EngineThrottle);
            Pilot.Thrust.EngageCruise(false);
        }
        Pilot.Thrust.EngageAfterburner(false);
        Manager.PathfindManager.GoalPosition = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void SetTarget(SpaceObject? target, in Vector offset)
    {
        Target.Set(target);
        Offset = offset;
        FollowDistance = 0.0f;
        Manager.PathfindManager.GoalPosition = Target.Get().GetPosition();
    }

    public void SetTarget(SpaceObject? target, float distance)
    {
        Target.Set(target);
        Offset = new Vector(0.0f, 0.0f, 0.0f);
        FollowDistance = distance;
        Manager.PathfindManager.GoalPosition = Target.Get().GetPosition();
    }

    public void SetMatchCruise(bool matchCruise)
    {
        MatchCruise = matchCruise;
    }

    public void SetKeepThrottle(bool keepThrottle)
    {
        KeepThrottle = keepThrottle;
    }

    public void SetMatchNudge(bool matchNudge)
    {
        MatchNudge = matchNudge;
    }

    public void SetUseAfterburner(bool useAfterburner)
    {
        UseAfterburner = useAfterburner;
    }

    public void SetCatchUpDistance(float distance)
    {
        CatchUpDistance = distance;
    }

    public void SetThrustAngle(float angle)
    {
        ThrustAngle = angle;
    }
}
