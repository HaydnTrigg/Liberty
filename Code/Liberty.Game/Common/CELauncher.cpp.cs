using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class CELauncher
{
    protected CELauncher(EquipType type, CEqObj? owner, ushort id, Archetype.Launcher? archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
        projectileArch = null;
        timeSinceFire = 0.0f;
        projectileArch = (Archetype.Projectile?)Archetype.GetEquipment(LauncherArch()!.projectileArchID.id);
        if (projectileArch == null)
        {
            GameLog.Error($"Common/CELauncher.cpp(42) : *** ERROR: Failed to find projectile archetype for gun.  Archetype is \"{LauncherArch()!.projectileArchID.get_string()}\"");
        }
        else
        {
            projectileArch.load();
        }
    }

    protected override void Destruct()
    {
        Destroy();
        if (projectileArch != null)
        {
            projectileArch.Release();
        }
        base.Destruct();
    }

    public Archetype.Launcher? LauncherArch()
    {
        return (Archetype.Launcher?)archetype;
    }

    public new static CELauncher? cast(CEquip? equip)
    {
        if (equip != null && (equip.GetType() == EquipType.GUN || equip.GetType() == EquipType.MINE_DROPPER ||
            equip.GetType() == EquipType.COUNTERMEASURE_DROPPER))
        {
            return (CELauncher)equip;
        }
        return null;
    }

    public override bool Update(float delta, UpdateFlags flags)
    {
        if (timeSinceFire < 10000.0f)
        {
            timeSinceFire += delta;
        }
        return base.Update(delta, flags);
    }

    public override void GetStatus(EquipStatus status)
    {
        base.GetStatus(status);
        if (!status.destroyed && !status.disabled)
        {
            if (GetAmmoCount() == 0)
            {
                status.flags |= LauncherStatus.NO_AMMO;
            }
            else
            {
                if (PowerNeedsMet())
                {
                    status.flags |= LauncherStatus.POWERED;
                }
                if (RefireDelayElapsed())
                {
                    status.flags |= LauncherStatus.REFIRE_READY;
                }
            }
        }
    }

    public override bool IsDisabled()
    {
        if (owner!.recovers)
        {
            return GetRelativeHealth() <= 0.0f;
        }
        return false;
    }

    public override bool Connect(string? hardpoint)
    {
        if (!base.Connect(hardpoint))
        {
            return false;
        }

        for (uint i = 1; i < 100; i++)
        {
            int fire_hardpoint = 0;
            global::Liberty.Engine.Scene.HardpointInfo info = default;

            string barrelName = $"HPFire{i:00}";
            if (!FindHardpoint_OS(GetRootIndex(), barrelName, ref fire_hardpoint, ref info))
            {
                if (i == 1)
                {
                    GameLog.Error($"Common/CELauncher.cpp(144) : *** ERROR: {archetype!.archName.value} has no HpFire01 hardpoint.");
                    return false;
                }
                break;
            }

            barrels.Add(new CELauncher.Barrel { hardpoint = fire_hardpoint, orientation = info.Orientation, position = info.Point });
        }

        return true;
    }

    protected override void Disconnect()
    {
        barrels.Clear();
        base.Disconnect();
    }

    public virtual float GetPowerDrawPerFire()
    {
        return GetProjectilesPerFire() * LauncherArch()!.powerUsage;
    }

    public virtual FireResult Fire(in Vector target)
    {
        FireResult result = CanFire(target);
        if (result != FIRE_REFIRE_DELAY)
        {
            timeSinceFire = 0.0f;
        }
        return result;
    }

    public virtual void ConsumeFireResources()
    {
        uint count = GetProjectilesPerFire();
        DrawAmmoFromCargo((int)count);
        DrawPower((int)count);
    }

    public virtual List<ProjLaunchInfo> ComputeLaunchInfo(in Vector target)
    {
        uint count = GetProjectilesPerFire();
        List<ProjLaunchInfo> launches = [];
        for (uint i = 0; i < count; i++)
        {
            ProjLaunchInfo launch = new ProjLaunchInfo();
            launches.Add(launch);
            ComputeLaunchInfo_OneBarrel(launch, (int)i, target);
        }
        return launches;
    }

    protected virtual void ComputeLaunchInfo_OneBarrel(ProjLaunchInfo launch, int barrel, in Vector target)
    {
        Vector owner_velocity = owner!.get_velocity();
        Vector velocity = default;
        ComputeProjectilePosAndVelocity_OneBarrel(ref launch.position, ref velocity, barrel, target);
        launch.velocity = owner_velocity + velocity;
        launch.orientation = LookMatrix(velocity);
    }

    public void ComputeProjectilePosAndVelocity_OneBarrel(ref Vector position, ref Vector velocity, int barrel, in Vector target)
    {
        Vector barrel_position = GetBarrelPosWS((uint)barrel);
        Vector direction = target - barrel_position;
        direction.Resize(LauncherArch()!.muzzleVelocity);
        position = barrel_position;
        velocity = direction;
    }

    public virtual int GetAmmoCount()
    {
        if (projectileArch == null)
        {
            return 0;
        }
        if (!projectileArch.requiresAmmo)
        {
            return -1;
        }
        CEquipTraverser traverser = new(EquipType.CARGO);
        for (CEquip? equip = owner!.equipManager.Traverse(traverser); equip != null; equip = owner.equipManager.Traverse(traverser))
        {
            if (equip.EquipArch()!.archID.id == projectileArch.archID.id)
            {
                return (int)((CECargo)equip).GetCount();
            }
        }
        return 0;
    }

    public virtual bool AmmoNeedsMet()
    {
        int count = GetAmmoCount();
        return count < 0 || (uint)count >= GetProjectilesPerFire();
    }

    protected virtual void DrawAmmoFromCargo(int count)
    {
        if (projectileArch == null || !projectileArch.requiresAmmo)
        {
            return;
        }
        CEquipTraverser traverser = new(EquipType.CARGO);
        for (CEquip? equip = owner!.equipManager.Traverse(traverser); equip != null; equip = owner.equipManager.Traverse(traverser))
        {
            if (equip.EquipArch()!.archID.id == projectileArch.archID.id)
            {
                ((CECargo)equip).RemoveFromStack((uint)count);
                return;
            }
        }
        GameLog.Warning($"Common/CELauncher.cpp(266) : *** WARNING: CELauncher::DrawAmmoFromCargo({count}).  Ammo pack not found!");
    }

    protected virtual bool PowerNeedsMet()
    {
        return owner!.get_power() - GetPowerDrawPerFire() >= 0.0f;
    }

    protected virtual void DrawPower(int count)
    {
        float draw = count * LauncherArch()!.powerUsage;
        if (draw > 0.0f)
        {
            float power = owner!.get_power() - draw;
            if (power < 0.0f)
            {
                power = 0.0f;
            }
            owner.set_power(power);
        }
    }

    protected virtual bool RefireDelayElapsed()
    {
        return timeSinceFire >= LauncherArch()!.refireDelay;
    }

    public Vector GetBarrelPosWS(uint barrel)
    {
        if (IsDestroyed() || barrel >= (uint)barrels.Count)
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }

        Transform transform = EngineHost.Engine.GetTransform(barrels[(int)barrel].hardpoint);
        return transform.RotateTranslate(barrels[(int)barrel].position);
    }

    public Vector GetBarrelDirWS(uint barrel)
    {
        if (IsDestroyed() || barrel >= (uint)barrels.Count)
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }

        Matrix3 orientation = EngineHost.Engine.GetOrientation(barrels[(int)barrel].hardpoint) * barrels[(int)barrel].orientation;
        return -orientation.GetK();
    }

    public Vector GetAvgBarrelPosWS()
    {
        Vector sum = new Vector(0.0f, 0.0f, 0.0f);
        int count = (int)GetProjectilesPerFire();
        for (int i = 0; i < count; i++)
        {
            sum += GetBarrelPosWS((uint)i);
        }
        sum /= count;
        return sum;
    }

    public Vector GetAvgBarrelDirWS()
    {
        Vector sum = new Vector(0.0f, 0.0f, 0.0f);
        int count = (int)GetProjectilesPerFire();
        for (int i = 0; i < count; i++)
        {
            sum += GetBarrelDirWS((uint)i);
        }
        sum /= count;
        return sum;
    }

    public uint GetProjectilesPerFire()
    {
        return (uint)barrels.Count;
    }

    protected virtual FireResult CanFire(in Vector target)
    {
        if (IsDestroyed())
        {
            return FIRE_OBJECT_DESTROYED;
        }

        if (IsDisabled())
        {
            return FIRE_OBJECT_DISABLED;
        }

        if (!RefireDelayElapsed())
        {
            return FIRE_REFIRE_DELAY;
        }

        if (!PowerNeedsMet())
        {
            return FIRE_POWER_REQUIREMENTS;
        }

        if (!AmmoNeedsMet())
        {
            return FIRE_AMMO_REQUIREMENTS;
        }

        if (owner!.is_cloaked())
        {
            return FIRE_CLOAK_ACTIVE;
        }

        CShip? ship = CShip.cast(owner);
        if (ship != null && ship.is_using_tradelane())
        {
            return FIRE_TRADELANE;
        }

        return FIRE_SUCCESS;
    }
}

