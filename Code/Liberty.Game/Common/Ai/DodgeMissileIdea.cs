namespace Liberty.Game.Common.Ai;

public class DodgeMissileIdea : BaseIdea
{
    public Watcher<SpaceObject> Missile = new();
    public int Style;

    protected virtual void Destruct()
    {
        Missile.Delete();
    }

    public void Delete() => Destruct();

    public DodgeMissileIdea()
    {
    }

    public override bool Initialize(SpaceObject? ship, PilotState? pilotState, BehaviorManager? manager)
    {
        return base.Initialize(ship, pilotState, manager);
    }

    public override int Update(float deltaTime)
    {
        if (Owner == null)
        {
            return 3;
        }
        if (Missile.Get() == null)
        {
            return 1;
        }

        Vector zoneDirection = default;
        if (Manager.PathfindManager.GetZoneDirection(ref zoneDirection) == 0)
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
            Pilot.Thrust.SetThrottle(1.0f, ThrustManager.EngineThrottle);
            return 0;
        }

        switch (Style)
        {
            case 0:
                Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
                Pilot.Thrust.SetThrottle(1.0f, ThrustManager.EngineThrottle);
                Pilot.Thrust.EngageAfterburner(true);
                break;

            case 1:
            {
                Vector toMissile = TurnHelper.Normalized(Missile.Get().GetPosition() - Pilot.OwnShip.GetCenter());
                Vector side = default;
                if (global::System.Math.Abs((double)Vector.Dot(toMissile, Pilot.OwnShip.GetOrientation().GetK())) < EvadeDotLimit)
                {
                    side = Vector.Cross(toMissile, Pilot.OwnShip.GetOrientation().GetK());
                }
                else
                {
                    side = Vector.Cross(toMissile, Pilot.OwnShip.GetOrientation().GetJ());
                }
                side = TurnHelper.Normalized(side);
                Vector shipUp = Pilot.OwnShip.GetOrientation().GetJ();
                Matrix3 targetOrientation = TurnHelper.GetOrientation(Pilot.OwnShip.GetOrientation(), side, shipUp);
                Vector turn = TurnHelper.GetAngularThrottle(Pilot.OwnShip.GetOrientation(), targetOrientation,
                    out _);
                TurnHelper.AddRoll(Pilot.OwnShip, Manager.GetShipUpDirection(), ref targetOrientation, ref turn, true);
                Pilot.Thrust.SetAxisThrottle(turn);
                Pilot.Thrust.SetThrottle(1.0f, ThrustManager.EngineThrottle);
                Pilot.Thrust.EngageAfterburner(true);
                break;
            }

            case 2:
            {
                Vector missileDirection = TurnHelper.Normalized(Missile.Get().GetPosition() - Pilot.OwnShip.GetCenter());
                if (global::System.Math.Abs((double)Vector.Dot(missileDirection, Pilot.OwnShip.GetOrientation().GetK())) > EvadeDotLimit)
                {
                    Pilot.Thrust.SetNudgeVector(TurnHelper.Normalized(Vector.Cross(missileDirection, Pilot.OwnShip.GetOrientation().GetJ())));
                }
                break;
            }
        }
        return 0;
    }

    public override void Stop()
    {
        Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
        Pilot.Thrust.EngageAfterburner(false);
    }

    public void SetMissile(SpaceObject? missile)
    {
        Missile.Set(missile);
    }

    public void SetStyle(int style)
    {
        Style = style;
    }

    internal const float EvadeDotLimit = 0.7f;
}
