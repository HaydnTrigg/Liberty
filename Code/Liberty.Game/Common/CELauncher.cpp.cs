
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CELauncher_cpp;

public partial class CELauncher
{
    protected CELauncher(uint type, CEqObj? owner, ushort id, Archetype.Launcher? archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
        projectileArch = null;
        timeSinceFire = 0.0f;
        projectileArch = (Archetype.Projectile?)Archetype.GetEquipment(LauncherArch()!.projectileArchID.id);
        if (projectileArch == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Failed to find projectile archetype for gun.  Archetype is \"%s\"",
                "Common/CELauncher.cpp", 42, LauncherArch()!.projectileArchID.get_string());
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
        if (equip != null && (equip.GetType() == GUN_TYPE || equip.GetType() == MINE_DROPPER_TYPE ||
            equip.GetType() == COUNTERMEASURE_DROPPER_TYPE))
        {
            return (CELauncher)equip;
        }
        return null;
    }

    public override bool Update(float delta, uint flags)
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
                status.flags |= 4;
            }
            else
            {
                if (PowerNeedsMet())
                {
                    status.flags |= 8;
                }
                if (RefireDelayElapsed())
                {
                    status.flags |= 2;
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

            string barrelName = CFormat.Sprintf("HPFire%02u", i);
            if (!FindHardpoint_OS(GetRootIndex(), barrelName, ref fire_hardpoint, ref info))
            {
                if (i == 1)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s has no HpFire01 hardpoint.", "Common/CELauncher.cpp", 144,
                        archetype!.archName.value);
                    return false;
                }
                break;
            }

            barrels.emplace_back(new CELauncher.Barrel { hardpoint = fire_hardpoint, orientation = info.Orientation, position = info.Point });
        }

        return true;
    }

    protected override void Disconnect()
    {
        barrels.clear();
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

    public virtual void ComputeLaunchInfo(StdVector<ProjLaunchInfo> launches, in Vector target)
    {
        uint count = GetProjectilesPerFire();
        for (uint i = 0; i < count; i++)
        {
            launches.push_back(new ProjLaunchInfo());
            ComputeLaunchInfo_OneBarrel(launches.back(), (int)i, target);
        }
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
        CEquipTraverser traverser = new((int)CARGO_TYPE);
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
        CEquipTraverser traverser = new((int)CARGO_TYPE);
        for (CEquip? equip = owner!.equipManager.Traverse(traverser); equip != null; equip = owner.equipManager.Traverse(traverser))
        {
            if (equip.EquipArch()!.archID.id == projectileArch.archID.id)
            {
                ((CECargo)equip).RemoveFromStack((uint)count);
                return;
            }
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: CELauncher::DrawAmmoFromCargo(%d).  Ammo pack not found!",
            "Common/CELauncher.cpp", 266, count);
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

    public CELauncher.Barrel? GetBarrelInfo(uint barrel)
    {
        if (IsDestroyed())
        {
            return null;
        }

        if (barrel >= (uint)barrels.size())
        {
            return null;
        }

        return barrels[(int)barrel];
    }

    public Vector GetBarrelPosWS(uint barrel)
    {
        if (IsDestroyed() || barrel >= (uint)barrels.size())
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }

        Transform transform = DALib.Engine.GetTransform(barrels[(int)barrel].hardpoint);
        return transform.RotateTranslate(barrels[(int)barrel].position);
    }

    public Vector GetBarrelDirWS(uint barrel)
    {
        if (IsDestroyed() || barrel >= (uint)barrels.size())
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }

        Matrix3 orientation = DALib.Engine.GetOrientation(barrels[(int)barrel].hardpoint) * barrels[(int)barrel].orientation;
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
        return (uint)barrels.size();
    }

    protected virtual FireResult CanFire(in Vector arg0)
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

        if (owner!.is_cloaked() != 0)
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
    public CEMineDropper(CEqObj? owner, ushort id, Archetype.MineDropper? archetype, bool temporary) : base(MINE_DROPPER_TYPE, owner, id, archetype, temporary)
    {
    }

    public Archetype.Mine? MineArch()
    {
        return (Archetype.Mine?)projectileArch;
    }

    public Archetype.MineDropper? MineDropperArch()
    {
        return (Archetype.MineDropper?)archetype;
    }

    public new static CEMineDropper? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == MINE_DROPPER_TYPE)
        {
            return (CEMineDropper)equip;
        }
        return null;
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
    public CECounterMeasureDropper(CEqObj? owner, ushort id, Archetype.CounterMeasureDropper? archetype, bool temporary) : base(COUNTERMEASURE_DROPPER_TYPE, owner, id, archetype, temporary)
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

    public new static CECounterMeasureDropper? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == COUNTERMEASURE_DROPPER_TYPE)
        {
            return (CECounterMeasureDropper)equip;
        }
        return null;
    }

    public override bool Update(float delta, uint flags)
    {
        if (IsFunctioning() && (flags & CObject.NO_COUNTERMEASURE_AI) == 0 && CounterMeasureDropperArch()!.aiRangeSq > 0.0f)
        {
            CEScanner? scanner = (CEScanner?)owner!.equipManager.FindFirst(SCANNER_TYPE);
            for (int i = 0; scanner != null && i < scanner.scanList.count; i++)
            {
                IObjRW? @object = scanner.scanList.list[i].get();
                if (@object == null)
                {
                    continue;
                }
                uint type = 0;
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

internal static partial class CELauncher_cpp
{
}
