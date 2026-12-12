namespace Liberty.Game.Common;

public abstract class ReadOnlySpaceObject
{
    public abstract class CargoEnumerator
    {
        public abstract bool Cargo(ushort id, Archetype.Equipment? archetype, uint count);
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

    public abstract int GetSubObjectCenterOfMass(ushort subObjectId, ref Vector center);

    public abstract int GetIndex();

    public abstract uint GetId();

    public abstract int GetGoodId(ref uint good);

    public abstract int GetArchetypeExtents(ref Vector minimum, ref Vector maximum);

    public abstract int GetPhysicalRadius(ref float radius, ref Vector center);

    public abstract float GetMass();

    public abstract bool IsTargetable();

    public abstract bool IsDying();

    public abstract void GetStatus(ref float hitPoints);

    public abstract void GetStatus(ref float hitPoints, ref float maxHitPoints);

    public abstract void GetShieldStatus(ref float health);

    public abstract int GetShieldStatus(ref float health, ref float maxHealth);

    public abstract void GetThrottle(ref float throttle);

    public abstract int GetAxisThrottle(ref Vector throttle);

    public abstract int GetNudgeVector(ref Vector nudge);

    public abstract int GetStrafeDirection(ref StrafeDirection direction);

    public abstract int IsCruiseActive(ref bool active);

    public abstract void IsCruiseActive(ref bool active, ref bool charging);

    public abstract void AreThrustersActive(ref bool active);

    public abstract int GetAttitudeTowards(ref float attitude, ReadOnlySpaceObject? other);

    public abstract int GetAttitudeTowardsSymmetrical(ref float attitude, ReadOnlySpaceObject? other, ref float otherAttitude);

    public abstract int GetTarget(ref SpaceObject? target);

    public abstract void GetSubtarget(ref ushort subObjectId);

    public abstract int QueryObjectType(ref ObjectType type);

    public abstract void GetBase(ref uint @base);

    public abstract void GetDockTarget(ref uint target);

    public abstract float GetScannerInterference();

    public abstract void EnumerateCargo(ReadOnlySpaceObject.CargoEnumerator? enumerator);

    public abstract void GetFormationOffset(ref Vector offset);

    public abstract void GetFormationLeader(ref SpaceObject? leader);

    public abstract void GetFollowOffset(ref Vector offset);

    public abstract void GetFollowLeader(ref SpaceObject? leader);

    public abstract bool IsPlayer();

    public abstract int GetHardpoint(string? name, ref Vector position, ref Matrix3 orientation);

    public int GetHardpoint(string? name, ref Vector position)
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

    public abstract int GetScanlist(ref ScanList? list, ObjectType types, bool all);

    public abstract void GetTargetLeadFirePosition(ushort gun, ref Vector position);

    public abstract void IsPointingAt(ref bool pointing, ushort gun, float tolerance);

    public abstract void CanPointAt(ref bool can, ushort gun, in Vector position, float tolerance);

    public abstract int FindEquipment(global::System.Span<ushort> ids, uint maxIds, EquipType types);

    public abstract int GetEquipmentStatus(EquipStatus status, ushort id);

    public abstract int GetEquipmentValue(EquipmentValue value, ushort id, EquipmentValueType type, float time);

    public abstract int ScanCargo(SpaceObject? scanner, EquipmentItemVector cargo);

    public abstract int GetLaneDirection(in Transform transform, ref bool forward);

    public abstract void GetRingSide(in Transform transform, ref bool side);

    public abstract int TraverseRings(ref uint ring, bool forward);

    public abstract void IsUsingTradelane(ref bool usingLane);

    public abstract int GetLaneStart(ReadOnlySpaceObject? lane, ref ReadOnlySpaceObject? start, ref Vector position, ref Vector direction);

    public abstract bool GenerateFollowOffset(ReadOnlySpaceObject? leader, ref Transform offset);

    public abstract void GetAtmosphereRange(ref float range);

    public abstract int GetToughness();

    public abstract int GetBehaviorId();

    public abstract int GetFormationFollowers(global::System.Span<SpaceObject?> followers, uint maxFollowers);

    public abstract GameObject? GetCommonObject();
}
