namespace Liberty.Game.Server.Space;

public class ServerGun : ServerLauncher
{
    public ServerGun(Equip? equipment, ServerEquippedObject? owner) : base(equipment, owner)
    {
    }

    public override bool Fire(in Vector target)
    {
        if (Equipment == null || Equipment.IsDestroyed() || Owner.IsDead())
        {
            return false;
        }

        GunEquip gun = (GunEquip)Equipment;
        if (gun.Fire(target) != FireResult.Success)
        {
            return false;
        }
        gun.ConsumeFireResources();

        if (gun.MunitionArchetype().Seeker != Archetype.Munition.SeekerType.None)
        {
            LaunchMunitions(target);
        }
        else if (!GameMode.IsSinglePlayer())
        {
            LaunchProjectiles(target);
        }
        return true;
    }

    public override void FireForward(uint client)
    {
        Vector target = ForwardTarget(Equipment);
        bool fired = Fire(target);

        StarSystem? system = Owner.GetSystem();
        if (fired && system != null)
        {
            if (!GameMode.IsSinglePlayer())
            {
                SimpleObject? @object = null;
                ushort part = SubObjectIds.None;
                ((GunEquip)Equipment).GetTarget(ref @object, ref part);
                if (@object != null)
                {
                    target = @object.GetTransform().InverseRotateTranslate(target);
                }
            }

            global::System.Collections.Generic.List<ushort> guns = [Equipment.GetId()];
            system.GunsFired(Owner.GetId(), guns, target, client);
        }
    }

    public override bool FireRemote(in Vector target)
    {
        if (!CanFireRemote())
        {
            return false;
        }

        if (((GunEquip)Equipment).MunitionArchetype().Seeker != Archetype.Munition.SeekerType.None)
        {
            LaunchMunitions(target);
        }
        return true;
    }

    public void LaunchMunitions(in Vector target)
    {
        GunEquip gun = (GunEquip)Equipment;

        MunitionLaunch munition = new MunitionLaunch();
        munition.OwnerId = Owner.GetId();
        munition.Munition = gun.MunitionArchetype();
        munition.LauncherId = Equipment.GetId();

        foreach (ProjectileLaunchInfo launch in LaunchInfo(gun, target))
        {
            FillLaunch(munition, launch);
            munition.TargetId = launch.Target != null ? launch.Target.GetId() : 0;
            munition.TargetSubObject = launch.TargetSubObjectId;
            Owner.StarSystem.LaunchMunition(munition);
        }
    }

    public void LaunchProjectiles(in Vector target)
    {
        GunEquip gun = (GunEquip)Equipment;
        StarSystem? system = Owner.StarSystem;

        ProjectileLaunch projectile = new ProjectileLaunch();
        projectile.OwnerId = Owner.GetId();
        projectile.Munition = gun.MunitionArchetype();

        foreach (ProjectileLaunchInfo launch in LaunchInfo(gun, target))
        {
            FillLaunch(projectile, launch);
            system.LaunchProjectiles(projectile);
        }
    }
}
