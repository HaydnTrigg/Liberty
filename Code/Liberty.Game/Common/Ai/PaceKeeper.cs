using System;

namespace Liberty.Game.Common.Ai;

public class PaceKeeper
{
    public Watcher<SpaceObject> PacedObject = new();
    public float NearDistance;
    public float FarDistance;
    public float SpeedRatio;
    public PaceZone Zone;
    public PaceZone LastZone;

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

    public void Initialize(PilotState state, SpaceObject? paceObject, float nearDistance, float farDistance, float speedRatio)
    {
        NearDistance = nearDistance;
        FarDistance = farDistance;
        PacedObject.Set(paceObject);
        Zone = default;
        LastZone = default;
        if (PacedObject.Get() is SpaceObject escort)
        {
            if (speedRatio > 0.0)
            {
                SpeedRatio = speedRatio;
            }
            else
            {
                SpeedRatio = TurnHelper.GetSpeed(state.Ship.Get(), 1.0f, MotionEstimate.ThrustEquipType.Cruise) / TurnHelper.GetSpeed(escort, 1.0f, MotionEstimate.ThrustEquipType.Normal);
            }
            if (SpeedRatio < 1.0f)
            {
                SpeedRatio = 1.0f;
            }
        }
    }

    public ObjectId GetObjectId()
    {
        SpaceObject? escort = PacedObject.Get();
        return escort != null ? escort.GetId() : ObjectId.None;
    }

    public float GetFarDistance(bool cruise)
    {
        return cruise ? FarDistance * SpeedRatio : FarDistance;
    }

    public float GetNearDistance(bool cruise)
    {
        return cruise ? NearDistance * SpeedRatio : NearDistance;
    }

    public void Update(PilotState state, in Vector position)
    {
        SpaceObject? escort = PacedObject.Get();
        if (escort == null)
        {
            return;
        }

        LastZone = Zone;
        Vector toEscort = escort.GetPosition() - position;
        float clearance = TurnHelper.GetClearance(state.OwnShip, position);
        float distance = TurnHelper.GetDistance(state.OwnShip, escort);
        bool cruise = false;
        escort.IsCruiseActive(ref cruise);
        float near = GetNearDistance(cruise);
        float far = GetFarDistance(cruise);
        PaceZone zone = new(clearance > toEscort.Magnitude(), distance <= near - 50.0f, distance <= far - 50.0f);
        bool atEdge = !zone.Near && distance <= near + 50.0f || !zone.Far && distance <= far + 50.0f;
        Zone = atEdge ? zone.Union(LastZone) : zone;
    }

    public float GetSpeed(SpaceObject? ship, PilotState state, MotionEstimate.ThrustEquipType thrustType, float throttle)
    {
        float speed = 0.0f;
        if (PacedObject.Get() is { } escort)
        {
            float ownThrottle = thrustType == MotionEstimate.ThrustEquipType.Normal ? throttle : 1.0f;
            float ownSpeed = TurnHelper.GetSpeed(ship, ownThrottle, thrustType);
            if (!Zone.WithinClearance && !Zone.Near)
            {
                if (Zone.Far)
                {
                    float closeness = 1.0f - (TurnHelper.GetDistance(state.OwnShip, escort) - NearDistance) /
                        (FarDistance - NearDistance);
                    speed = TurnHelper.GetSpeed(escort, 1.0f, thrustType) * closeness * closeness;
                    if (speed < 10.0f)
                    {
                        speed = 0.0f;
                    }
                }
            }
            else
            {
                speed = TurnHelper.GetSpeed(escort, 1.0f, thrustType);
            }
            if (speed > ownSpeed)
            {
                speed = ownSpeed;
            }
        }
        return speed;
    }

    public void ReportPaceEvents(PilotState state, BehaviorManager manager, in Vector position)
    {
        SpaceObject? escort = PacedObject.Get();
        if (escort == null)
        {
            return;
        }

        if (LastZone.Far && !LastZone.Near && Zone.Near)
        {
            manager.PaceEvent(state.OwnShip.Ship.GetId(), escort.GetId(), ShipAi.IContentCallback.TetherStatusType.EnterNear, position);
        }
        else if (!LastZone.Far && Zone.Far)
        {
            manager.PaceEvent(state.OwnShip.Ship.GetId(), escort.GetId(), ShipAi.IContentCallback.TetherStatusType.EnterFar, position);
        }
        else if (LastZone.Far && !Zone.Far)
        {
            manager.PaceEvent(state.OwnShip.Ship.GetId(), escort.GetId(), ShipAi.IContentCallback.TetherStatusType.ExitFar, position);
        }
    }
}
