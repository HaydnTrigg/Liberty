using System.Collections.Generic;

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

    public abstract void AddFollowFollower(SpaceObject? follower);

    public abstract void RemoveFollowFollower(SpaceObject? follower);

    public abstract void FireWeapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, int client);

    public abstract void JettisonCargo(ushort id, uint count, uint client);

    public abstract void TractorObjects(ushort tractor, List<SpaceObject> objects, int client);

    public abstract int TractorSingle(ushort tractor, SpaceObject? @object, int client);

    public abstract void SetGunTarget(ushort gun, SpaceObject? target, ushort subObjectId, int client);

    public abstract void SetTarget(SpaceObject? target, ushort subObjectId, int client);

    public abstract void ToggleItem(ushort id, bool activate, int client);

    public abstract void ToggleCruise(bool activate, bool disrupted, int client);

    public abstract void ToggleThrusters(bool activate, int client);

    public abstract int UseItem(ushort id, uint count, int client);

    public abstract void RequestEvent(uint type, uint target, uint argument, bool noTimeout, IRequestCallback? callback);

    public abstract void RequestCancel(uint type, uint target, uint argument);

    public abstract int GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, bool instant);

    public abstract void StopTradelane();

    public abstract void RequestDockCancel(uint reason);

    public abstract void ReportLaunchComplete(uint baseId);

    public abstract void ReportJumpInComplete(uint systemId);
}
