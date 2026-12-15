using System;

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

    public MatchThrottleIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager) : base(owner, pilot, manager)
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
        float cruiseSpeed = TurnHelper.GetSpeed(owner, 1.0f, MotionEstimate.ThrustEquipType.Cruise);
        CruiseCorrectionScale = TurnHelper.GetTimeToAccelerate(Owner, 0.0f, cruiseSpeed, 0.0f, MotionEstimate.ThrustEquipType.Cruise) + 300.0f;
        float speed = TurnHelper.GetSpeed(Owner, 1.0f, MotionEstimate.ThrustEquipType.Normal);
        EngineCorrectionScale = TurnHelper.GetTimeToAccelerate(Owner, 0.0f, speed, 0.0f, MotionEstimate.ThrustEquipType.Normal) + 50.0f;
    }

    public override void UpdateCruise()
    {
        if (Target.Get() is not { } target)
        {
            return;
        }
        if (MatchCruise)
        {
            bool cruising = false;
            target.IsCruiseActive(ref cruising);
            Vector targetVelocity = target.GetVelocity();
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

    public override IdeaStatus Update(float deltaTime)
    {
        CatchingUp = false;
        if (Target.Get() is not { } target)
        {
            return IdeaStatus.Failed;
        }

        Vector fromTarget = Pilot.OwnShip.GetCenter() - target.GetPosition();
        float distanceSquared = fromTarget.MagnitudeSquared();
        float distanceToTarget = FastMath.InverseSquareRoot(distanceSquared) * distanceSquared;
        bool cruising = false;
        bool charging = false;
        if (MatchCruise)
        {
            target.IsCruiseActive(ref cruising, ref charging);
        }
        float speed = target.GetVelocity().Magnitude();
        float ownSpeed = Owner.GetVelocity().Magnitude();
        float throttle = TurnHelper.GetProjectedThrottle(Owner, speed, cruising && !charging ? MotionEstimate.ThrustEquipType.Cruise : MotionEstimate.ThrustEquipType.Normal);

        Vector toGoal = default;
        if (FollowDistance > 0.0f)
        {
            Vector targetCenter = TurnHelper.GetCenter(target);
            float range = FollowDistance;
            if (distanceToTarget < range * 0.95)
            {
                toGoal = new Vector(0.0f, 0.0f, 0.0f);
            }
            else
            {
                range = Pilot.OwnShip.GetRadius() + TurnHelper.GetRadius(target) + range;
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

        Vector heading = TurnHelper.GetHeading(target);
        float correctedThrottle;
        ThrottleType thrustType;
        if (Vector.Dot(heading, Pilot.OwnShip.GetHeading()) > 0.0f || FollowDistance > 0.0f)
        {
            float dot = TurnHelper.ClampedDot(heading, TurnHelper.Normalized(toGoal));
            float closing = dot * toGoal.Magnitude();
            MotionEstimate.ThrustEquipType equipType;
            if (cruising)
            {
                equipType = MotionEstimate.ThrustEquipType.Cruise;
                CorrectionScale = CruiseCorrectionScale;
            }
            else
            {
                equipType = MotionEstimate.ThrustEquipType.Normal;
                CorrectionScale = EngineCorrectionScale;
            }
            ThrottleCorrection = 0.0f;
            if (global::System.Math.Abs((double)closing) > CorrectionDeadZone)
            {
                ThrottleCorrection = closing / CorrectionScale;
                if (speed > 0.01 && ownSpeed > speed && closing > 0.0f)
                {
                    float time = TurnHelper.GetTimeToAccelerate(Owner, 0.0f, ownSpeed, speed, equipType);
                    CorrectionScale = TurnHelper.GetDistanceTraveled(Owner, 0.0f, ownSpeed, time, equipType);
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
            thrustType = ThrottleType.Cruise;
            if (throttle > 0.8f && correctedThrottle < 0.8f)
            {
                correctedThrottle = 0.8f;
            }
        }
        else
        {
            thrustType = ThrottleType.Engine;
        }

        if (TurnHelper.GetAngle(Owner, Offset) > ThrustAngle && TurnHelper.GetClearance(Pilot.OwnShip, Offset) > 200.0f)
        {
            Pilot.Thrust.SetThrottle(thrustType == ThrottleType.Cruise ? correctedThrottle : 0.0f, thrustType);
        }
        else
        {
            if (CruiseToCatchUp && distanceToTarget > CatchUpDistance)
            {
                CatchingUp = true;
                correctedThrottle = 1.2f;
                thrustType = ThrottleType.Cruise;
            }
            if (UseAfterburner || Pilot.Surroundings.AfterburnerActive())
            {
                if (!Pilot.OwnShip.IsPlayer() && thrustType == ThrottleType.Engine)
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

        if (Manager.PathfindManager.SteeringGoal.Mode != SteeringMode.GiveWay && MatchNudge)
        {
            Vector nudge = new Vector(0.0f, 0.0f, 0.0f);
            target.GetNudgeVector(ref nudge);
            float nudgeLength = nudge.Magnitude();
            if (nudgeLength > 0.1f)
            {
                float targetNudgeSpeed = target.GetSpeed(nudgeLength, MotionEstimate.ThrustEquipType.Nudge);
                float ownNudgeThrottle = Owner.GetProjectedThrottle(targetNudgeSpeed, MotionEstimate.ThrustEquipType.Nudge);
                Owner.SetNudgeVector(ownNudgeThrottle * TurnHelper.Normalized(nudge));
            }
            else
            {
                Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
            }
        }
        return IdeaStatus.Running;
    }

    public override void Stop()
    {
        Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        if (!KeepThrottle)
        {
            Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Engine);
            Pilot.Thrust.EngageCruise(false);
        }
        Pilot.Thrust.EngageAfterburner(false);
        Manager.PathfindManager.GoalPosition = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void SetTarget(SpaceObject target, in Vector offset)
    {
        Target.Set(target);
        Offset = offset;
        FollowDistance = 0.0f;
        Manager.PathfindManager.GoalPosition = target.GetPosition();
    }

    public void SetTarget(SpaceObject target, float distance)
    {
        Target.Set(target);
        Offset = new Vector(0.0f, 0.0f, 0.0f);
        FollowDistance = distance;
        Manager.PathfindManager.GoalPosition = target.GetPosition();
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
