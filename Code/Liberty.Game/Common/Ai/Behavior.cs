namespace Liberty.Game.Common.Ai;

public abstract class Behavior
{
    public virtual bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        if (ship == null || pilotState == null)
        {
            return false;
        }

        Owner = ship;
        Pilot = pilotState;
        Manager = manager;
        return true;
    }

    public virtual void SetDatabase(SpaceObjectDatabase? database)
    {
        Database = database;
    }

    public abstract int Evaluate();

    public abstract int Update();

    public virtual void FrameUpdate()
    {
    }

    public virtual int GetUpdateResult()
    {
        return Result;
    }

    public virtual bool SetDirective(ShipAi.Operation? directive)
    {
        return true;
    }

    public virtual bool AllowSteering()
    {
        return false;
    }

    public virtual void UpdateDirection(in Vector direction)
    {
    }

    public virtual void UpdateThrottle(float throttle)
    {
    }

    public virtual void UpdateCruise(bool cruise)
    {
    }

    public virtual void UpdateEngageEngine(bool engage)
    {
    }

    public virtual void UpdateBrakeReverse(bool brake)
    {
    }

    public virtual void ObjectDestroyed(uint id)
    {
    }

    public virtual void Notify(BehaviorEvent @event)
    {
    }

    public virtual void ClearDirected()
    {
        Directed = false;
    }

    public virtual SpaceObject? GetDockTarget()
    {
        return null;
    }

    public void SetDeltaTime(float deltaTime)
    {
        DeltaTime = deltaTime;
    }

    public int Result;
    public SpaceObject? Owner;
    public SpaceObjectDatabase? Database;
    public float DeltaTime;
    public BehaviorManager? Manager;
    public PilotState? Pilot;
    private byte _flags;
    public bool Finished { get => ((_flags >> 0) & 0x1) != 0; set => _flags = (byte)((_flags & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public bool Directed { get => ((_flags >> 1) & 0x1) != 0; set => _flags = (byte)((_flags & ~(0x1 << 1)) | ((value ? 1 : 0) << 1)); }

    public const ObjectType DockableTypes = ObjectType.DockingRing | ObjectType.JumpGate | ObjectType.TradelaneRing | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole | ObjectType.Capital | ObjectType.Mining;

    public static void CopyDirective(ShipAi.DockDirective destination, ShipAi.DockDirective source)
    {
        destination.Type = source.Type;
        destination.FireWeapons = source.FireWeapons;
        destination.Target = source.Target;
        destination.DirectionRing = source.DirectionRing;
        destination.UseIndex = source.UseIndex;
        destination.Index = source.Index;
        destination.PaceObject = source.PaceObject;
        destination.PaceNearDistance = source.PaceNearDistance;
        destination.PaceFarDistance = source.PaceFarDistance;
        destination.PaceSpeedRatio = source.PaceSpeedRatio;
    }

    public static void CopyDirective(ShipAi.FollowDirective destination, ShipAi.FollowDirective source)
    {
        destination.Type = source.Type;
        destination.FireWeapons = source.FireWeapons;
        destination.Target = source.Target;
        destination.Distance = source.Distance;
        destination.Offset = source.Offset;
        destination.MaxRange = source.MaxRange;
    }

    public static void CopyDirective(ShipAi.GotoDirective destination, ShipAi.GotoDirective source)
    {
        destination.Type = source.Type;
        destination.FireWeapons = source.FireWeapons;
        destination.GotoType = source.GotoType;
        destination.Position = source.Position;
        destination.Target = source.Target;
        global::System.Array.Copy(source.Spline.Points, destination.Spline.Points, 4);
        destination.Range = source.Range;
        destination.Thrust = source.Thrust;
        destination.KeepMoving = source.KeepMoving;
        destination.ForceCruise = source.ForceCruise;
        destination.NoCruise = source.NoCruise;
        destination.PaceObject = source.PaceObject;
        destination.PaceNearDistance = source.PaceNearDistance;
        destination.PaceFarDistance = source.PaceFarDistance;
        destination.PaceSpeedRatio = source.PaceSpeedRatio;
        destination.NoAvoidance = source.NoAvoidance;
    }

    public Behavior()
    {
        Result = 1;
        Owner = null;
        Pilot = null;
        Database = null;
        DeltaTime = 0.0f;
        Finished = false;
        Directed = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public virtual void Activate()
    {
        ResetUpdateState();
    }

    protected void ResetUpdateState()
    {
        Result = 1;
        Finished = false;
        DeltaTime = 0.0f;
    }

    public virtual void Deactivate()
    {
        ClearPathfindTarget();
    }

    protected void ClearPathfindTarget()
    {
        if (Manager.PathfindManager is PathfindManager pathfind)
        {
            pathfind.Target = 0;
        }
    }

    public virtual void UpdateAfterburner(bool engaged)
    {
        bool cruise = false;
        bool charging = false;

        Pilot.Ship.Get().IsCruiseActive(ref cruise, ref charging);
        if (!cruise || charging)
        {
            if (engaged)
            {
                Pilot.Thrust.EngageAfterburner(true);
                Pilot.Thrust.SetThrottle(1.0f, charging ? ThrustManager.CruiseThrottle : ThrustManager.EngineThrottle);
            }
            else
            {
                Pilot.Thrust.EngageAfterburner(false);
            }
        }
    }

    public virtual int EvaluateForPlayer()
    {
        return 2;
    }

    public virtual void UpdateSlideStrafeBurst(StrafeDirection direction)
    {
        Pilot.Thrust.SetStrafeDirection(direction);
    }

    public void Finish()
    {
        Finished = true;
        Directed = false;
    }

    public void SetAvoidance(bool enable, int switches)
    {
        Manager.PathfindManager.SetAvoidance(enable, switches);
    }

    public static bool PlayerTrailAvailable = false;
}
