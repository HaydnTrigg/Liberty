using System;

namespace Liberty.Game.Common.Ai;

public class DodgeIdea : BaseIdea, IDirectionPicker
{
    public Watcher<SpaceObject> Threat = new();
    public bool HasThreat;
    public float IntervalTime;
    public float IntervalVariance;
    public float ConeAngle;
    public float ConeAngleVariance;
    public float WaggleAxisConeAngle;
    public float RollAngle;
    public float HoldDistance;
    public float DistanceFactor;
    public float DistanceVariance;
    public Vector DodgeDirection;
    public bool HasDirection;
    public Matrix3 DodgeOrientation;
    public float TimeToNextDodge;
    public float TurnThrottle;
    public float Throttle;
    public DodgeStyle Style;
    public Vector SlideDirection;
    public float SlideThrottle;
    public Vector CorkscrewThrottle;
    public bool RollFlip;
    public bool AfterburnerEngaged;
    public float SpeedFactor;

    public DirectionPickerState DirectionPickerState { get; } = new();

    protected virtual void Destruct()
    {
        Threat.Delete();
    }

    public void Delete() => Destruct();

    public DodgeIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager) : base(owner, pilot, manager)
    {
        IntervalTime = 5.0f;
        IntervalVariance = 0.0f;
        ConeAngle = MathConstants.Pi / 3;
        ConeAngleVariance = 0.0f;
        WaggleAxisConeAngle = 0.0f;
        RollAngle = 0.0f;
        HoldDistance = 150.0f;
        DistanceFactor = 0.0f;
        DistanceVariance = 0.2f;
        TimeToNextDodge = 0.0f;
        HasDirection = false;
        Threat.Set(null);
        HasThreat = false;
        DodgeOrientation = default;
        SlideDirection = new Vector(0.0f, 0.0f, 0.0f);
        TurnThrottle = 1.0f;
        SlideThrottle = 1.0f;
        CorkscrewThrottle = new Vector(0.1f, 0.0f, 1.0f);
        RollFlip = false;
        AfterburnerEngaged = false;
        SpeedFactor = 1.0f;
        Style = DodgeStyle.RandomTurn;
    }

    public override IdeaStatus Update(float deltaTime)
    {
        PathfindManager.Goal avoid = Manager.PathfindManager.SteeringGoal;
        TimeToNextDodge -= deltaTime;
        float angle = 0.0f;
        if (TimeToNextDodge <= 0.0f)
        {
            float intervalRandom = GameRandom.NextSingle();
            TimeToNextDodge = IntervalTime - IntervalVariance * IntervalTime * intervalRandom;
            DistanceFactor = GameRandom.NextSingle() * DistanceVariance + 1.0f;
            Vector zoneDirection = default;
            if (Manager.PathfindManager.GetZoneDirection(ref zoneDirection))
            {
                Matrix3 towardZone = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), zoneDirection,
                    null);
                DodgeOrientation = TurnHelper.GetRandomOrientation(towardZone, MathConstants.Pi / 16, 0.0f);
            }
            else
            {
                switch (Style)
                {
                    case DodgeStyle.Slide:
                    {
                        Vector randomDirection = RandomPoints.VectorOfLength(1.0f);
                        if (Vector.Dot(randomDirection, SlideDirection) > 0.7f)
                        {
                            SlideDirection = -randomDirection;
                        }
                        else
                        {
                            SlideDirection = randomDirection;
                        }
                        break;
                    }

                    case DodgeStyle.RandomTurn:
                    {
                        float cone = (1.0f - GameRandom.NextSingle() * ConeAngleVariance) * ConeAngle;
                        Matrix3 dodgeFrame = new Matrix3();
                        if (HasDirection)
                        {
                            dodgeFrame = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), DodgeDirection,
                                null);
                        }
                        else
                        {
                            Vector away = -Pilot.OwnShip.GetOrientation().GetK();
                            if (Threat.Get() != null)
                            {
                                Vector heading = TurnHelper.GetHeading(Threat.Get());
                                away = HasThreat ? heading : -heading;
                            }
                            dodgeFrame = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), away,
                                null);
                        }
                        if (Pilot.OwnShip.IsPlayer())
                        {
                            Matrix3 level = new Matrix3();
                            if (Pilot.Thrust.GetLevelStatus() &&
                                TurnHelper.TryBuildLevelOrientation(DodgeDirection, ref level, 0.999f,
                                    null))
                            {
                                DodgeOrientation = TurnHelper.GetRandomOrientation(level, cone, 0.0f);
                            }
                            else
                            {
                                DodgeOrientation =
                                    TurnHelper.GetRandomOrientation(Pilot.OwnShip.GetOrientation(), cone, RollAngle);
                            }
                        }
                        else
                        {
                            DodgeOrientation = TurnHelper.GetRandomOrientation(dodgeFrame, cone, RollAngle);
                        }
                        break;
                    }

                    case DodgeStyle.Waggle:
                    {
                        float cone = (1.0f - GameRandom.NextSingle() * ConeAngleVariance) * ConeAngle;
                        float rollRandom = GameRandom.NextSingle();
                        float roll = rollRandom * WaggleAxisConeAngle * 2.0f - WaggleAxisConeAngle;
                        Vector worldUp = new Vector(0.0f, 1.0f, 0.0f);
                        Vector ahead = HasDirection ? DodgeDirection : -Pilot.OwnShip.GetOrientation().GetK();
                        DodgeOrientation = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), ahead, worldUp);
                        switch (((IDirectionPicker)this).PickDirection())
                        {
                            case PickedDirection.Left:
                                DodgeOrientation.YRotateRight(cone);
                                DodgeOrientation.XRotateRight(roll);
                                break;

                            case PickedDirection.Right:
                                DodgeOrientation.YRotateRight(-cone);
                                DodgeOrientation.XRotateRight(roll);
                                break;

                            case PickedDirection.Up:
                                DodgeOrientation.XRotateRight(cone);
                                DodgeOrientation.YRotateRight(roll);
                                break;

                            case PickedDirection.Down:
                                DodgeOrientation.XRotateRight(-cone);
                                DodgeOrientation.YRotateRight(roll);
                                break;
                        }
                        break;
                    }

                    case DodgeStyle.Corkscrew:
                        if (RollFlip)
                        {
                            CorkscrewThrottle.Z = -CorkscrewThrottle.Z;
                        }
                        break;
                }
            }
        }

        if (avoid.Mode == SteeringMode.Point)
        {
            DodgeOrientation = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), avoid.Point - Pilot.OwnShip.GetCenter(),
                null);
        }

        float throttle = Throttle;
        if (Threat.Get() is { } threat && !Pilot.OwnShip.IsPlayer())
        {
            float threatDistance = TurnHelper.GetDistance(Pilot.OwnShip, threat);
            if (HasThreat)
            {
                float speed = TurnHelper.GetSpeed(threat, 1.0f, MotionEstimate.ThrustEquipType.Normal);
                float scaledHoldDistance = DistanceFactor * HoldDistance;
                if (threatDistance > scaledHoldDistance + 5.0)
                {
                    speed *= SpeedFactor;
                }
                else if (threatDistance < scaledHoldDistance - 5.0)
                {
                    speed = TurnHelper.GetSpeed(Owner, 1.0f, MotionEstimate.ThrustEquipType.Normal);
                }
                if (speed < 50.0)
                {
                    speed = 50.0f;
                }
                throttle = TurnHelper.GetProjectedThrottle(Owner, speed, MotionEstimate.ThrustEquipType.Normal);
            }
        }

        if (Pilot.Surroundings.AfterburnerActive())
        {
            AfterburnerEngaged = true;
            Pilot.Thrust.EngageAfterburner(true);
            throttle = 1.0f;
        }
        else
        {
            if (AfterburnerEngaged)
            {
                Pilot.Thrust.EngageAfterburner(false);
            }
            AfterburnerEngaged = false;
        }
        Pilot.Thrust.SetThrottle(throttle, ThrottleType.Engine);

        switch (Style)
        {
            case DodgeStyle.Slide:
                if (avoid.Mode == SteeringMode.None)
                {
                    if (global::System.Math.Abs((double)Vector.Dot(Pilot.OwnShip.GetOrientation().GetK(), SlideDirection)) < 0.9999f)
                    {
                        Vector side = Vector.Cross(SlideDirection, Pilot.OwnShip.GetOrientation().GetK());
                        Pilot.Thrust.RampNudgeVector(SlideThrottle * TurnHelper.Normalized(side), deltaTime);
                    }
                    else
                    {
                        Pilot.Thrust.SetNudgeVector(Pilot.OwnShip.GetOrientation().GetI());
                    }
                    Matrix3 level = TurnHelper.GetLevelOrientation(Pilot.OwnShip.GetOrientation(),
                        -Pilot.OwnShip.GetOrientation().GetK(), new Vector(0.0f, 1.0f, 0.0f));
                    Vector turn = TurnHelper.GetAngularThrottle(Pilot.OwnShip.GetOrientation(), level, out angle);
                    TurnHelper.AddRoll(Pilot.OwnShip, Manager.GetShipUpDirection(), ref level, ref turn, true);
                    turn = TurnHelper.GetTurnThrottle(Pilot.Ship.Get(), turn, level, 0.0f, MathConstants.Pi / 8, true);
                    if (Pilot.Surroundings.RollActive())
                    {
                        turn = TurnHelper.Rotate(Pilot.OwnShip.GetOrientation(), 0.0f, 0.0f, 1.0f);
                    }
                    Pilot.Thrust.SetAxisThrottle(turn);
                }
                break;

            case DodgeStyle.Waggle:
            case DodgeStyle.RandomTurn:
            {
                Vector turn = TurnHelper.GetAngularThrottle(Pilot.OwnShip.GetOrientation(), DodgeOrientation, out angle);
                turn = turn * TurnThrottle;
                TurnHelper.AddRoll(Pilot.OwnShip, Manager.GetShipUpDirection(), ref DodgeOrientation, ref turn, true);
                turn = TurnHelper.GetTurnThrottle(Pilot.Ship.Get(), turn, DodgeOrientation, 0.0f, MathConstants.Pi / 8, true);
                if (Pilot.Surroundings.RollActive())
                {
                    turn = TurnHelper.Rotate(Pilot.OwnShip.GetOrientation(), 0.0f, 0.0f, 1.0f);
                }
                Pilot.Thrust.SetAxisThrottle(turn);
                break;
            }

            case DodgeStyle.Corkscrew:
                Pilot.Thrust.SetAxisThrottle(TurnHelper.Rotate(Pilot.OwnShip.GetOrientation(), CorkscrewThrottle.X,
                    CorkscrewThrottle.Y, CorkscrewThrottle.Z));
                break;
        }
        return IdeaStatus.Running;
    }

    public override void Stop()
    {
        TimeToNextDodge = 0.0f;
        Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
        Pilot.Thrust.EngageAfterburner(false);
        DistanceFactor = 0.0f;
    }

    public void SetWaggleAxisConeAngle(float angle)
    {
        WaggleAxisConeAngle = angle;
    }

    public void SetDirection(in Vector direction)
    {
        DodgeDirection = direction;
        HasDirection = true;
    }

    public void SetThreat(SpaceObject? threat)
    {
        Threat.Set(threat);
        HasThreat = true;
    }

    public void SetTurnThrottle(float throttle)
    {
        TurnThrottle = throttle;
    }

    public void SetStyle(DodgeStyle style)
    {
        Style = style;
    }

    public void SetSlideThrottle(float throttle)
    {
        SlideThrottle = throttle;
    }

    public void SetCorkscrewTurnThrottle(float throttle)
    {
        CorkscrewThrottle.X = throttle;
    }

    public void SetRollThrottle(float throttle)
    {
        CorkscrewThrottle.Z = throttle;
    }

    public void SetRollFlip(bool flip)
    {
        RollFlip = flip;
    }

    public void SetIntervalTime(float time)
    {
        IntervalTime = time;
    }

    public void SetIntervalVariance(float percent)
    {
        IntervalVariance = percent;
    }

    public void SetConeAngle(float angle)
    {
        ConeAngle = angle;
    }

    public void SetConeAngleVariance(float percent)
    {
        ConeAngleVariance = percent;
    }

    public void SetRollAngle(float angle)
    {
        RollAngle = angle;
    }

    public void SetHoldDistance(float distance)
    {
        HoldDistance = distance;
    }

    public void SetThrottle(float throttle)
    {
        Throttle = throttle;
    }
}
