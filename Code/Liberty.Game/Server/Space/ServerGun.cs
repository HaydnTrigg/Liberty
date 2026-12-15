namespace Liberty.Game.Server.Space;

public class ServerGun : ServerLauncher
{
    public ServerGun(Equip equipment, ServerEquippedObject owner) : base(equipment, owner)
    {
    }

    public override bool Fire(in Vector target)
    {
        if (Equipment == null || Equipment.IsDestroyed() || Owner.IsDead())
        {
            return false;
        }

        GunEquip gun = (GunEquip)RequiredEquipment;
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

    public override void FireForward(ClientId client)
    {
        Vector target = ForwardTarget(RequiredEquipment);
        bool fired = Fire(target);

        StarSystem? system = Owner.GetSystem();
        if (fired && system != null)
        {
            if (!GameMode.IsSinglePlayer())
            {
                SimpleObject? @object = null;
                ushort part = SubObjectIds.None;
                ((GunEquip)RequiredEquipment).GetTarget(ref @object, ref part);
                if (@object != null)
                {
                    target = @object.GetTransform().InverseRotateTranslate(target);
                }
            }

            global::System.Collections.Generic.List<ushort> guns = [RequiredEquipment.GetId()];
            system.GunsFired(Owner.GetId(), guns, target, client);
        }
    }

    public override bool FireRemote(in Vector target)
    {
        if (!CanFireRemote())
        {
            return false;
        }

        if (((GunEquip)RequiredEquipment).MunitionArchetype().Seeker != Archetype.Munition.SeekerType.None)
        {
            LaunchMunitions(target);
        }
        return true;
    }

    public void LaunchMunitions(in Vector target)
    {
        GunEquip gun = (GunEquip)RequiredEquipment;

        MunitionLaunch munition = new MunitionLaunch { Munition = gun.MunitionArchetype() };
        munition.OwnerId = Owner.GetId();
        munition.LauncherId = RequiredEquipment.GetId();

        foreach (ProjectileLaunchInfo launch in LaunchInfo(gun, target))
        {
            FillLaunch(munition, launch);
            munition.TargetId = launch.Target != null ? launch.Target.GetId() : ObjectId.None;
            munition.TargetSubObject = launch.TargetSubObjectId;
            Owner.RequiredSystem.LaunchMunition(munition);
        }
    }

    public void LaunchProjectiles(in Vector target)
    {
        GunEquip gun = (GunEquip)RequiredEquipment;
        ProjectileLaunch projectile = new ProjectileLaunch { Munition = gun.MunitionArchetype() };
        projectile.OwnerId = Owner.GetId();

        foreach (ProjectileLaunchInfo launch in LaunchInfo(gun, target))
        {
            FillLaunch(projectile, launch);
            Owner.RequiredSystem.LaunchProjectiles(projectile);
        }
    }
}
