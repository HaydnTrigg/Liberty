using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Common;

public abstract class SpaceObject : ReadOnlySpaceObject, IWatchable
{
    public WatchableState WatchableState { get; } = new();

    public abstract void SetThrottle(float throttle);

    public abstract void SetAxisThrottle(in Vector throttle);

    public abstract void SetNudgeVector(in Vector nudge);

    public abstract void SetStrafeDirection(StrafeDirection direction);

    public abstract void SetFormationLeader(SpaceObject? leader);

    public abstract void SetFormationOffset(in Vector offset);

    public abstract void AddFormationFollower(SpaceObject? follower);

    public abstract void RemoveFormationFollower(SpaceObject? follower);

    public abstract int GetFormationFollowerCount();

    public abstract void SetFollowLeader(SpaceObject? leader);

    public abstract void SetFollowOffset(in Vector offset);

    public abstract void AddFollowFollower(SpaceObject follower);

    public abstract void RemoveFollowFollower(SpaceObject? follower);

    public abstract void FireWeapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, ClientId client);

    public abstract void JettisonCargo(ushort id, uint count, ClientId client);

    public abstract void TractorObjects(ushort tractor, List<SpaceObject> objects, ClientId client);

    public abstract ObjectResult TractorSingle(ushort tractor, SpaceObject? @object, ClientId client);

    public abstract void SetGunTarget(ushort gun, SpaceObject? target, ushort subObjectId, ClientId client);

    public abstract void SetTarget(SpaceObject? target, ushort subObjectId, ClientId client);

    public abstract void ToggleItem(ushort id, bool activate, ClientId client);

    public abstract void ToggleCruise(bool activate, bool disrupted, ClientId client);

    public abstract void ToggleThrusters(bool activate, ClientId client);

    public abstract ObjectResult UseItem(ushort id, uint count, ClientId client);

    public abstract void RequestEvent(ShipRequest type, ObjectId target, ObjectId nextRing, bool noTimeout, IRequestCallback? callback);

    public abstract void RequestCancel(ShipRequest type, ObjectId target);

    public abstract ObjectResult GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, bool instant);

    public abstract void StopTradelane();

    public abstract void RequestDockCancel(DockCancelReason reason);

    public abstract void ReportLaunchComplete(ObjectId from);

    public abstract void ReportJumpInComplete(SystemId systemId);
}
