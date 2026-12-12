namespace Liberty.Game.Common.Ai;

public class PaceKeeper
{
    public Watcher<SpaceObject> PacedObject = new();
    public float NearDistance;
    public float FarDistance;
    public float SpeedRatio;
    public int Zone;
    public int LastZone;

    protected virtual void Destruct()
    {
        PacedObject.Delete();
    }

    public void Delete() => Destruct();

    public PaceKeeper()
    {
        NearDistance = FarDistance = 0.0f;
        PacedObject.Set(null);
    }

    public void Initialize(PilotState? state, SpaceObject? paceObject, float nearDistance, float farDistance, float speedRatio)
    {
        NearDistance = nearDistance;
        FarDistance = farDistance;
        PacedObject.Set(paceObject);
        Zone = 0;
        LastZone = 0;
        if (PacedObject.Get() is SpaceObject escort)
        {
            if (speedRatio > 0.0)
            {
                SpeedRatio = speedRatio;
            }
            else
            {
                SpeedRatio = TurnHelper.GetSpeed(state.Ship.Get(), 1.0f, 4) / TurnHelper.GetSpeed(escort, 1.0f, 1);
            }
            if (SpeedRatio < 1.0f)
            {
                SpeedRatio = 1.0f;
            }
        }
    }

    public uint GetObjectId()
    {
        SpaceObject? escort = PacedObject.Get();
        return escort != null ? escort.GetId() : 0;
    }

    public float GetFarDistance(bool cruise)
    {
        return cruise ? FarDistance * SpeedRatio : FarDistance;
    }

    public float GetNearDistance(bool cruise)
    {
        return cruise ? NearDistance * SpeedRatio : NearDistance;
    }

    public void Update(PilotState? state, in Vector position)
    {
        SpaceObject? escort = PacedObject.Get();
        if (escort == null)
        {
            return;
        }

        LastZone = Zone;
        Vector toEscort = escort.GetPosition() - position;
        float clearance = TurnHelper.GetClearance(state.OwnShip, position);
        Zone = 0;
        if (clearance > toEscort.Magnitude())
        {
            Zone = 1;
        }

        float distance = TurnHelper.GetDistance(state.OwnShip, PacedObject.Get());
        bool cruise = false;
        PacedObject.Get().IsCruiseActive(ref cruise);
        if (distance <= GetNearDistance(cruise) - 50.0f)
        {
            Zone |= 2;
        }
        else if (distance <= GetNearDistance(cruise) + 50.0f)
        {
            Zone |= LastZone;
        }
        if (distance <= GetFarDistance(cruise) - 50.0f)
        {
            Zone |= 4;
        }
        else if (distance <= GetFarDistance(cruise) + 50.0f)
        {
            Zone |= LastZone;
        }
    }

    public float GetSpeed(SpaceObject? ship, PilotState? state, int thrustType, float throttle)
    {
        float speed = 0.0f;
        if (PacedObject.Get() != null)
        {
            float ownThrottle = thrustType == 1 ? throttle : 1.0f;
            float ownSpeed = TurnHelper.GetSpeed(ship, ownThrottle, thrustType);
            if ((Zone & 3) == 0)
            {
                if ((Zone & 4) != 0)
                {
                    float closeness = 1.0f - (TurnHelper.GetDistance(state.OwnShip, PacedObject.Get()) - NearDistance) /
                        (FarDistance - NearDistance);
                    speed = TurnHelper.GetSpeed(PacedObject.Get(), 1.0f, thrustType) * closeness * closeness;
                    if (speed < 10.0f)
                    {
                        speed = 0.0f;
                    }
                }
            }
            else
            {
                speed = TurnHelper.GetSpeed(PacedObject.Get(), 1.0f, thrustType);
            }
            if (speed > ownSpeed)
            {
                speed = ownSpeed;
            }
        }
        return speed;
    }

    public void ReportPaceEvents(PilotState? state, BehaviorManager? manager, in Vector position)
    {
        SpaceObject? escort = PacedObject.Get();
        if (escort == null)
        {
            return;
        }

        if ((LastZone & 4) != 0 && (LastZone & 2) == 0 && (Zone & 2) != 0)
        {
            manager.PaceEvent(state.OwnShip.Ship.GetId(), escort.GetId(), 1, position);
        }
        else if ((LastZone & 4) == 0 && (Zone & 4) != 0)
        {
            manager.PaceEvent(state.OwnShip.Ship.GetId(), escort.GetId(), 2, position);
        }
        else if ((LastZone & 4) != 0 && (Zone & 4) == 0)
        {
            manager.PaceEvent(state.OwnShip.Ship.GetId(), escort.GetId(), 3, position);
        }
    }
}
