using System;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public abstract class ReadOnlySpaceObject
{
    public abstract class CargoEnumerator
    {
        public abstract bool Cargo(ushort id, Archetype.Equipment archetype, uint count);
    }

    public abstract class SubtargetEnumerator
    {
    }

    public abstract ref readonly Vector GetPosition();

    public abstract Vector GetVelocity();

    public abstract Vector GetAngularVelocity();

    public abstract ref readonly Matrix3 GetOrientation();

    public abstract ref readonly Transform GetTransform();

    public abstract Vector GetCenterOfMass();

    public abstract ObjectResult GetSubObjectCenterOfMass(ushort subObjectId, ref Vector center);

    public abstract int GetIndex();

    public abstract ObjectId GetId();

    public abstract ObjectResult GetArchetypeExtents(ref Vector minimum, ref Vector maximum);

    public abstract ObjectResult GetPhysicalRadius(ref float radius, ref Vector center);

    public abstract float GetMass();

    public abstract bool IsTargetable();

    public abstract bool IsDying();

    public abstract void GetStatus(ref float hitPoints);

    public abstract void GetStatus(ref float hitPoints, ref float maxHitPoints);

    public abstract void GetShieldStatus(ref float health);

    public abstract ObjectResult GetShieldStatus(ref float health, ref float maxHealth);

    public abstract void GetThrottle(ref float throttle);

    public abstract ObjectResult GetAxisThrottle(ref Vector throttle);

    public abstract ObjectResult GetNudgeVector(ref Vector nudge);

    public abstract ObjectResult GetStrafeDirection(ref StrafeDirection direction);

    public abstract ObjectResult IsCruiseActive(ref bool active);

    public abstract void IsCruiseActive(ref bool active, ref bool charging);

    public abstract void AreThrustersActive(ref bool active);

    public abstract ObjectResult GetAttitudeTowards(ref float attitude, ReadOnlySpaceObject? other);

    public abstract ObjectResult GetAttitudeTowardsSymmetrical(ref float attitude, ReadOnlySpaceObject? other, ref float otherAttitude);

    public abstract ObjectResult GetTarget(ref SpaceObject? target);

    public abstract void GetSubtarget(ref ushort subObjectId);

    public abstract ObjectResult QueryObjectType(ref ObjectType type);

    public abstract void GetBase(ref BaseId @base);

    public abstract void GetDockTarget(ref BaseId target);

    public abstract float GetScannerInterference();

    public abstract void EnumerateCargo(ReadOnlySpaceObject.CargoEnumerator enumerator);

    public abstract void GetFormationOffset(ref Vector offset);

    public abstract void GetFormationLeader(ref SpaceObject? leader);

    public abstract void GetFollowOffset(ref Vector offset);

    public abstract void GetFollowLeader(ref SpaceObject? leader);

    public abstract bool IsPlayer();

    public abstract ObjectResult GetHardpoint(string? name, ref Vector position, ref Matrix3 orientation);

    public ObjectResult GetHardpoint(string? name, ref Vector position)
    {
        Matrix3 orientation = default;
        return GetHardpoint(name, ref position, ref orientation);
    }

    public abstract bool HasDockHardpoints();

    public abstract void GetDockHardpoints(int index, ref TerminalType type, ref Transform dock, ref Transform firstApproach, ref Transform secondApproach, ref float radius);

    public abstract float GetTimeToAccelerate(float throttle, float startSpeed, float endSpeed, MotionEstimate.ThrustEquipType thrust);

    public abstract float GetDistanceTraveled(float throttle, float startSpeed, float time, MotionEstimate.ThrustEquipType thrust);

    public abstract float GetProjectedThrottle(float speed, MotionEstimate.ThrustEquipType thrust);

    public abstract float GetSpeed(float throttle, MotionEstimate.ThrustEquipType thrust);

    public abstract float GetInitialSpeedToCoastDistance(float distance, bool cruise);

    public abstract float GetTimeToAccelerateAngularly(float throttleX, float throttleY, float startSpeed, float endSpeed);

    public abstract float GetAngularDistanceTraveled(float throttleX, float throttleY, float startSpeed, float time);

    public abstract float GetAngularDistanceTraveled(float throttleZ, float startSpeed, float time);

    public abstract float GetAngularSpeedXY(float throttleX, float throttleY);

    public abstract float GetAngularSpeedZ(float throttleZ);

    public abstract float GetProjectedAxisThrottleXY(float speed);

    public abstract float GetMaxBankAngle();

    public abstract ObjectResult GetScanlist(ref ScanList? list, ObjectTypeSet types, bool all);

    public abstract void GetTargetLeadFirePosition(ushort gun, ref Vector position);

    public abstract void IsPointingAt(ref bool pointing, ushort gun, float tolerance);

    public abstract void CanPointAt(ref bool can, ushort gun, in Vector position, float tolerance);

    public abstract ObjectResult FindEquipment(global::System.Span<ushort> ids, uint maxIds, EquipType types);

    public abstract ObjectResult GetEquipmentStatus(EquipStatus status, ushort id);

    public abstract ObjectResult GetEquipmentValue(EquipmentValue value, ushort id, EquipmentValueType type, float time);

    public abstract ObjectResult ScanCargo(SpaceObject scanner, EquipmentItemVector cargo);

    public abstract ObjectResult GetLaneDirection(in Transform transform, ref bool forward);

    public abstract void GetRingSide(in Transform transform, ref bool side);

    public abstract ObjectResult TraverseRings(ref ObjectId ring, bool forward);

    public abstract void IsUsingTradelane(ref bool usingLane);

    public abstract ObjectResult GetLaneStart(ReadOnlySpaceObject? lane, ref ReadOnlySpaceObject? start, ref Vector position, ref Vector direction);

    public abstract bool GenerateFollowOffset(ReadOnlySpaceObject? leader, ref Transform offset);

    public abstract void GetAtmosphereRange(ref float range);

    public abstract int GetToughness();

    public abstract BehaviorType GetBehaviorId();

    public abstract int GetFormationFollowers(global::System.Span<SpaceObject?> followers, uint maxFollowers);

    public abstract GameObject? GetCommonObject();

    public GameObject RequiredCommonObject => GetCommonObject() ?? throw new InvalidOperationException("The space object is linked to no game object.");
}