public partial class CEMineDropper
{
    public CEMineDropper(CEqObj? owner, ushort id, Archetype.MineDropper? archetype, bool temporary) : base(EquipType.MINE_DROPPER, owner, id, archetype, temporary)
    {
    }

    public Archetype.Mine? MineArch()
    {
        return (Archetype.Mine?)projectileArch;
    }

    protected override FireResult CanFire(in Vector target)
    {
        FireResult result = base.CanFire(target);
        if (result != FIRE_SUCCESS)
        {
            return result;
        }
        CShip? ship = CShip.cast(owner);
        if (ship != null && ship.is_cruise_active())
        {
            return FIRE_CRUISE_ACTIVE;
        }
        return FIRE_SUCCESS;
    }
}

public partial class CECounterMeasureDropper
{
    public CECounterMeasureDropper(CEqObj? owner, ushort id, Archetype.CounterMeasureDropper? archetype, bool temporary) : base(EquipType.COUNTERMEASURE_DROPPER, owner, id, archetype, temporary)
    {
    }

    public Archetype.CounterMeasure? CounterMeasureArch()
    {
        return (Archetype.CounterMeasure?)projectileArch;
    }

    public Archetype.CounterMeasureDropper? CounterMeasureDropperArch()
    {
        return (Archetype.CounterMeasureDropper?)archetype;
    }

    public override bool Update(float delta, UpdateFlags flags)
    {
        if (IsFunctioning() && (flags & UpdateFlags.NO_COUNTERMEASURE_AI) == 0 && CounterMeasureDropperArch()!.aiRangeSq > 0.0f)
        {
            CEScanner? scanner = (CEScanner?)owner!.equipManager.FindFirst(EquipType.SCANNER);
            for (int i = 0; scanner != null && i < scanner.scanList.count; i++)
            {
                IObjRW? @object = scanner.scanList.list[i].get();
                if (@object == null)
                {
                    continue;
                }
                ObjectType type = OBJ_NONE;
                @object.get_type(ref type);
                if (type != OBJ_GUIDED)
                {
                    continue;
                }
                IObjRW? target = null;
                @object.get_target(ref target);
                if (target != null && target.get_id() == owner.get_id())
                {
                    Vector center = default;
                    GetCenterOfMass(ref center);
                    if ((@object.get_position() - center).MagnitudeSquared() < CounterMeasureDropperArch()!.aiRangeSq)
                    {
                        Notify(INotify.Event.COUNTERMEASURE_AUTOFIRE, null);
                        break;
                    }
                }
            }
        }
        return base.Update(delta, flags);
    }
}

