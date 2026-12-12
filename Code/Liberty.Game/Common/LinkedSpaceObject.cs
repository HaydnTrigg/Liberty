using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public abstract class LinkedSpaceObject : SpaceObject, ICommonObjectLink
{
    protected virtual void Destruct()
    {
        Link.Delete();
        IWatchable.Destruct(this);
    }

    public void Delete() => Destruct();

    public CommonObjectLink Link { get; } = new();

    public LinkedSpaceObject()
    {
        IWatchable.Construct(this);
    }

    public override int GetToughness()
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject != null)
        {
            uint rank = 0;
            Reputation.Vibe.GetRank(equippedObject.Vibe, ref rank);
            return (int)rank;
        }
        return 0;
    }

    public override GameObject? GetCommonObject()
    {
        return Link.CommonObject;
    }

    public override ref readonly Vector GetPosition()
    {
        return ref Link.CommonObject.GetPosition();
    }

    public override Vector GetVelocity()
    {
        return Link.CommonObject.GetVelocity();
    }

    public override Vector GetAngularVelocity()
    {
        return Link.CommonObject.GetAngularVelocity();
    }

    public override ref readonly Matrix3 GetOrientation()
    {
        return ref Link.CommonObject.GetOrientation();
    }

    public override ref readonly Transform GetTransform()
    {
        return ref Link.CommonObject.GetTransform();
    }

    public override int GetIndex()
    {
        return Link.CommonObject.GetIndex();
    }

    public override uint GetId()
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        return simple != null ? simple.GetId() : 0;
    }

    public override int GetGoodId(ref uint good)
    {
        Loot? loot = Loot.Cast(Link.CommonObject);
        if (loot != null)
        {
            good = GoodList.GetGoodId(loot.ContentsArchetype().GetId());
            return 0;
        }
        return -3;
    }

    public override int GetArchetypeExtents(ref Vector minimum, ref Vector maximum)
    {
        if (Link.CommonObject.GetSurfaceExtents(ref minimum, ref maximum))
        {
            return 0;
        }

        minimum.X = minimum.Y = minimum.Z = 0.0f;
        maximum.X = maximum.Y = maximum.Z = 0.0f;
        return -5;
    }

    public override int GetPhysicalRadius(ref float radius, ref Vector center)
    {
        radius = Link.CommonObject.GetPhysicalRadius(ref center);
        return 0;
    }

    public override float GetMass()
    {
        return Link.CommonObject.GetMass();
    }

    public override void GetStatus(ref float hitPoints)
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        if (simple == null)
        {
            return;
        }
        if (simple.GetObjectType() != ObjectType.TradelaneRing)
        {
            hitPoints = simple.GetRelativeHealth();
            if (hitPoints < 0.0f)
            {
                hitPoints = 0.0f;
            }
            return;
        }

        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        EquipTraverser traverser = new(EquipType.Shield);
        for (Equip? shield = equippedObject.EquipManager.Traverse(traverser); shield != null; shield = equippedObject.EquipManager.Traverse(traverser))
        {
            if (!shield.IsFunctioning())
            {
                hitPoints = 0.0f;
                break;
            }
            hitPoints = 1.0f;
        }
    }

    public override void GetStatus(ref float hitPoints, ref float maxHitPoints)
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        if (simple != null)
        {
            hitPoints = simple.GetHitPoints();
            maxHitPoints = simple.GetMaxHitPoints();
            return;
        }
    }

    public override void GetShieldStatus(ref float health)
    {
        float shield = 0.0f;
        float maxShield = 0.0f;
        int result = GetShieldStatus(ref shield, ref maxShield);
        if (result == 0)
        {
            health = maxShield > 0.0f ? shield / maxShield : 0.0f;
        }
    }

    public override int GetShieldStatus(ref float health, ref float maxHealth)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject == null)
        {
            return -3;
        }

        health = 0.0f;
        maxHealth = 0.0f;
        EquipTraverser traverser = new(EquipType.Shield);
        for (Equip? equip = equippedObject.EquipManager.Traverse(traverser); equip != null; equip = equippedObject.EquipManager.Traverse(traverser))
        {
            health += equip.GetHitPoints();
            maxHealth += equip.GetMaxHitPoints();
        }
        return 0;
    }

    public override float GetTimeToAccelerate(float throttle, float startSpeed, float endSpeed, MotionEstimate.ThrustEquipType thrust)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetTimeToAccelerate(throttle, startSpeed, endSpeed, thrust) : -1.0f;
    }

    public override float GetDistanceTraveled(float throttle, float startSpeed, float time, MotionEstimate.ThrustEquipType thrust)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetDistanceTraveled(throttle, startSpeed, time, thrust) : -1.0f;
    }

    public override float GetInitialSpeedToCoastDistance(float distance, bool cruise)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetInitialSpeedToCoastDistance(distance, cruise) : -1.0f;
    }

    public override float GetProjectedThrottle(float speed, MotionEstimate.ThrustEquipType thrust)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetProjectedThrottle(speed, thrust) : -1.0f;
    }

    public override float GetSpeed(float throttle, MotionEstimate.ThrustEquipType thrust)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetSpeed(throttle, thrust) : -1.0f;
    }

    public override float GetTimeToAccelerateAngularly(float throttleX, float throttleY, float startSpeed, float endSpeed)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetTimeToAccelerateAngularly(throttleX, throttleY, startSpeed, endSpeed) : -1.0f;
    }

    public override float GetAngularDistanceTraveled(float throttleX, float throttleY, float startSpeed, float time)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetAngularDistanceTraveled(throttleX, throttleY, startSpeed, time) : -1.0f;
    }

    public override float GetAngularDistanceTraveled(float throttleZ, float startSpeed, float time)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetAngularDistanceTraveled(throttleZ, startSpeed, time) : -1.0f;
    }

    public override float GetProjectedAxisThrottleXY(float speed)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetProjectedAxisThrottleXY(speed) : -1.0f;
    }

    public override float GetAngularSpeedXY(float throttleX, float throttleY)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetAngularSpeedXY(throttleX, throttleY) : -1.0f;
    }

    public override float GetAngularSpeedZ(float throttleZ)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetAngularSpeedZ(throttleZ) : -1.0f;
    }

    public override float GetMaxBankAngle()
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetMaxBankAngle() : 0.0f;
    }

    public override void GetThrottle(ref float throttle)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            throttle = ship.GetThrottle();
            return;
        }
    }

    public override int GetAxisThrottle(ref Vector throttle)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            throttle = ship.GetAxisThrottle();
            return 0;
        }
        return -3;
    }

    public override int GetNudgeVector(ref Vector nudge)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            nudge = ship.GetNudgeVector();
            return 0;
        }
        return -3;
    }

    public override int GetStrafeDirection(ref StrafeDirection direction)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            direction = ship.GetStrafeDirection();
            return 0;
        }
        return -3;
    }

    public override int IsCruiseActive(ref bool active)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            active = ship.IsCruiseActive();
            return 0;
        }
        return -3;
    }

    public override void IsCruiseActive(ref bool active, ref bool charging)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship == null)
        {
            return;
        }

        EngineEquip? engine = EngineEquip.Cast(ship.EquipManager.FindFirst(EquipType.Engine));
        if (engine == null)
        {
            return;
        }

        active = engine.IsCruiseEngaged();
        charging = active ? engine.GetCruiseChargeTimeElapsed() < engine.GetCruiseChargeTime() : false;
    }

    public override void AreThrustersActive(ref bool active)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            active = ship.AnyThrustersOn();
            return;
        }
    }

    public override int GetAttitudeTowards(ref float attitude, ReadOnlySpaceObject? other)
    {
        if (other == null)
        {
            return -4;
        }

        EquippedObject? otherObject = EquippedObject.Cast(other.GetCommonObject());
        EquippedObject? ownObject = EquippedObject.Cast(Link.CommonObject);
        if (otherObject != null && ownObject != null)
        {
            attitude = ownObject.AttitudeTowards(otherObject);
            return 0;
        }
        return -3;
    }

    public override int GetAttitudeTowardsSymmetrical(ref float attitude, ReadOnlySpaceObject? other, ref float otherAttitude)
    {
        if (other == null)
        {
            return -4;
        }

        EquippedObject? otherObject = EquippedObject.Cast(other.GetCommonObject());
        EquippedObject? ownObject = EquippedObject.Cast(Link.CommonObject);
        if (otherObject != null && ownObject != null)
        {
            ownObject.AttitudeTowardsSymmetrical(ref attitude, otherObject, ref otherAttitude);
            return 0;
        }
        return -3;
    }

    public override int GetTarget(ref SpaceObject? target)
    {
        switch (Link.CommonObject.ObjectClass)
        {
            case GameObject.Class.Guided:
                target = ((Guided)Link.CommonObject).GetTarget();
                return 0;
            case GameObject.Class.Ship:
                target = ((Ship)Link.CommonObject).GetTarget();
                return 0;
            default:
                return -3;
        }
    }

    public override int QueryObjectType(ref ObjectType type)
    {
        type = ObjectType.None;
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        if (simple != null)
        {
            type = simple.GetObjectType();
            return 0;
        }
        return -3;
    }

    public override void GetBase(ref uint @base)
    {
        Solar? solar = Solar.Cast(Link.CommonObject);
        if (solar != null)
        {
            @base = solar.GetBase();
            return;
        }
    }

    public override void GetDockTarget(ref uint target)
    {
        Solar? solar = Solar.Cast(Link.CommonObject);
        if (solar != null)
        {
            target = solar.GetDockTarget();
            return;
        }
    }

    public override float GetScannerInterference()
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        return simple != null ? simple.GetScannerInterference() : 0.0f;
    }

    public override bool IsDying()
    {
        return false;
    }

    public override bool IsPlayer()
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.IsPlayer() : false;
    }

    public override int GetHardpoint(string? name, ref Vector position, ref Matrix3 orientation)
    {
        return Hierarchy.HardpointPosition(Link.CommonObject.GetIndex(), name, ref position, ref orientation) ? 0 : -2;
    }

    private int FindEquipment(ref Equip? equipment, ushort id)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject == null)
        {
            return -3;
        }

        equipment = equippedObject.EquipManager.FindById(id);
        return equipment != null && !equipment.IsDestroyed() ? 0 : -2;
    }

    public override int FindEquipment(global::System.Span<ushort> ids, uint maxIds, EquipType types)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject == null)
        {
            return -3;
        }

        uint count = 0;
        EquipTraverser traverser = new(types);
        for (Equip? equip = equippedObject.EquipManager.Traverse(traverser); equip != null && count < maxIds;
            equip = equippedObject.EquipManager.Traverse(traverser))
        {
            ids[(int)count++] = equip.GetId();
        }
        if (count < maxIds)
        {
            ids[(int)count] = SubObjectIds.None;
        }
        return 0;
    }

    public override int GetEquipmentStatus(EquipStatus status, ushort id)
    {
        Equip? equip = null;
        int result = FindEquipment(ref equip, id);
        if (result == 0)
        {
            equip.GetStatus(status);
        }
        return result;
    }

    public override void GetTargetLeadFirePosition(ushort gun, ref Vector position)
    {
        Equip? equip = null;
        int result = FindEquipment(ref equip, gun);
        if (result != 0)
        {
            return;
        }
        if (equip.GetType() != EquipType.Gun)
        {
            return;
        }
        ((GunEquip)equip).ComputeTargetLeadPosition(ref position);
    }

    public override void IsPointingAt(ref bool pointing, ushort gun, float tolerance)
    {
        Equip? equip = null;
        int result = FindEquipment(ref equip, gun);
        if (result != 0)
        {
            return;
        }
        if (equip.GetType() != EquipType.Gun)
        {
            return;
        }
        pointing = ((GunEquip)equip).CanSeeTargetObject(tolerance);
    }

    public override void CanPointAt(ref bool can, ushort gun, in Vector position, float tolerance)
    {
        Equip? equip = null;
        int result = FindEquipment(ref equip, gun);
        if (result != 0)
        {
            return;
        }
        if (equip.GetType() != EquipType.Gun)
        {
            return;
        }
        can = ((GunEquip)equip).CanPointAt(position, tolerance);
    }

    public override void GetSubtarget(ref ushort subObjectId)
    {
        switch (Link.CommonObject.ObjectClass)
        {
            case GameObject.Class.Guided:
                subObjectId = ((Guided)Link.CommonObject).GetSubTarget();
                return;
            case GameObject.Class.Ship:
                subObjectId = ((Ship)Link.CommonObject).GetSubTarget();
                return;
            default:
                return;
        }
    }

    public override void GetFormationOffset(ref Vector offset)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            offset = ship.FormationOffset;
            return;
        }
    }

    public override void GetFormationLeader(ref SpaceObject? leader)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            leader = (SpaceObject?)ship.FormationLeader.Watched;
            return;
        }
    }

    public override Vector GetCenterOfMass()
    {
        return Link.CommonObject.GetCenterOfMass();
    }

    public override int GetSubObjectCenterOfMass(ushort subObjectId, ref Vector center)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject != null)
        {
            return equippedObject.GetSubObjectCenterOfMass(subObjectId, ref center) ? 0 : -2;
        }
        return -3;
    }

    public override bool IsTargetable()
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        return simple != null ? simple.IsTargetable() : false;
    }

    public override int GetScanlist(ref ScanList? list, ObjectType types, bool all)
    {
        list = null;

        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject == null)
        {
            return -3;
        }
        ScannerEquip? scanner = (ScannerEquip?)equippedObject.EquipManager.FindFirst(EquipType.Scanner);
        if (scanner == null)
        {
            return -2;
        }

        if (!all)
        {
            scanner.ClearCache();
        }
        scanner.ScanForTypes(types);
        list = scanner.ScanList;
        return 0;
    }

    public override int GetEquipmentValue(EquipmentValue value, ushort id, EquipmentValueType type, float time)
    {
        Equip? equip = null;
        int result = FindEquipment(ref equip, id);
        if (result != 0)
        {
            return result;
        }

        result = -3;
        switch (equip.GetType())
        {
            case EquipType.Gun:
            {
                GunEquip gun = (GunEquip)equip;
                result = 0;
                switch (type)
                {
                    case EquipmentValueType.Power:
                        value.AsFloat = gun.GetPowerDrawPerFire();
                        break;
                    case EquipmentValueType.HullDamage:
                        value.AsFloat = gun.GetProjectilesPerFire() * gun.MunitionArchetype().HullDamage;
                        break;
                    case EquipmentValueType.RefireDelay:
                        value.AsFloat = gun.GunArchetype().RefireDelay;
                        break;
                    case EquipmentValueType.AmmoCount:
                        value.AsInt = gun.GetAmmoCount();
                        break;
                    case EquipmentValueType.Range:
                        value.AsFloat = gun.GetMunitionRange();
                        break;
                    case EquipmentValueType.MunitionKind:
                        if (gun.MunitionArchetype().CruiseDisruptor == true)
                        {
                            value.AsInt = 3;
                        }
                        else if (gun.MunitionArchetype().HardpointType == HardpointType.Torpedo)
                        {
                            value.AsInt = 2;
                        }
                        else
                        {
                            value.AsInt = gun.MunitionArchetype().Seeker != Archetype.Munition.SeekerType.None ? 1 : 0;
                        }
                        break;
                    case EquipmentValueType.MuzzleVelocity:
                        value.AsFloat = gun.GunArchetype().MuzzleVelocity;
                        break;
                    case EquipmentValueType.AutoTurret:
                        value.AsBool = gun.GunArchetype().AutoTurret;
                        break;
                    case EquipmentValueType.Seeking:
                        value.AsBool = gun.MunitionArchetype().Seeker != Archetype.Munition.SeekerType.None;
                        break;
                    case EquipmentValueType.TargetId:
                    {
                        SimpleObject? target = null;
                        ushort subObjectId = 0;
                        gun.GetTarget(ref target, ref subObjectId);
                        value.AsUInt = target != null ? target.GetId() : 0;
                        break;
                    }
                    default:
                        result = -3;
                        break;
                }
                break;
            }

            case EquipType.Thruster:
                if (type == EquipmentValueType.Power)
                {
                    value.AsFloat = ((ThrusterEquip)equip).GetPowerDraw();
                    result = 0;
                }
                break;

            case EquipType.Engine:
                if (type == EquipmentValueType.Power)
                {
                    float throttle = global::System.Math.Max(-1.0f, global::System.Math.Min(1.0f, time));
                    if (throttle != time)
                    {
                        return -4;
                    }
                    value.AsFloat = ((EngineEquip)equip).GetPowerDraw(throttle);
                    result = 0;
                }
                break;

            case EquipType.Power:
                if (type == EquipmentValueType.Power)
                {
                    value.AsFloat = ((PowerEquip)equip).GetChargeRate();
                    result = 0;
                }
                else if (type == EquipmentValueType.Capacity)
                {
                    value.AsFloat = ((PowerEquip)equip).GetCapacity();
                    result = 0;
                }
                break;

            case EquipType.Scanner:
                if (type == EquipmentValueType.Range)
                {
                    value.AsFloat = ((ScannerEquip)equip).GetRadarRange();
                    result = 0;
                }
                else if (type == EquipmentValueType.CargoScanRange)
                {
                    value.AsFloat = ((ScannerEquip)equip).ScannerArchetype().CargoScanRange;
                    result = 0;
                }
                break;

            case EquipType.Tractor:
                if (type == EquipmentValueType.Range)
                {
                    value.AsFloat = ((TractorEquip)equip).GetRange();
                    result = 0;
                }
                break;
        }
        return result;
    }

    public override bool HasDockHardpoints()
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject == null)
        {
            return false;
        }

        foreach (Archetype.DockHardpointInfo dock in equippedObject.EquippedArchetype().DockInfo)
        {
            if (dock.Type == (int)TerminalType.Berth || dock.Type == (int)TerminalType.Ring || dock.Type == (int)TerminalType.Jump)
            {
                return true;
            }
        }
        return false;
    }

    public override void GetDockHardpoints(int index, ref TerminalType type, ref Transform dock, ref Transform firstApproach, ref Transform secondApproach, ref float radius)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject == null)
        {
            return;
        }

        Archetype.EquippedObject? equippedArchetype = equippedObject.EquippedArchetype();
        if (!equippedArchetype.DockTerminalValid(index))
        {
            return;
        }

        Archetype.DockHardpointInfo dockInfo = equippedArchetype.DockInfo[index];
        type = (TerminalType)dockInfo.Type;
        radius = dockInfo.Radius;

        string hardpoint = dockInfo.Hardpoint.GetString();
        if (GetHardpoint(hardpoint, ref dock.Translation, ref dock.Orientation) != 0 ||
            hardpoint.IndexOf("hpdockmount", global::System.StringComparison.Ordinal) < 0)
        {
            GameLog.Warning("station hardpoint in file must be misnamed");
            return;
        }

        char letter = hardpoint[^1];
        string name;

        name = $"hpdockpoint{letter}01";
        if (GetHardpoint(name, ref firstApproach.Translation, ref firstApproach.Orientation) != 0)
        {
            firstApproach = dock;
        }

        name = $"hpdockpoint{letter}02";
        if (GetHardpoint(name, ref secondApproach.Translation, ref secondApproach.Orientation) != 0)
        {
            secondApproach = dock;
        }
    }

    public override void EnumerateCargo(ReadOnlySpaceObject.CargoEnumerator? enumerator)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject == null)
        {
            return;
        }

        EquipTraverser traverser = new(EquipType.Cargo);
        for (Equip? equip = equippedObject.EquipManager.Traverse(traverser); equip != null; equip = equippedObject.EquipManager.Traverse(traverser))
        {
            if (!enumerator.Cargo(equip.GetId(), equip.GetArchetype(), ((CargoEquip)equip).GetCount()))
            {
                break;
            }
        }
    }

    public override int ScanCargo(SpaceObject? scannerTarget, EquipmentItemVector cargo)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject == null)
        {
            return -3;
        }

        ScannerEquip? scanner = (ScannerEquip?)equippedObject.EquipManager.FindFirst(EquipType.Scanner);
        EquippedObject? other = EquippedObject.Cast(scannerTarget.GetCommonObject());
        if (scanner != null && other != null && (int)scanner.ScanCargo(other) == 2)
        {
            cargo.CopyItems(scanner.ScannedCargo);
            return 0;
        }
        return -3;
    }

    public override int GetLaneDirection(in Transform transform, ref bool forward)
    {
        Solar? solar = Solar.Cast(Link.CommonObject);
        if (solar == null || !solar.IsLaneRing())
        {
            return -4;
        }

        float radius = 0;
        Vector center = default;
        if (GetPhysicalRadius(ref radius, ref center) != 0)
        {
            center = GetPosition();
        }
        forward = Vector.Dot(center - transform.Translation, GetOrientation().GetK()) < 0.0f;
        return 0;
    }

    public override void GetRingSide(in Transform transform, ref bool side)
    {
        Solar? solar = Solar.Cast(Link.CommonObject);
        if (solar == null || !solar.IsLaneRing())
        {
            return;
        }

        Vector axis = GetOrientation().GetK();
        side = Vector.Dot(transform.Translation - GetPosition(), axis) > 0.0f;
    }

    public override int TraverseRings(ref uint ring, bool forward)
    {
        Solar? solar = Solar.Cast(Link.CommonObject);
        if (solar == null || !solar.IsLaneRing())
        {
            return -4;
        }

        ring = forward ? solar.NextRing : solar.PreviousRing;
        return (ring & 0x3FFFFFFF) != 0 ? 0 : -2;
    }

    public override void IsUsingTradelane(ref bool usingLane)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        usingLane = ship != null ? ship.IsUsingTradelane() : false;
    }

    public override int GetLaneStart(ReadOnlySpaceObject? lane, ref ReadOnlySpaceObject? start, ref Vector position, ref Vector direction)
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        if (simple == null)
        {
            return -3;
        }
        return LaneAction.GetLaneStart(this, lane, ref start, ref position, ref direction, simple.ObjectDatabase);
    }

    public override void GetFollowOffset(ref Vector offset)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            offset = ship.GetFollowOffset();
        }
    }

    public override void GetFollowLeader(ref SpaceObject? leader)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        if (ship != null)
        {
            leader = ship.GetFollowLeader();
        }
    }

    public override bool GenerateFollowOffset(ReadOnlySpaceObject? leader, ref Transform offset)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GenerateFollowOffset(leader, ref offset) : false;
    }

    public override int GetBehaviorId()
    {
        EquippedObject? equippedObject = EquippedObject.Cast(Link.CommonObject);
        if (equippedObject == null)
        {
            return -1;
        }

        BehaviorManager? manager = equippedObject.GetBehaviorInterface();
        if (manager != null)
        {
            return manager.CurrentBehavior;
        }
        return equippedObject.OwnBehavior.ToInt();
    }

    public override int GetFormationFollowers(global::System.Span<SpaceObject?> followers, uint maxFollowers)
    {
        Ship? ship = Ship.Cast(Link.CommonObject);
        return ship != null ? ship.GetFormationFollowers(followers, maxFollowers) : 0;
    }

    public override void GetAtmosphereRange(ref float range)
    {
        Solar? solar = Solar.Cast(Link.CommonObject);
        if (solar != null)
        {
            range = solar.GetAtmosphereRange();
            return;
        }
    }
}
