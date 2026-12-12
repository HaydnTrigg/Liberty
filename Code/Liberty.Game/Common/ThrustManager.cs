using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public class ThrustManager
{
    public ThrustManager()
    {
        Pilot = null;
    }

    public PilotState? Pilot;

    public float MaxThrottle;

    public Vector AxisThrottle;

    public bool CruiseOn;

    public bool CruiseAllowed;

    public bool EngineOn;

    public bool AutoLevel;

    public bool AutoAvoidance;

    public void Initialize(PilotState? pilot)
    {
        if (pilot.Ship.Get() == null)
        {
            return;
        }
        Pilot = pilot;
        AutoLevel = true;
        AutoAvoidance = !Pilot.Ship.Get().IsPlayer();
        EngineOn = false;
        CruiseOn = false;
        MaxThrottle = 5.0f;
        AxisThrottle = new Vector(0.0f, 0.0f, 0.0f);
        CruiseAllowed = true;
    }

    public void Update()
    {
        CruiseAllowed = Pilot.Manager.PathfindManager.IsClear();
        bool cruise = false;
        Pilot.Ship.Get().IsCruiseActive(ref cruise);
        if (cruise && !CruiseAllowed)
        {
            EngageCruise(false);
        }
    }

    public bool SetThrottle(float throttle, int type)
    {
        if (Pilot.Ship.Get() == null)
        {
            return false;
        }

        float value = MaxThrottle < throttle ? MaxThrottle : throttle;
        if (!CruiseAllowed && type == CruiseThrottle)
        {
            type = EngineThrottle;
        }

        SpaceObject? ship = Pilot.Ship.Get();
        switch (type)
        {
            case EngineThrottle:
            {
                value = 1.0f < value ? 1.0f : (value < -1.0f ? -1.0f : value);
                SetEngine(true);
                bool cruise = false;
                bool charging = false;
                ship.IsCruiseActive(ref cruise, ref charging);
                if (cruise || CruiseOn)
                {
                    ship.ToggleCruise(false, false, -1);
                    CruiseOn = false;
                }
                SetEngine(true);
                ship.SetThrottle(value);
                break;
            }

            case CruiseThrottle:
            {
                float limited = CruiseThrottleLimit < value ? CruiseThrottleLimit : value;
                value = limited < 0.0f ? 0.0f : limited;
                bool cruise = false;
                bool charging = false;
                ship.IsCruiseActive(ref cruise, ref charging);
                if (!cruise || charging)
                {
                    ship.SetThrottle(value);
                }
                if (value > 0.0f && CruiseAllowed)
                {
                    SetEngine(true);
                    bool active = false;
                    bool activeCharging = false;
                    ship.IsCruiseActive(ref active, ref activeCharging);
                    if (!active || !CruiseOn)
                    {
                        ship.ToggleCruise(true, false, -1);
                        CruiseOn = true;
                    }
                }
                if (cruise && !charging)
                {
                    ship.SetThrottle(value);
                }
                break;
            }
        }
        return true;
    }

    public void SetAxisThrottle(in Vector throttle)
    {
        if (Pilot.Ship.Get() != null && Pilot.Ship.Get().GetAxisThrottle(ref AxisThrottle) == 0 && !throttle.Equal(AxisThrottle, 0.001f))
        {
            Pilot.Ship.Get().SetAxisThrottle(throttle);
            AxisThrottle = throttle;
        }
    }

    public void SetNudgeVector(in Vector nudge)
    {
        SetEngine(true);
        Vector clampedNudge = nudge;
        if (clampedNudge.MagnitudeSquared() > 1.0f)
        {
            clampedNudge = TurnHelper.Normalized(clampedNudge);
        }
        Vector shipFrameNudge = Matrix3.TransposeMultiply(TurnHelper.GetOrientation(Pilot.Ship.Get()), clampedNudge);
        Vector current = default;
        if (Pilot.Ship.Get().GetNudgeVector(ref current) == 0 && !shipFrameNudge.Equal(current, 0.001f))
        {
            Pilot.Ship.Get().SetNudgeVector(shipFrameNudge);
        }
    }

    public void RampNudgeVector(in Vector nudge, float scale)
    {
        Vector ramped = nudge;
        Vector current = default;
        Pilot.Ship.Get().GetNudgeVector(ref current);
        current = Pilot.OwnShip.GetOrientation() * current;
        Vector nudgeDirection = TurnHelper.Normalized(ramped);
        Vector currentDirection = TurnHelper.Normalized(current);
        if (TurnHelper.ClampedDot(currentDirection, nudgeDirection) < 0.99f)
        {
            current = new Vector(0.0f, 0.0f, 0.0f);
        }
        float length = ramped.Magnitude();
        if (length > current.Magnitude())
        {
            ramped = current + ramped * NudgeGain * scale * length;
        }
        SetNudgeVector(ramped);
    }

    public void SetStrafeDirection(StrafeDirection direction)
    {
        SetEngine(true);
        StrafeDirection current = default;
        if (Pilot.Ship.Get().GetStrafeDirection(ref current) == 0 && current != direction)
        {
            Pilot.Ship.Get().SetStrafeDirection(direction);
        }
    }

    public void EngageCruise(bool engage)
    {
        if (!engage || CruiseAllowed)
        {
            SetEngine(true);
            bool active = false;
            bool charging = false;
            Pilot.Ship.Get().IsCruiseActive(ref active, ref charging);
            if (active != engage || CruiseOn != engage)
            {
                Pilot.Ship.Get().ToggleCruise(engage, false, -1);
                CruiseOn = engage;
            }
        }
    }

    public void EngageAfterburner(bool engage)
    {
        bool cruise = false;
        bool charging = false;
        Pilot.Ship.Get().IsCruiseActive(ref cruise, ref charging);
        if (!cruise || charging)
        {
            if (engage)
            {
                SetEngine(true);
            }
            bool active = false;
            Pilot.Ship.Get().AreThrustersActive(ref active);
            if (active != engage)
            {
                Pilot.Ship.Get().ToggleThrusters(engage, -1);
            }
        }
    }

    public void SetEngine(bool running)
    {
        if (Pilot.Ship.Get() == null)
        {
            return;
        }
        if (Pilot.OwnShip.IsPlayer() || EngineOn != running)
        {
            ushort engine = SubObjectIds.None;
            Pilot.Ship.Get().FindEquipment(new global::System.Span<ushort>(ref engine), 1, EquipType.Engine);
            if (engine != SubObjectIds.None)
            {
                EquipStatus status = new EquipStatus();
                Pilot.Ship.Get().GetEquipmentStatus(status, engine);
                if (!status.Destroyed && running != status.Active)
                {
                    Pilot.Ship.Get().ToggleItem(engine, running, -1);
                }
            }
            EngineOn = running;
        }
    }

    public void SetAutoLevel(bool autoLevel)
    {
        AutoLevel = autoLevel;
    }

    public bool GetLevelStatus()
    {
        if (Pilot.Manager.GetCameraLevelStatus())
        {
            return true;
        }
        if (Pilot.OwnShip.IsPlayer())
        {
            int behavior = Pilot.Manager.CurrentBehavior;
            if (behavior == BehaviorTypes.Formation || behavior == BehaviorTypes.Dock)
            {
                return true;
            }
        }
        return AutoLevel;
    }

    public bool GetAutoAvoidance()
    {
        return AutoAvoidance;
    }

    public void SetAutoAvoidance(bool autoAvoidance)
    {
        AutoAvoidance = autoAvoidance;
    }

    public const int EngineThrottle = 0;

    public const int CruiseThrottle = 2;

    internal const float CruiseThrottleLimit = 1.2f;

    internal const float NudgeGain = 1.5f;
}
