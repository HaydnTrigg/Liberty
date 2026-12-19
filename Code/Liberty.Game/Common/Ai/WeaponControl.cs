using System;

namespace Liberty.Game.Common.Ai;

public class WeaponControl
{
    public const int MaxSlots = 16;

    public const int MaxWeapons = 64;

    public readonly PilotState Pilot;
    public Watcher<SpaceObject> Target = new();
    public ObjectType TargetType;
    public Vector AimOffset;
    public float AimTime;
    public float TargetCruiseTime;
    public RandomTimer TurretTimer = new();
    public WeaponInfo[] Guns = Arrays.New<WeaponInfo>(MaxWeapons);
    public int GunCount;
    public WeaponInfo[] Mines = Arrays.New<WeaponInfo>(MaxWeapons);
    public int MineCount;
    public float GunFireIntervalTime;
    public float GunFireIntervalVariancePercent;
    public float AutoTurretIntervalTime;
    public float GunFireBurstIntervalTime;
    public float GunFireBurstIntervalVariancePercent;
    public float GunFireNoBurstIntervalTime;
    public float AutoTurretBurstIntervalTime;
    public float AutoTurretNoBurstIntervalTime;
    public float AutoTurretBurstIntervalVariancePercent;
    public float MissileLaunchIntervalTime;
    public float MissileLaunchIntervalVariancePercent;
    public float MissileLaunchConeAngle;
    public float MissileLaunchRange;
    public float MineLaunchConeAngle;
    public float TimeSinceMineCheck;
    public bool EnemyBehind;
    public float GunFireAccuracyConeAngle;
    public float GunRange;
    public bool FireMultiple;
    public float UnguidedConeAngle;
    public bool Enabled;
    public FireSlot[] Slots = Arrays.New<FireSlot>(MaxSlots);
    private readonly PhysicsSystem.RayHit[] _blockHits = Arrays.New<PhysicsSystem.RayHit>(8);

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public WeaponControl(PilotState pilot)
    {
        Pilot = pilot;
        Enabled = true;
        TimeSinceMineCheck = BehaviorManager.RandomPhase(MineCheckInterval);
        Target.Set(null);
        TargetType = ObjectType.None;
        TargetCruiseTime = 0.0f;
        GunCount = 0;
        FireMultiple = false;
        GunFireIntervalTime = 0.5f;
        AutoTurretIntervalTime = 0.5f;
        GunFireIntervalVariancePercent = 0.2f;
        GunFireBurstIntervalTime = 4.0f;
        GunFireBurstIntervalVariancePercent = 0.3f;
        GunFireNoBurstIntervalTime = 2.0f;
        AutoTurretBurstIntervalTime = 4.0f;
        AutoTurretBurstIntervalVariancePercent = 0.3f;
        AutoTurretNoBurstIntervalTime = 2.0f;
        UnguidedConeAngle = MathConstants.Pi / 32.0f;
        AimTime = 0.0f;
        MissileLaunchIntervalTime = 3.0f;
        MissileLaunchIntervalVariancePercent = 0.5f;
        MissileLaunchConeAngle = MathConstants.Pi;
        MineLaunchConeAngle = MathConstants.Pi / 8.0f;
        GunFireAccuracyConeAngle = 0.05f;
        GunRange = 1100.0f;
        MissileLaunchRange = 800.0f;
    }

