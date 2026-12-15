using System;

namespace Liberty.Game.Common.Ai;

public class BreakAwayIdea : BaseIdea, IDirectionPicker
{
    public Watcher<SpaceObject> Target = new();
    public bool IsThreat;
    public BreakAwayStyle Style;
    public float BreakDistance;
    public float Throttle;
    public float TimeTryingToReverse;
    public float AttemptReverseTime;
    public float TimeReversed;
    public float ReverseDistance;
    public float MaxReverseTime;
    public bool Reversing;
    public Matrix3 BreakOrientation;
    public float TimeSinceDirectionChange;
    public float IntervalTime;
    public float AfterburnerDelay;
    public float AfterburnerTimer;
    public float TurnThrottle;
    public float RollThrottle;

    public DirectionPickerState DirectionPickerState { get; } = new();

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public BreakAwayIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager) : base(owner, pilot, manager)
    {
        Target.Set(null);
        Throttle = 1.0f;
        TurnThrottle = 1.0f;
        RollThrottle = 1.0f;
        IntervalTime = 100000.0f;
        TimeSinceDirectionChange = 100000.0f;
        Style = BreakAwayStyle.Sideways;
        TimeTryingToReverse = 0.0f;
        TimeReversed = 0.0f;
        Reversing = false;
        AfterburnerDelay = 0.0f;
        AfterburnerTimer = 0.0f;
        IsThreat = true;
        BreakDistance = 350.0f;
        AttemptReverseTime = 4.0f;
        MaxReverseTime = 6.0f;
        ReverseDistance = 100.0f;
    }

    private SpaceObject RequiredTarget => Target.Get() ?? throw new InvalidOperationException("The break away has no target.");

    public override IdeaStatus Update(float deltaTime)
    {
        Vector zoneDirection = default;
        if (Manager.PathfindManager.GetZoneDirection(ref zoneDirection))
        {
            Matrix3 towardZone = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), zoneDirection,
                null);
            Matrix3 zoneOrientation = TurnHelper.GetRandomOrientation(towardZone, MathConstants.Pi / 16, 0.0f);
            float angle = 0.0f;
            Vector turn = TurnHelper.GetAngularThrottle(Pilot.OwnShip.GetOrientation(), zoneOrientation, out angle);
            if (angle > MathConstants.Pi / 16)
            {
                TurnHelper.AddRoll(Pilot.OwnShip, Manager.GetShipUpDirection(), ref zoneOrientation, ref turn, true);
                Pilot.Thrust.SetAxisThrottle(turn);
            }
            else
            {
                Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
            }
            Pilot.Thrust.SetThrottle(1.0f, ThrottleType.Engine);
            return IdeaStatus.Running;
        }

        TimeSinceDirectionChange += deltaTime;
        if (TimeSinceDirectionChange >= IntervalTime)
        {
            Vector worldUp = new Vector(0.0f, 1.0f, 0.0f);
            BreakOrientation = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), -Pilot.OwnShip.GetOrientation().GetK(),
                worldUp);
            switch (((IDirectionPicker)this).PickDirection())
            {
                case PickedDirection.Left:
                    BreakOrientation.YRotateRight(2.0f * MathConstants.Pi / 3.0f);
                    break;

                case PickedDirection.Right:
                    BreakOrientation.YRotateRight(-(2.0f * MathConstants.Pi / 3.0f));
                    break;

                case PickedDirection.Up:
                    BreakOrientation.XRotateRight(2.0f * MathConstants.Pi / 3.0f);
                    break;

                case PickedDirection.Down:
                    BreakOrientation.XRotateRight(-2.0f * MathConstants.Pi / 3.0f);
                    break;
            }
            TimeSinceDirectionChange = 0.0f;
        }

        switch (Style)
        {
            case BreakAwayStyle.Sideways:
            {
                Pilot.Thrust.SetAxisThrottle(TurnHelper.Rotate(Pilot.OwnShip.GetOrientation(), 0.0f, 0.0f, RollThrottle));
                Pilot.Thrust.SetThrottle(Throttle, ThrottleType.Engine);
                AfterburnerTimer += deltaTime;
                if (AfterburnerTimer >= AfterburnerDelay)
                {
                    Pilot.Thrust.EngageAfterburner(true);
                }
                if (Target.Get() == null)
                {
                    return IdeaStatus.Running;
                }
                if (!TurnHelper.IsReachable(Pilot.OwnShip, RequiredTarget, BreakDistance))
                {
                    return IdeaStatus.Done;
                }
                break;
            }

            case BreakAwayStyle.Outrun:
            {
                Pilot.Thrust.SetThrottle(Throttle, ThrottleType.Engine);
                Vector away = -Owner.GetOrientation().GetK();
                if (Target.Get() != null)
                {
                    away = IsThreat ? -RequiredTarget.GetOrientation().GetK() : RequiredTarget.GetOrientation().GetK();
                }
                if (Vector.Dot(Pilot.OwnShip.GetHeading(), away) > 0.0f)
                {
                    Vector turn = TurnHelper.GetAngularThrottle(Pilot.OwnShip.GetOrientation(), BreakOrientation,
                        out _);
                    turn *= TurnThrottle;
                    turn = TurnHelper.GetTurnThrottle(Owner, turn, BreakOrientation, 0.0f, 1.0f, true);
                    TurnHelper.AddRoll(Pilot.OwnShip, Manager.GetShipUpDirection(), ref BreakOrientation, ref turn, false);
                    Pilot.Thrust.SetAxisThrottle(turn);
                    return IdeaStatus.Running;
                }
                Pilot.Thrust.SetAxisThrottle(TurnHelper.Rotate(Pilot.OwnShip.GetOrientation(), 0.0f, 0.0f, RollThrottle));
                AfterburnerTimer += deltaTime;
                if (AfterburnerTimer >= AfterburnerDelay)
                {
                    Pilot.Thrust.EngageAfterburner(true);
                }
                if (!TurnHelper.IsReachable(Pilot.OwnShip, RequiredTarget, BreakDistance))
                {
                    return IdeaStatus.Done;
                }
                break;
            }

            case BreakAwayStyle.Reverse:
                if (TimeTryingToReverse < AttemptReverseTime)
                {
                    switch (Reverse())
                    {
                        case IdeaStatus.Running:
                            TimeReversed += deltaTime;
                            if (TimeReversed > MaxReverseTime)
                            {
                                TimeReversed = 0.0f;
                                return IdeaStatus.Done;
                            }
                            break;

                        case IdeaStatus.Done:
                            TimeTryingToReverse = 0.0f;
                            TimeReversed = 0.0f;
                            return IdeaStatus.Done;

                        case IdeaStatus.Blocked:
                            Reversing = false;
                            TimeTryingToReverse += deltaTime;
                            break;
                    }
                }
                else
                {
                    TimeTryingToReverse = 0.0f;
                    TimeReversed = 0.0f;
                    Reversing = false;
                }
                break;
        }
        return IdeaStatus.Running;
    }

    public IdeaStatus Reverse()
    {
        if (Target.Get() == null)
        {
            return IdeaStatus.Blocked;
        }
        bool clear = false;
        if (!Reversing)
        {
            clear = TurnHelper.IsClear(RequiredTarget.GetPosition(), Owner, -0.9999f);
            if (clear)
            {
                Pilot.Thrust.SetNudgeVector(new Vector(1.0f, 0.0f, 0.0f));
            }
            else
            {
                Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
            }
        }
        Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
        float targetDistance = TurnHelper.GetDistance(Pilot.OwnShip, RequiredTarget);
        if (Reversing ||
            (targetDistance < ReverseDistance && TurnHelper.IsClear(RequiredTarget.GetPosition(), Owner, -0.707f) && !clear))
        {
            Reversing = true;
            Pilot.Thrust.SetThrottle(-1.0f, ThrottleType.Engine);
            if (Target.Get() != null && TurnHelper.IsFacing(Pilot.OwnShip, Target.Get(), 0.0f))
            {
                Reversing = false;
                return IdeaStatus.Done;
            }
            return IdeaStatus.Running;
        }
        Reversing = false;
        return IdeaStatus.Blocked;
    }

    public void SetReverseDistance(float distance)
    {
        ReverseDistance = distance;
    }

    public void SetAfterburnerDelay(float delay)
    {
        AfterburnerDelay = delay;
    }

    public override void Stop()
    {
        TimeSinceDirectionChange = 100000.0f;
        AfterburnerTimer = 0.0f;
        Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
        if (!Pilot.OwnShip.IsPlayer())
        {
            Pilot.Thrust.EngageAfterburner(false);
        }
    }

    public void SetTarget(SpaceObject? target)
    {
        Target.Set(target);
        IsThreat = false;
    }

    public void SetThreat(SpaceObject? threat)
    {
        Target.Set(threat);
        IsThreat = true;
    }

    public void SetIntervalTime(float time)
    {
        IntervalTime = time;
    }

    public void SetTurnThrottle(float throttle)
    {
        TurnThrottle = throttle;
    }

    public void SetRollThrottle(float throttle)
    {
        RollThrottle = throttle;
    }

    public void SetStyle(BreakAwayStyle style)
    {
        Style = style;
    }

    public void SetThrottle(float throttle)
    {
        Throttle = throttle;
    }

    public void SetAttemptReverseTime(float time)
    {
        AttemptReverseTime = time;
    }
}
