namespace Liberty.Game.Common.Ai;

public class WeaponControl
{
    public PilotState? Pilot;
    public Watcher<SpaceObject> Target = new();
    public ObjectType TargetType;
    public Vector AimOffset;
    public float AimTime;
    public float TargetCruiseTime;
    public RandomTimer TurretTimer = new();
    public WeaponInfo[] Guns = Arrays.New<WeaponInfo>(64);
    public int GunCount;
    public WeaponInfo[] Mines = Arrays.New<WeaponInfo>(64);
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
    public float GunFireAccuracyConeAngle;
    public float GunRange;
    public bool FireMultiple;
    public float UnguidedConeAngle;
    public bool Enabled;
    public FireSlot[] Slots = Arrays.New<FireSlot>(16);

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public WeaponControl()
    {
        Pilot = null;
        Enabled = true;
        Target.Set(null);
        TargetType = 0;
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

    public void Initialize(PilotState? pilot)
    {
        if (pilot.Ship.Get() == null)
        {
            return;
        }
        Pilot = pilot;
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
            case 0:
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

            case 1:
                weapon.Cycle = MissileLaunchIntervalTime + GameRandom.NextSingle(-MissileLaunchIntervalVariancePercent,
                    MissileLaunchIntervalVariancePercent) * MissileLaunchIntervalTime;
                break;

            case 4:
                weapon.Cycle = Pilot.Personality.Missile.AntiCruiseMissileIntervalTime;
                break;

            case 2:
            case 3:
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
            weapons[count].Kind = 5;
        }

        SpaceObject? ship = Pilot.Ship.Get();
        for (uint weaponIndex = 0; weaponIndex < count; weaponIndex++)
        {
            WeaponInfo weapon = weapons[weaponIndex];
            EquipmentValue value = new EquipmentValue();
            if (mineDroppers)
            {
                weapon.Kind = 3;
            }
            else if (ship.GetEquipmentValue(value, weapon.Id, EquipmentValueType.MunitionKind, 0.0f) == 0)
            {
                switch (value.AsInt)
                {
                    case 0:
                        weapon.Kind = 0;
                        break;

                    case 1:
                        weapon.Kind = 1;
                        break;

                    case 2:
                        weapon.Kind = 2;
                        break;

                    case 3:
                        weapon.Kind = 4;
                        break;
                }
            }
            if (ship.GetEquipmentValue(value, weapon.Id, EquipmentValueType.AutoTurret, 0.0f) == 0 && value.AsBool)
            {
                weapon.AutoTurret = true;
            }
            if (ship.GetEquipmentValue(value, weapon.Id, EquipmentValueType.Seeking, 0.0f) == 0)
            {
                weapon.Seeker = value.AsBool;
            }
            EquipStatus status = new EquipStatus();
            if (ship.GetEquipmentStatus(status, weapon.Id) == 0 && !ship.IsPlayer() && !status.Active)
            {
                ship.ToggleItem(ids[weaponIndex], true, -1);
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

        ushort[] gunIds = new ushort[64];
        GunCount = 0;
        if (Pilot.Ship.Get().FindEquipment(gunIds, 64, EquipType.Gun) == 0)
        {
            GunCount = (int)InitializeWeapons(gunIds, 64, Guns, false);
        }

        ushort[] mineIds = new ushort[64];
        MineCount = 0;
        if (Pilot.Ship.Get().FindEquipment(mineIds, 64, EquipType.MineDropper) == 0)
        {
            MineCount = (int)InitializeWeapons(mineIds, 64, Mines, true);
        }
    }

    public void EnableShield(bool enable)
    {
        if (Pilot.Ship.Get() == null)
        {
            return;
        }
        ushort shield = SubObjectIds.None;
        if (Pilot.Ship.Get().FindEquipment(new global::System.Span<ushort>(ref shield), 1, EquipType.Shield) == 0)
        {
            Pilot.Ship.Get().ToggleItem(shield, enable, -1);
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
            TargetType = 0;
            newTarget.QueryObjectType(ref TargetType);
            Pilot.Ship.Get().SetTarget(Target.Get(), SubObjectIds.None, -1);
            if (!Pilot.Ship.Get().IsPlayer())
            {
                for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
                {
                    Pilot.Ship.Get().SetGunTarget(Guns[gunIndex].Id, newTarget, SubObjectIds.None, -1);
                }
            }
        }
        return true;
    }

    public void ClearGunTargets()
    {
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            Pilot.Ship.Get().SetGunTarget(Guns[gunIndex].Id, null, SubObjectIds.None, -1);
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

        bool notDockingOrTradelaneRing = (Pilot.OwnShip.GetObjectType() & (ObjectType.DockingRing | ObjectType.TradelaneRing)) == 0;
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
                LauncherEquip? launcher = FindLauncher(Pilot.Ship.Get(), gun.Id);
                if (launcher == null)
                {
                    continue;
                }

                Vector barrel = launcher.GetBarrelWorldPosition(0);
                float distanceSquared = (other.Ship.GetPosition() - barrel).MagnitudeSquared();
                Ship? ship = Ship.Cast(other.Ship.GetCommonObject());
                BehaviorManager? manager;
                if (ship != null && (manager = ship.GetBehaviorInterface()) != null && manager.CreationType == 2 && !notDockingOrTradelaneRing)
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
                    Pilot.Ship.Get().CanPointAt(ref pointing, gun.Id, other.Ship.GetPosition(), 0.3f);
                    if (pointing && distanceSquared < closestDistanceSquared)
                    {
                        closestDistanceSquared = distanceSquared;
                        closestHostile = other.Ship;
                    }
                }
            }
            Pilot.Ship.Get().SetGunTarget(gun.Id, closestHostile, closestHostile == playerTarget ? subtarget : SubObjectIds.None, -1);
        }
        if ((Pilot.OwnShip.GetObjectType() & ObjectType.Ships) == 0)
        {
            Pilot.Targets.SetMode(hostile ? 0 : 2);
        }
    }

    public void FireTurrets()
    {
        if (!Enabled || Pilot.Targets.Mode != 0)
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
            if (Pilot.Ship.Get().GetEquipmentValue(value, gun.Id, EquipmentValueType.TargetId, 0.0f) != 0 ||
                (value.AsUInt & 0x3FFFFFFF) == 0)
            {
                continue;
            }
            SpaceObject? gunTarget = Pilot.Database.FindObject(value.AsUInt);
            if (gunTarget != null && CanFire(gun.Id, gunTarget, GunRange) == 1)
            {
                bool pointing = false;
                Pilot.Ship.Get().IsPointingAt(ref pointing, gun.Id, PointingTolerance);
                if (pointing)
                {
                    Vector aim = GetAim(gunTarget, true, cone, gun.Id);
                    Pilot.Ship.Get().FireWeapons(new global::System.ReadOnlySpan<ushort>(in gun.Id), 1, aim, -1);
                    if (gun.Kind != 0)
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
        foreach (ref FireSlot slot in new global::System.Span<FireSlot>(Slots))
        {
            slot.Update(deltaTime);
        }

        if (Target.Get() != null)
        {
            bool cruise = false;
            Target.Get().IsCruiseActive(ref cruise);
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

    public bool IsBlocked(SpaceObject? blockedTarget, ushort gun)
    {
        uint targetId = blockedTarget.GetId();
        GameObject? targetObject = blockedTarget.GetCommonObject();

        int freeSlotIndex = -1;
        for (int slotIndex = 0; slotIndex < 16; slotIndex++)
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

                LauncherEquip? launcher = FindLauncher(Pilot.Ship.Get(), gun);
                if (launcher != null && !launcher.IsDestroyed() && !launcher.IsDisabled())
                {
                    Vector position = launcher.GetBarrelWorldPosition(0);
                    Vector direction = launcher.GetBarrelWorldDirection(0);
                    uint system = Pilot.Database.GetSystem().GetId();
                    Vector targetPosition = blockedTarget.GetPosition();
                    PhysicsSystem.RayHit[] hits = Arrays.New<PhysicsSystem.RayHit>(8);
                    int count = PhysicsSystem.FindRayCollisions(system, position + direction * 20.0f, position + direction * 2000.0f,
                        hits);
                    for (int hitIndex = 0; hitIndex < count; hitIndex++)
                    {
                        GameObject? hit = hits[hitIndex].Object;
                        if (hit != null && (hit.ObjectClass & GameObject.Class.EquippedObjectMask) == GameObject.Class.EquippedObjectMask &&
                            (hit.ObjectClass == GameObject.Class.Solar || hit.ObjectClass == GameObject.Class.Ship) && hit != targetObject)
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

    public int CanFire(ushort id, SpaceObject? fireTarget, float range)
    {
        if (fireTarget == null || Pilot.Ship.Get() == null)
        {
            return 2;
        }

        int result = 2;
        EquipStatus status = new EquipStatus();
        if (Pilot.Ship.Get().GetEquipmentStatus(status, id) == 0 && status.Active && !status.Destroyed && !status.Disabled &&
            (status.Flags & (LauncherStatus.RefireReady | LauncherStatus.Powered)) != 0)
        {
            Vector position = TurnHelper.GetCenter(fireTarget);
            LauncherEquip? launcher = FindLauncher(Pilot.Ship.Get(), id);
            if (launcher == null)
            {
                return 0;
            }
            result = FastMath.Length(position - launcher.GetBarrelWorldPosition(0)) < range ? 1 : 5;
        }
        else
        {
            if (!status.Active)
            {
                result = 0;
            }
            if ((status.Flags & LauncherStatus.NoAmmo) != 0)
            {
                result = 4;
            }
            if ((status.Flags & LauncherStatus.Powered) != 0)
            {
                result = 3;
            }
        }
        if (result == 1 && IsBlocked(fireTarget, id))
        {
            result = 7;
        }
        return result;
    }

    public Vector GetAim(SpaceObject? aimTarget, bool lead, float cone, ushort id)
    {
        Transform aimTransform = aimTarget.GetTransform();
        if (lead)
        {
            if (id != SubObjectIds.None)
            {
                Pilot.Ship.Get().GetTargetLeadFirePosition(id, ref aimTransform.Translation);
            }
            else
            {
                Ship? ship = Ship.Cast(Pilot.Ship.Get().GetCommonObject());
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
            angle = global::System.MathF.Pow(accuracyRandom, Pilot.Personality.Gun.GunFireAccuracyPower) * cone;
        }
        else
        {
            angle = global::System.MathF.Pow(accuracyRandom, Pilot.Personality.Gun.GunFireAccuracyPowerNpc) * cone;
        }

        Vector random = RandomPoints.VectorOfLength(1.0f);
        if (angle > 0.01f)
        {
            Vector axis = TurnHelper.Normalized(Vector.Cross(random, toAim));
            axis *= toAim.Magnitude() * global::System.MathF.Tan(angle);
            return aimTransform.Translation + axis;
        }
        return aimTransform.Translation;
    }

    public void FireGuns()
    {
        if ((Pilot.Targets.Weapons & AttackWeapons.Guns) == 0)
        {
            return;
        }
        if (Pilot.Ship.Get() == null || Target.Get() == null)
        {
            return;
        }

        bool forced = false;
        float cone = GunFireAccuracyConeAngle;
        if ((TargetType & (ObjectType.Loot | ObjectType.Asteroid)) != 0)
        {
            forced = true;
            cone = 0.0f;
        }
        int result = 2;
        bool fire = Pilot.Surroundings.FireGuns.Active;

        if (AimTime <= 0.0f)
        {
            Transform targetTransform = Target.Get().GetTransform();
            Vector aim = GetAim(Target.Get(), false, cone, SubObjectIds.None);
            AimOffset = targetTransform.InverseRotateTranslate(aim);
            AimTime = Pilot.Personality.Gun.GunTargetPointSwitchTime;
        }

        global::System.Span<ushort> ids = stackalloc ushort[64];
        int count = 0;
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            WeaponInfo gun = Guns[gunIndex];
            if (((gun.Timer >= 0.0f && gun.Ready) || forced || fire) && gun.Kind == 0 && !gun.AutoTurret)
            {
                result = CanFire(gun.Id, Target.Get(), GunRange);
                if (result == 1 || fire)
                {
                    Pilot.Ship.Get().SetGunTarget(gun.Id, Target.Get(), SubObjectIds.None, -1);
                    bool pointing = false;
                    Pilot.Ship.Get().IsPointingAt(ref pointing, gun.Id, PointingTolerance);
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
            Transform leadTransform = Target.Get().GetTransform();
            Vector lead = default;
            Ship? ship = Ship.Cast(Pilot.Ship.Get().GetCommonObject());
            if (ship == null || !ship.GetTargetLeadFirePosition(ref lead))
            {
                lead = Target.Get().GetPosition();
            }
            leadTransform.Translation = lead;
            Vector point = leadTransform.RotateTranslate(AimOffset);
            Pilot.Ship.Get().FireWeapons(ids, (uint)count, point, -1);
        }
    }

    public void FireMissiles()
    {
        if (Target.Get() == null || Pilot.Ship.Get() == null)
        {
            return;
        }
        if ((TargetType & (ObjectType.Loot | ObjectType.Asteroid)) != 0)
        {
            return;
        }

        int result = 0;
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
            if (weapon.Kind == 1)
            {
                if (weapon.Seeker)
                {
                    if ((allowed & AttackWeapons.Guided) == 0)
                    {
                        continue;
                    }
                }
                else
                {
                    unguided = true;
                    if ((allowed & AttackWeapons.Unguided) == 0)
                    {
                        continue;
                    }
                }
            }
            else if (weapon.Kind == 2)
            {
                unguided = true;
                if ((allowed & AttackWeapons.Torpedo) == 0)
                {
                    continue;
                }
            }
            else if (weapon.Kind == 4)
            {
                if (!(TargetCruiseTime > Pilot.Personality.Missile.AntiCruiseMissilePreFireDelay))
                {
                    continue;
                }
                float distance = FastMath.Length(Target.Get().GetPosition() - Pilot.OwnShip.GetCenter());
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

            result = CanFire(weapon.Id, Target.Get(), MissileLaunchRange);
            if (result != 1)
            {
                continue;
            }
            Pilot.Ship.Get().SetGunTarget(weapon.Id, Target.Get(), SubObjectIds.None, -1);
            bool pointing = false;
            Pilot.Ship.Get().IsPointingAt(ref pointing, weapon.Id, unguided ? UnguidedConeAngle : MissileLaunchConeAngle);
            if (pointing || fire)
            {
                Pilot.Ship.Get().FireWeapons(new global::System.ReadOnlySpan<ushort>(in weapon.Id), 1,
                    null, -1);
                if (weapon.Kind != 0)
                {
                    weapon.Timer = -weapon.Cycle;
                }
            }
        }
    }

    public void DropMinesBehind()
    {
        if (Target.Get() == null || Pilot.Ship.Get() == null)
        {
            return;
        }
        if ((TargetType & (ObjectType.Loot | ObjectType.Asteroid)) != 0)
        {
            return;
        }

        bool drop = Pilot.Surroundings.DropMines.Active;
        if (Pilot.OwnShip.GetVelocity().Magnitude() > 20.0f &&
            (drop || Pilot.Surroundings.IsEnemyBehind(MineLaunchConeAngle, Pilot.Personality.Mine.MineLaunchRange)))
        {
            EquipStatus status = new EquipStatus();
            for (int mineIndex = 0; mineIndex < MineCount; mineIndex++)
            {
                WeaponInfo mine = Mines[mineIndex];
                if (drop || (mine.Timer >= 0.0f && mine.Ready))
                {
                    Pilot.Ship.Get().GetEquipmentStatus(status, mine.Id);
                    if ((status.Flags & (LauncherStatus.RefireReady | LauncherStatus.Powered)) == (LauncherStatus.RefireReady | LauncherStatus.Powered))
                    {
                        Pilot.Ship.Get().FireWeapons(new global::System.ReadOnlySpan<ushort>(in mine.Id), 1,
                            null, -1);
                        if (mine.Kind != 0)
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
            Pilot.Ship.Get().FireWeapons(new global::System.ReadOnlySpan<ushort>(in Mines[mineIndex].Id), 1,
                null, -1);
        }
    }

    public bool GetGunRange(ref float longest)
    {
        float maximumRange = 0.0f;
        int count = 0;
        for (int gunIndex = 0; gunIndex < GunCount; gunIndex++)
        {
            if (Guns[gunIndex].Kind != 0)
            {
                continue;
            }
            EquipmentValue range = new EquipmentValue();
            if (Pilot.Ship.Get().GetEquipmentValue(range, Guns[gunIndex].Id, EquipmentValueType.Range, 0.0f) == 0)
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
        if (Pilot == null)
        {
            return;
        }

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
        switch (personality.Gun.FireStyle)
        {
            case 0:
                FireMultiple = true;
                break;

            case 1:
                FireMultiple = false;
                break;
        }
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
            if (Pilot.Ship.Get().GetEquipmentValue(kind, Guns[gunIndex].Id, EquipmentValueType.MunitionKind, 0.0f) == 0 && kind.AsInt >= 0 &&
                kind.AsInt <= 2)
            {
                EquipStatus status = new EquipStatus();
                Pilot.Ship.Get().GetEquipmentStatus(status, Guns[gunIndex].Id);
                if (!status.Destroyed && !status.Disabled)
                {
                    return true;
                }
            }
        }
        return false;
    }

    internal const float TurretPeriod = 1.0f;

    internal const float PointingTolerance = 0.05235987901687622f;

    internal static LauncherEquip? FindLauncher(SpaceObject? ship, ushort id)
    {
        EquippedObject? equippedObject = EquippedObject.Cast(ship.GetCommonObject());
        return LauncherEquip.Cast(equippedObject.EquipManager.FindById(id));
    }
}