    public void Initialize()
    {
        GunCount = 0;
        FindWeapons();
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            RandomizeFireIntervals(Guns[gunIndex]);
        }
        TurretTimer.Start(TurretPeriod);
    }

    public void RandomizeFireIntervals(WeaponInfo weapon)
    {
        switch (weapon.Kind)
        {
            case WeaponKind.Gun:
                if (weapon.AutoTurret)
                {
                    weapon.Interval = AutoTurretBurstIntervalTime + GameRandom.NextSingle(-AutoTurretBurstIntervalVariancePercent,
                        AutoTurretBurstIntervalVariancePercent) * AutoTurretBurstIntervalTime;
                    weapon.Burst = AutoTurretNoBurstIntervalTime + GameRandom.NextSingle(-AutoTurretBurstIntervalVariancePercent,
                        AutoTurretBurstIntervalVariancePercent) * AutoTurretNoBurstIntervalTime;
                    weapon.Cycle = (GameRandom.NextSingle() * 0.5f + 0.75f) * AutoTurretIntervalTime;
                }
                else
                {
                    weapon.Interval = GunFireBurstIntervalTime + GameRandom.NextSingle(-GunFireBurstIntervalVariancePercent,
                        GunFireBurstIntervalVariancePercent) * GunFireBurstIntervalTime;
                    weapon.Burst = GunFireNoBurstIntervalTime + GameRandom.NextSingle(-GunFireBurstIntervalVariancePercent,
                        GunFireBurstIntervalVariancePercent) * GunFireNoBurstIntervalTime;
                    weapon.Cycle = GunFireIntervalTime + GameRandom.NextSingle(-GunFireIntervalVariancePercent,
                        GunFireIntervalVariancePercent) * GunFireIntervalTime;
                }
                break;

            case WeaponKind.MissileLauncher:
                weapon.Cycle = MissileLaunchIntervalTime + GameRandom.NextSingle(-MissileLaunchIntervalVariancePercent,
                    MissileLaunchIntervalVariancePercent) * MissileLaunchIntervalTime;
                break;

            case WeaponKind.CruiseDisruptor:
                weapon.Cycle = Pilot.Personality.Missile.AntiCruiseMissileIntervalTime;
                break;

            case WeaponKind.TorpedoLauncher:
            case WeaponKind.MineDropper:
                weapon.Interval = 0.0f;
                weapon.Burst = 0.0f;
                weapon.Cycle = (GameRandom.NextSingle() * 0.4f + 0.8f) * MissileLaunchIntervalTime;
                break;
        }
        weapon.Timer = GameRandom.NextSingle(-weapon.Cycle, 0.0f);
    }

    public uint InitializeWeapons(ushort[]? ids, int capacity, WeaponInfo[]? weapons, bool mineDroppers)
    {
        if (ids == null || weapons == null)
        {
            return 0;
        }

        uint count = 0;
        for (; (int)count < capacity && ids[count] != SubObjectIds.None; count++)
        {
            weapons[count].Id = ids[count];
            weapons[count].AutoTurret = false;
            weapons[count].Kind = WeaponKind.Unknown;
        }

        SpaceObject ship = Pilot.RequiredShip;
        for (uint weaponIndex = 0; weaponIndex < count; weaponIndex++)
        {
            WeaponInfo weapon = weapons[weaponIndex];
            EquipmentValue value = new EquipmentValue();
            if (mineDroppers)
            {
                weapon.Kind = WeaponKind.MineDropper;
            }
            else if (ship.GetEquipmentValue(ref value, weapon.Id, EquipmentValueType.MunitionKind, 0.0f) == ObjectResult.Ok)
            {
                switch (value.AsMunitionKind)
                {
                    case MunitionKind.Other:
                        weapon.Kind = WeaponKind.Gun;
                        break;

                    case MunitionKind.Seeking:
                        weapon.Kind = WeaponKind.MissileLauncher;
                        break;

                    case MunitionKind.Torpedo:
                        weapon.Kind = WeaponKind.TorpedoLauncher;
                        break;

                    case MunitionKind.CruiseDisruptor:
                        weapon.Kind = WeaponKind.CruiseDisruptor;
                        break;
                }
            }
            if (ship.GetEquipmentValue(ref value, weapon.Id, EquipmentValueType.AutoTurret, 0.0f) == ObjectResult.Ok && value.AsBool)
            {
                weapon.AutoTurret = true;
            }
            if (ship.GetEquipmentValue(ref value, weapon.Id, EquipmentValueType.Seeking, 0.0f) == ObjectResult.Ok)
            {
                weapon.Seeker = value.AsBool;
            }
            EquipStatus status = new EquipStatus();
            if (ship.GetEquipmentStatus(ref status, weapon.Id) == ObjectResult.Ok && !ship.IsPlayer() && !status.Active)
            {
                ship.ToggleItem(ids[weaponIndex], true, ClientId.Local);
            }
        }
        return count;
    }

    public void FindWeapons()
    {
        if (Pilot.Ship.Get() == null)
        {
            return;
        }

        ushort[] gunIds = new ushort[MaxWeapons];
        GunCount = 0;
        if (Pilot.RequiredShip.FindEquipment(gunIds, MaxWeapons, EquipType.Gun) == ObjectResult.Ok)
        {
            GunCount = (int)InitializeWeapons(gunIds, MaxWeapons, Guns, false);
        }

        ushort[] mineIds = new ushort[MaxWeapons];
        MineCount = 0;
        if (Pilot.RequiredShip.FindEquipment(mineIds, MaxWeapons, EquipType.MineDropper) == ObjectResult.Ok)
        {
            MineCount = (int)InitializeWeapons(mineIds, MaxWeapons, Mines, true);
        }
    }

    public void EnableShield(bool enable)
    {
        if (Pilot.Ship.Get() == null)
        {
            return;
        }
        ushort shield = SubObjectIds.None;
        if (Pilot.RequiredShip.FindEquipment(new Span<ushort>(ref shield), 1, EquipType.Shield) == ObjectResult.Ok)
        {
            Pilot.RequiredShip.ToggleItem(shield, enable, ClientId.Local);
        }
    }

    public bool SetTarget(SpaceObject? newTarget)
    {
        if (newTarget == null)
        {
            return false;
        }
        if (newTarget != Target.Get())
        {
            Target.Set(newTarget);
            TargetType = ObjectType.None;
            newTarget.QueryObjectType(ref TargetType);
            Pilot.RequiredShip.SetTarget(Target.Get(), SubObjectIds.None, ClientId.Local);
            if (!Pilot.RequiredShip.IsPlayer())
            {
                for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
                {
                    Pilot.RequiredShip.SetGunTarget(Guns[gunIndex].Id, newTarget, SubObjectIds.None, ClientId.Local);
                }
            }
        }
        return true;
    }

    public void ClearGunTargets()
    {
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            Pilot.RequiredShip.SetGunTarget(Guns[gunIndex].Id, null, SubObjectIds.None, ClientId.Local);
        }
    }

    public void UpdateTurrets(float deltaTime)
    {
        if (!TurretTimer.Update(deltaTime))
        {
            return;
        }

        ushort subtarget = SubObjectIds.None;
        float range = GunRange * 1.2f;
        float rangeSquared = range * range;
        SpaceObject? playerTarget = null;
        if (Pilot.OwnShip.IsPlayer())
        {
            playerTarget = Pilot.OwnShip.GetTarget();
            if (playerTarget != null)
            {
                subtarget = Pilot.OwnShip.GetSubtarget();
            }
        }

        bool notDockingOrTradelaneRing = Pilot.OwnShip.GetObjectType() is not (ObjectType.DockingRing or ObjectType.TradelaneRing);
        bool hostile = false;
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            WeaponInfo gun = Guns[gunIndex];
            if (!gun.AutoTurret)
            {
                continue;
            }

            float closestDistanceSquared = float.MaxValue;
            SpaceObject? closestHostile = null;
            foreach (ShipInfo other in Pilot.Surroundings.GetShips())
            {
                if (!Pilot.Targets.InAttackOrder(other))
                {
                    continue;
                }
                LauncherEquip? launcher = FindLauncher(Pilot.RequiredShip, gun.Id);
                if (launcher == null)
                {
                    continue;
                }

                Vector barrel = launcher.GetBarrelWorldPosition(0);
                float distanceSquared = (other.Ship.GetPosition() - barrel).MagnitudeSquared();
                Ship? ship = Ship.Cast(other.Ship.GetCommonObject());
                BehaviorManager? manager;
                if (ship != null && (manager = ship.GetBehaviorInterface()) != null && manager.CreationType == NpcCreationType.Mission && !notDockingOrTradelaneRing)
                {
                    continue;
                }

                if (other.GetMyAttitude() <= Reputation.HostileReputation)
                {
                    hostile = true;
                    if (distanceSquared > rangeSquared)
                    {
                        continue;
                    }
                    bool pointing = false;
                    Pilot.RequiredShip.CanPointAt(ref pointing, gun.Id, other.Ship.GetPosition(), 0.3f);
                    if (pointing && distanceSquared < closestDistanceSquared)
                    {
                        closestDistanceSquared = distanceSquared;
                        closestHostile = other.Ship;
                    }
                }
            }
            Pilot.RequiredShip.SetGunTarget(gun.Id, closestHostile, closestHostile == playerTarget ? subtarget : SubObjectIds.None, ClientId.Local);
        }
        if (!Pilot.OwnShip.GetObjectType().IsShip)
        {
            Pilot.Targets.SetMode(hostile ? CombatState.Attacking : CombatState.NoTarget);
        }
    }

    public void FireTurrets()
    {
        if (!Enabled || Pilot.Targets.Mode != CombatState.Attacking)
        {
            return;
        }

        float cone = Pilot.OwnShip.IsPlayer() ? 0.0f : GunFireAccuracyConeAngle;
        bool fire = Pilot.Surroundings.FireGuns.Active;
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            WeaponInfo gun = Guns[gunIndex];
            if (!(((gun.Timer >= 0.0f && gun.Ready) || fire) && gun.AutoTurret))
            {
                continue;
            }
            EquipmentValue value = new EquipmentValue();
            if (Pilot.RequiredShip.GetEquipmentValue(ref value, gun.Id, EquipmentValueType.TargetId, 0.0f) != ObjectResult.Ok ||
                !value.AsObjectId.IsValid)
            {
                continue;
            }
            SpaceObject? gunTarget = Pilot.Manager.RequiredDatabase.FindObject(value.AsObjectId);
            if (gunTarget != null && CanFire(gun.Id, gunTarget, GunRange) == GunFireCheck.CanFire)
            {
                bool pointing = false;
                Pilot.RequiredShip.IsPointingAt(ref pointing, gun.Id, PointingTolerance);
                if (pointing)
                {
                    Vector aim = GetAim(gunTarget, true, cone, gun.Id);
                    Pilot.RequiredShip.FireWeapons(new ReadOnlySpan<ushort>(in gun.Id), 1, aim, ClientId.Local);
                    if (gun.Kind != WeaponKind.Gun)
                    {
                        gun.Timer = -gun.Cycle;
                    }
                }
            }
        }
    }

    public void Update(float deltaTime)
    {
        AimTime -= deltaTime;
        TimeSinceMineCheck += deltaTime;
        foreach (ref FireSlot slot in new Span<FireSlot>(Slots))
        {
            slot.Update(deltaTime);
        }

        if (Target.Get() is { } target)
        {
            bool cruise = false;
            target.IsCruiseActive(ref cruise);
            TargetCruiseTime = cruise ? TargetCruiseTime + deltaTime : 0.0f;
        }
        else
        {
            TargetCruiseTime = 0.0f;
        }

        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            Guns[gunIndex].Update(deltaTime);
        }
        for (int mineIndex = 0; mineIndex < MineCount; mineIndex++)
        {
            Mines[mineIndex].Update(deltaTime);
        }
    }

    public bool IsBlocked(SpaceObject blockedTarget, ushort gun)
    {
        ObjectId targetId = blockedTarget.GetId();
        GameObject? targetObject = blockedTarget.GetCommonObject();

        int freeSlotIndex = -1;
        for (int slotIndex = 0; slotIndex < MaxSlots; slotIndex++)
        {
            ref FireSlot slot = ref Slots[slotIndex];
            if (!slot.InUse)
            {
                if (freeSlotIndex == -1)
                {
                    freeSlotIndex = slotIndex;
                }
                continue;
            }
            if (slot.Target != targetId || slot.Gun != gun)
            {
                continue;
            }

            if (slot.CheckDue)
            {
                slot.CheckDue = false;
                slot.Blocked = false;
                slot.TimeSinceCheck = 0.0f;

                LauncherEquip? launcher = FindLauncher(Pilot.RequiredShip, gun);
                if (launcher != null && !launcher.IsDestroyed() && !launcher.IsDisabled())
                {
                    Vector position = launcher.GetBarrelWorldPosition(0);
                    Vector direction = launcher.GetBarrelWorldDirection(0);
                    SystemId system = Pilot.Manager.RequiredDatabase.RequiredSystem.GetId();
                    Vector targetPosition = blockedTarget.GetPosition();
                    PhysicsSystem.RayHit[] hits = _blockHits;
                    int count = PhysicsSystem.FindRayCollisions(system, position + direction * 20.0f, position + direction * 2000.0f,
                        hits);
                    for (int hitIndex = 0; hitIndex < count; hitIndex++)
                    {
                        GameObject? hit = hits[hitIndex].Object;
                        if (hit is Solar or Ship && hit != targetObject)
                        {
                            if ((hits[hitIndex].Position - position).MagnitudeSquared() < (targetPosition - position).MagnitudeSquared())
                            {
                                slot.Blocked = true;
                            }
                            break;
                        }
                    }
                }
            }
            return slot.Blocked;
        }
        if (freeSlotIndex != -1)
        {
            Slots[freeSlotIndex].Set(targetId, gun);
        }
        return false;
    }

    public GunFireCheck CanFire(ushort id, SpaceObject? fireTarget, float range)
    {
        if (fireTarget == null || Pilot.Ship.Get() == null)
        {
            return GunFireCheck.NoTarget;
        }

        GunFireCheck result = GunFireCheck.NoTarget;
        EquipStatus status = new EquipStatus();
        if (Pilot.RequiredShip.GetEquipmentStatus(ref status, id) == ObjectResult.Ok && status.Active && !status.Destroyed && !status.Disabled &&
            (status.RefireReady || status.Powered))
        {
            Vector position = TurnHelper.GetCenter(fireTarget);
            LauncherEquip? launcher = FindLauncher(Pilot.RequiredShip, id);
            if (launcher == null)
            {
                return GunFireCheck.Inactive;
            }
            result = FastMath.Length(position - launcher.GetBarrelWorldPosition(0)) < range ? GunFireCheck.CanFire : GunFireCheck.OutOfRange;
        }
        else
        {
            if (!status.Active)
            {
                result = GunFireCheck.Inactive;
            }
            if (status.NoAmmo)
            {
                result = GunFireCheck.NoAmmo;
            }
            if (status.Powered)
            {
                result = GunFireCheck.Powered;
            }
        }
        if (result == GunFireCheck.CanFire && IsBlocked(fireTarget, id))
        {
            result = GunFireCheck.Blocked;
        }
        return result;
    }

    public Vector GetAim(SpaceObject aimTarget, bool lead, float cone, ushort id)
    {
        Transform aimTransform = aimTarget.GetTransform();
        if (lead)
        {
            if (id != SubObjectIds.None)
            {
                Pilot.RequiredShip.GetTargetLeadFirePosition(id, ref aimTransform.Translation);
            }
            else
            {
                Ship? ship = Ship.Cast(Pilot.RequiredShip.GetCommonObject());
                if (ship == null || !ship.GetTargetLeadFirePosition(ref aimTransform.Translation))
                {
                    aimTransform.Translation = aimTarget.GetPosition();
                }
            }
        }

        Vector toAim = aimTransform.Translation - Pilot.OwnShip.GetCenter();
        float accuracyRandom = GameRandom.NextSingle();
        float angle;
        if (aimTarget.IsPlayer())
        {
            if (aimTarget.GetVelocity().MagnitudeSquared() < 10.0f)
            {
                return aimTransform.Translation;
            }
            angle = MathF.Pow(accuracyRandom, Pilot.Personality.Gun.GunFireAccuracyPower) * cone;
        }
        else
        {
            angle = MathF.Pow(accuracyRandom, Pilot.Personality.Gun.GunFireAccuracyPowerNpc) * cone;
        }

        Vector random = RandomPoints.VectorOfLength(1.0f);
        if (angle > 0.01f)
        {
            Vector axis = TurnHelper.Normalized(Vector.Cross(random, toAim));
            axis *= toAim.Magnitude() * MathF.Tan(angle);
            return aimTransform.Translation + axis;
        }
        return aimTransform.Translation;
    }

    public void FireGuns()
    {
        if (!Pilot.Targets.Weapons.Guns)
        {
            return;
        }
        if (Pilot.Ship.Get() == null || Target.Get() is not { } target)
        {
            return;
        }

        bool forced = false;
        float cone = GunFireAccuracyConeAngle;
        if (TargetType is ObjectType.Loot or ObjectType.Asteroid)
        {
            forced = true;
            cone = 0.0f;
        }
        GunFireCheck result = GunFireCheck.NoTarget;
        bool fire = Pilot.Surroundings.FireGuns.Active;

        if (AimTime <= 0.0f)
        {
            Transform targetTransform = target.GetTransform();
            Vector aim = GetAim(target, false, cone, SubObjectIds.None);
            AimOffset = targetTransform.InverseRotateTranslate(aim);
            AimTime = Pilot.Personality.Gun.GunTargetPointSwitchTime;
        }

        Span<ushort> ids = stackalloc ushort[MaxWeapons];
        int count = 0;
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            WeaponInfo gun = Guns[gunIndex];
            if (((gun.Timer >= 0.0f && gun.Ready) || forced || fire) && gun.Kind == WeaponKind.Gun && !gun.AutoTurret)
            {
                result = CanFire(gun.Id, target, GunRange);
                if (result == GunFireCheck.CanFire || fire)
                {
                    Pilot.RequiredShip.SetGunTarget(gun.Id, target, SubObjectIds.None, ClientId.Local);
                    bool pointing = false;
                    Pilot.RequiredShip.IsPointingAt(ref pointing, gun.Id, PointingTolerance);
                    if (pointing || fire)
                    {
                        ids[count++] = gun.Id;
                    }
                    if (!FireMultiple)
                    {
                        break;
                    }
                }
            }
        }

        if (count > 0)
        {
            Transform leadTransform = target.GetTransform();
            Vector lead = default;
            Ship? ship = Ship.Cast(Pilot.RequiredShip.GetCommonObject());
            if (ship == null || !ship.GetTargetLeadFirePosition(ref lead))
            {
                lead = target.GetPosition();
            }
            leadTransform.Translation = lead;
            Vector point = leadTransform.RotateTranslate(AimOffset);
            Pilot.RequiredShip.FireWeapons(ids, (uint)count, point, ClientId.Local);
        }
    }

    public void FireMissiles()
    {
        if (Target.Get() is not { } target || Pilot.Ship.Get() == null)
        {
            return;
        }
        if (TargetType is ObjectType.Loot or ObjectType.Asteroid)
        {
            return;
        }

        GunFireCheck result = GunFireCheck.Inactive;
        AttackWeapons allowed = Pilot.Targets.Weapons;
        bool fire = Pilot.Surroundings.FireMissiles.Active;
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            WeaponInfo weapon = Guns[gunIndex];
            if (!(weapon.Timer >= 0.0f && weapon.Ready))
            {
                continue;
            }

            bool unguided = false;
            if (weapon.Kind == WeaponKind.MissileLauncher)
            {
                if (weapon.Seeker)
                {
                    if (!allowed.Guided)
                    {
                        continue;
                    }
                }
                else
                {
                    unguided = true;
                    if (!allowed.Unguided)
                    {
                        continue;
                    }
                }
            }
            else if (weapon.Kind == WeaponKind.TorpedoLauncher)
            {
                unguided = true;
                if (!allowed.Torpedo)
                {
                    continue;
                }
            }
            else if (weapon.Kind == WeaponKind.CruiseDisruptor)
            {
                if (!(TargetCruiseTime > Pilot.Personality.Missile.AntiCruiseMissilePreFireDelay))
                {
                    continue;
                }
                float distance = FastMath.Length(target.GetPosition() - Pilot.OwnShip.GetCenter());
                if (!(distance > Pilot.Personality.Missile.AntiCruiseMissileMinDistance &&
                    distance < Pilot.Personality.Missile.AntiCruiseMissileMaxDistance))
                {
                    continue;
                }
            }
            else
            {
                continue;
            }

            result = CanFire(weapon.Id, target, MissileLaunchRange);
            if (result != GunFireCheck.CanFire)
            {
                continue;
            }
            Pilot.RequiredShip.SetGunTarget(weapon.Id, target, SubObjectIds.None, ClientId.Local);
            bool pointing = false;
            Pilot.RequiredShip.IsPointingAt(ref pointing, weapon.Id, unguided ? UnguidedConeAngle : MissileLaunchConeAngle);
            if (pointing || fire)
            {
                Pilot.RequiredShip.FireWeapons(new ReadOnlySpan<ushort>(in weapon.Id), 1,
                    null, ClientId.Local);
                if (weapon.Kind != WeaponKind.Gun)
                {
                    weapon.Timer = -weapon.Cycle;
                }
            }
        }
    }

    public void DropMinesBehind()
    {
        if (MineCount == 0 || Target.Get() == null || Pilot.Ship.Get() == null)
        {
            return;
        }
        if (TargetType is ObjectType.Loot or ObjectType.Asteroid)
        {
            return;
        }
        if (TimeSinceMineCheck >= MineCheckInterval)
        {
            TimeSinceMineCheck %= MineCheckInterval;
            EnemyBehind = Pilot.Surroundings.IsEnemyBehind(MineLaunchConeAngle, Pilot.Personality.Mine.MineLaunchRange);
        }

        bool drop = Pilot.Surroundings.DropMines.Active;
        if (Pilot.OwnShip.GetVelocity().Magnitude() > 20.0f && (drop || EnemyBehind))
        {
            EquipStatus status = new EquipStatus();
            for (int mineIndex = 0; mineIndex < MineCount; mineIndex++)
            {
                WeaponInfo mine = Mines[mineIndex];
                if (drop || (mine.Timer >= 0.0f && mine.Ready))
                {
                    Pilot.RequiredShip.GetEquipmentStatus(ref status, mine.Id);
                    if (status.RefireReady && status.Powered)
                    {
                        Pilot.RequiredShip.FireWeapons(new ReadOnlySpan<ushort>(in mine.Id), 1,
                            null, ClientId.Local);
                        if (mine.Kind != WeaponKind.Gun)
                        {
                            mine.Timer = -mine.Cycle;
                        }
                    }
                }
            }
        }
    }

    public void DropMines()
    {
        for (int mineIndex = 0; mineIndex < MineCount; mineIndex++)
        {
            Pilot.RequiredShip.FireWeapons(new ReadOnlySpan<ushort>(in Mines[mineIndex].Id), 1,
                null, ClientId.Local);
        }
    }

    public bool GetGunRange(ref float longest)
    {
        float maximumRange = 0.0f;
        int count = 0;
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            if (Guns[gunIndex].Kind != WeaponKind.Gun)
            {
                continue;
            }
            EquipmentValue range = new EquipmentValue();
            if (Pilot.RequiredShip.GetEquipmentValue(ref range, Guns[gunIndex].Id, EquipmentValueType.Range, 0.0f) == ObjectResult.Ok)
            {
                count++;
                maximumRange = maximumRange < range.AsFloat ? range.AsFloat : maximumRange;
            }
        }
        if (count > 0)
        {
            longest = maximumRange;
            return true;
        }
        return false;
    }

    public void UpdateWeapons(SpaceObject? newTarget)
    {
        if (!Enabled || !SetTarget(newTarget))
        {
            return;
        }
        FireGuns();
        FireMissiles();
        DropMinesBehind();
    }

    public void SetPersonality()
    {
        ShipAi.Personality personality = PilotState.GetPersonalitySource(Pilot).Personality;
        GunFireIntervalTime = personality.Gun.GunFireIntervalTime;
        GunFireIntervalVariancePercent = personality.Gun.GunFireIntervalVariancePercent;
        AutoTurretIntervalTime = personality.Gun.AutoTurretIntervalTime;
        GunFireBurstIntervalTime = personality.Gun.GunFireBurstIntervalTime;
        GunFireBurstIntervalVariancePercent = personality.Gun.GunFireBurstIntervalVariancePercent;
        AutoTurretBurstIntervalTime = personality.Gun.AutoTurretBurstIntervalTime;
        AutoTurretBurstIntervalVariancePercent = personality.Gun.AutoTurretBurstIntervalVariancePercent;
        GunFireNoBurstIntervalTime = personality.Gun.GunFireNoBurstIntervalTime;
        AutoTurretNoBurstIntervalTime = personality.Gun.AutoTurretNoBurstIntervalTime;
        GunFireAccuracyConeAngle = personality.Gun.GunFireAccuracyConeAngle;
        float variance = personality.Gun.GunRangeThresholdVariancePercent;
        float range = (GameRandom.NextSingle(-variance, variance) + 1.0f) * personality.Gun.GunRangeThreshold;
        float longest = 0.0f;
        if (GetGunRange(ref longest))
        {
            GunRange = longest * range;
        }
        MissileLaunchRange = personality.Missile.MissileLaunchRange;
        FireMultiple = personality.Gun.FireStyle == FireStyle.Multiple;
        MissileLaunchIntervalTime = personality.Missile.MissileLaunchIntervalTime;
        MissileLaunchIntervalVariancePercent = personality.Missile.MissileLaunchIntervalVariancePercent;
        MissileLaunchConeAngle = personality.Missile.MissileLaunchConeAngle;
        MineLaunchConeAngle = personality.Mine.MineLaunchConeAngle;
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            RandomizeFireIntervals(Guns[gunIndex]);
        }
        for (int mineIndex = 0; mineIndex < MineCount; mineIndex++)
        {
            RandomizeFireIntervals(Mines[mineIndex]);
        }
    }

    public bool HasWeapons()
    {
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            EquipmentValue kind = new EquipmentValue();
            if (Pilot.RequiredShip.GetEquipmentValue(ref kind, Guns[gunIndex].Id, EquipmentValueType.MunitionKind, 0.0f) == ObjectResult.Ok && kind.AsMunitionKind != MunitionKind.CruiseDisruptor)
            {
                EquipStatus status = new EquipStatus();
                Pilot.RequiredShip.GetEquipmentStatus(ref status, Guns[gunIndex].Id);
                if (!status.Destroyed && !status.Disabled)
                {
                    return true;
                }
            }
        }
        return false;
    }

    internal const float TurretPeriod = 1.0f;

    internal const float MineCheckInterval = 1.0f;

    internal const float PointingTolerance = 0.05235987901687622f;

    internal static LauncherEquip? FindLauncher(SpaceObject ship, ushort id)
    {
        return LauncherEquip.Cast(ship.RequireCommonObject<EquippedObject>().EquipManager.FindById(id));
    }
}
