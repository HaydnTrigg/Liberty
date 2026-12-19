using System;
using System.Collections.Generic;
using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public class LauncherEquip : AttachedEquip
{
    public class Barrel
    {
        public required EngineInstance Hardpoint;
        public Matrix3 Orientation;
        public Vector Position;
    }

    public Archetype.Projectile? ProjectileArchetype()
    {
        return Projectile;
    }

    public Archetype.Projectile? Projectile;
    public Archetype.Projectile RequiredProjectile => Projectile ?? throw new InvalidOperationException("The launcher has no projectile.");
    public float TimeSinceFire;
    public List<LauncherEquip.Barrel> Barrels = [];

    private const float TimeSinceFireLimit = 10000.0f;

    protected LauncherEquip(EquipType type, EquippedObject owner, ushort id, Archetype.Launcher archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
        Projectile = (Archetype.Projectile?)Archetype.GetEquipment(new ArchetypeId(LauncherArchetype().ProjectileArchetype.Id));
        if (Projectile == null)
        {
            Log.Error($"Failed to find projectile archetype for gun.  Archetype is \"{LauncherArchetype().ProjectileArchetype.GetString()}\"");
        }
        else
        {
            Projectile.Load();
        }
    }

    protected override void Destruct()
    {
        Destroy();
        if (Projectile != null)
        {
            Projectile.Release();
        }
        base.Destruct();
    }

    public Archetype.Launcher LauncherArchetype()
    {
        return (Archetype.Launcher)archetype;
    }

    public new static LauncherEquip? Cast(Equip? equip)
    {
        if (equip != null && (equip.GetType() == EquipType.Gun || equip.GetType() == EquipType.MineDropper ||
            equip.GetType() == EquipType.CountermeasureDropper))
        {
            return (LauncherEquip)equip;
        }
        return null;
    }

    public override bool Update(float delta, UpdateLevel level)
    {
        if (TimeSinceFire < TimeSinceFireLimit)
        {
            TimeSinceFire += delta;
        }
        return base.Update(delta, level);
    }

    public override void GetStatus(ref EquipStatus status)
    {
        base.GetStatus(ref status);
        if (!status.Destroyed && !status.Disabled)
        {
            if (GetAmmoCount() == 0)
            {
                status.NoAmmo = true;
            }
            else
            {
                if (PowerNeedsMet())
                {
                    status.Powered = true;
                }
                if (RefireDelayElapsed())
                {
                    status.RefireReady = true;
                }
            }
        }
    }

    public override bool IsDisabled()
    {
        if (Owner.Recovers)
        {
            return GetRelativeHealth() <= 0.0f;
        }
        return false;
    }

    public override bool Connect(string hardpoint)
    {
        if (!base.Connect(hardpoint))
        {
            return false;
        }

        for (uint barrelNumber = 1; barrelNumber < 100; barrelNumber++)
        {
            EngineInstance? fireHardpoint = null;
            HardpointInfo hardpointInfo = default;

            string barrelName = $"HPFire{barrelNumber:00}";
            if (!Hierarchy.FindHardpointInObjectSpace(GetRootInstance(), barrelName, ref fireHardpoint, ref hardpointInfo) || fireHardpoint == null)
            {
                if (barrelNumber == 1)
                {
                    Log.Error($"{archetype.ArchetypeFile.Value} has no HpFire01 hardpoint.");
                    return false;
                }
                break;
            }

            Barrels.Add(new LauncherEquip.Barrel { Hardpoint = fireHardpoint, Orientation = hardpointInfo.Orientation, Position = hardpointInfo.Point });
        }

        return true;
    }

    protected override void Disconnect()
    {
        Barrels.Clear();
        base.Disconnect();
    }

    public virtual float GetPowerDrawPerFire()
    {
        return GetProjectilesPerFire() * LauncherArchetype().PowerUsage;
    }

    public virtual FireResult Fire(in Vector target)
    {
        FireResult result = CanFire(target);
        if (result != FireResult.RefireDelay)
        {
            TimeSinceFire = 0.0f;
        }
        return result;
    }

    public virtual void ConsumeFireResources()
    {
        uint count = GetProjectilesPerFire();
        DrawAmmoFromCargo((int)count);
        DrawPower((int)count);
    }

    public virtual List<ProjectileLaunchInfo> ComputeLaunchInfo(in Vector target)
    {
        uint count = GetProjectilesPerFire();
        List<ProjectileLaunchInfo> launches = [];
        for (uint barrel = 0; barrel < count; barrel++)
        {
            ProjectileLaunchInfo launch = new ProjectileLaunchInfo();
            launches.Add(launch);
            ComputeLaunchInfoOneBarrel(launch, (int)barrel, target);
        }
        return launches;
    }

    protected virtual void ComputeLaunchInfoOneBarrel(ProjectileLaunchInfo launch, int barrel, in Vector target)
    {
        Vector ownerVelocity = Owner.GetVelocity();
        Vector velocity = default;
        ComputeProjectilePositionAndVelocityOneBarrel(ref launch.Position, ref velocity, barrel, target);
        launch.Velocity = ownerVelocity + velocity;
        launch.Orientation = OrientationMatrices.Look(velocity);
    }

    public void ComputeProjectilePositionAndVelocityOneBarrel(ref Vector position, ref Vector velocity, int barrel, in Vector target)
    {
        Vector barrelPosition = GetBarrelWorldPosition((uint)barrel);
        Vector direction = target - barrelPosition;
        direction.Resize(LauncherArchetype().MuzzleVelocity);
        position = barrelPosition;
        velocity = direction;
    }

    public virtual int GetAmmoCount()
    {
        if (Projectile == null)
        {
            return 0;
        }
        if (!Projectile.RequiresAmmo)
        {
            return -1;
        }
        foreach (Equip equip in Owner.EquipManager.Equipment(EquipType.Cargo))
        {
            if (equip.GetArchetype().Nickname.Id == Projectile.Nickname.Id)
            {
                return (int)((CargoEquip)equip).GetCount();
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
        if (Projectile == null || !Projectile.RequiresAmmo)
        {
            return;
        }
        foreach (Equip equip in Owner.EquipManager.Equipment(EquipType.Cargo))
        {
            if (equip.GetArchetype().Nickname.Id == Projectile.Nickname.Id)
            {
                ((CargoEquip)equip).RemoveFromStack((uint)count);
                return;
            }
        }
        Log.Warning($"LauncherEquip.DrawAmmoFromCargo({count}): ammo pack not found!");
    }

    protected virtual bool PowerNeedsMet()
    {
        return Owner.Power - GetPowerDrawPerFire() >= 0.0f;
    }

    protected virtual void DrawPower(int count)
    {
        float draw = count * LauncherArchetype().PowerUsage;
        if (draw > 0.0f)
        {
            float power = Owner.Power - draw;
            if (power < 0.0f)
            {
                power = 0.0f;
            }
            Owner.Power = power;
        }
    }

    protected virtual bool RefireDelayElapsed()
    {
        return TimeSinceFire >= LauncherArchetype().RefireDelay;
    }

    public Vector GetBarrelWorldPosition(uint barrel)
    {
        if (IsDestroyed() || barrel >= (uint)Barrels.Count)
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }

        Transform transform = Barrels[(int)barrel].Hardpoint.Transform;
        return transform.RotateTranslate(Barrels[(int)barrel].Position);
    }

    public Vector GetBarrelWorldDirection(uint barrel)
    {
        if (IsDestroyed() || barrel >= (uint)Barrels.Count)
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }

        Matrix3 orientation = Barrels[(int)barrel].Hardpoint.Orientation * Barrels[(int)barrel].Orientation;
        return -orientation.GetK();
    }

    public Vector GetAverageBarrelWorldPosition()
    {
        Vector sum = new Vector(0.0f, 0.0f, 0.0f);
        int count = (int)GetProjectilesPerFire();
        for (int barrel = 0; barrel < count; barrel++)
        {
            sum += GetBarrelWorldPosition((uint)barrel);
        }
        sum /= count;
        return sum;
    }

    public Vector GetAverageBarrelWorldDirection()
    {
        Vector sum = new Vector(0.0f, 0.0f, 0.0f);
        int count = (int)GetProjectilesPerFire();
        for (int barrel = 0; barrel < count; barrel++)
        {
            sum += GetBarrelWorldDirection((uint)barrel);
        }
        sum /= count;
        return sum;
    }

    public uint GetProjectilesPerFire()
    {
        return (uint)Barrels.Count;
    }

    protected virtual FireResult CanFire(in Vector target)
    {
        if (IsDestroyed())
        {
            return FireResult.ObjectDestroyed;
        }

        if (IsDisabled())
        {
            return FireResult.ObjectDisabled;
        }

        if (!RefireDelayElapsed())
        {
            return FireResult.RefireDelay;
        }

        if (!PowerNeedsMet())
        {
            return FireResult.PowerRequirements;
        }

        if (!AmmoNeedsMet())
        {
            return FireResult.AmmoRequirements;
        }

        if (Owner.IsCloaked())
        {
            return FireResult.CloakActive;
        }

        Ship? ship = Ship.Cast(Owner);
        if (ship != null && ship.IsUsingTradelane())
        {
            return FireResult.Tradelane;
        }

        return FireResult.Success;
    }
}
