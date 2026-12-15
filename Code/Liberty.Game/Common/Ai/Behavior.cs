namespace Liberty.Game.Common.Ai;

public abstract class Behavior
{
    public abstract EvaluateResult Evaluate();

    public abstract BehaviorStatus Update();

    public virtual void FrameUpdate()
    {
    }

    public virtual BehaviorStatus GetUpdateResult()
    {
        return Result;
    }

    public virtual bool SetDirective(ShipAi.Operation directive)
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

    public virtual void ObjectDestroyed(ObjectId id)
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

    public BehaviorStatus Result;
    public readonly SpaceObject Owner;
    public float DeltaTime;
    public readonly BehaviorManager Manager;
    public readonly PilotState Pilot;
    public bool Finished { get; set; }
    public bool Directed { get; set; }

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

    protected Behavior(SpaceObject owner, BehaviorManager manager, PilotState pilot)
    {
        Result = BehaviorStatus.Running;
        Owner = owner;
        Manager = manager;
        Pilot = pilot;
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
        Result = BehaviorStatus.Running;
        Finished = false;
        DeltaTime = 0.0f;
    }

    public virtual void Deactivate()
    {
        ClearPathfindTarget();
    }

    protected void ClearPathfindTarget()
    {
        Manager.PathfindManager.Target = ObjectId.None;
    }

    public virtual void UpdateAfterburner(bool engaged)
    {
        bool cruise = false;
        bool charging = false;

        Pilot.RequiredShip.IsCruiseActive(ref cruise, ref charging);
        if (!cruise || charging)
        {
            if (engaged)
            {
                Pilot.Thrust.EngageAfterburner(true);
                Pilot.Thrust.SetThrottle(1.0f, charging ? ThrottleType.Cruise : ThrottleType.Engine);
            }
            else
            {
                Pilot.Thrust.EngageAfterburner(false);
            }
        }
    }

    public virtual EvaluateResult EvaluateForPlayer()
    {
        return EvaluateResult.Refused;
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

    public void SetAvoidance(bool enable)
    {
        Manager.PathfindManager.SetAvoidance(enable);
    }

    public static bool PlayerTrailAvailable = false;
}
