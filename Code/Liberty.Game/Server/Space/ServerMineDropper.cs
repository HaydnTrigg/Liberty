namespace Liberty.Game.Server.Space;

public class ServerMineDropper : ServerLauncher
{
    public ServerMineDropper(Equip equipment, ServerEquippedObject owner) : base(equipment, owner)
    {
    }

    public override bool Fire(in Vector target)
    {
        if (Equipment == null || Equipment.IsDestroyed() || Owner.IsDead())
        {
            return false;
        }

        MineDropperEquip dropper = (MineDropperEquip)RequiredEquipment;
        if (dropper.Fire(target) != FireResult.Success)
        {
            return false;
        }
        dropper.ConsumeFireResources();
        Launch(target);
        return true;
    }

    public override bool FireRemote(in Vector target)
    {
        if (!CanFireRemote())
        {
            return false;
        }
        Launch(target);
        return true;
    }

    public void Launch(in Vector target)
    {
        MineDropperEquip dropper = (MineDropperEquip)RequiredEquipment;

        MineLaunch mine = new MineLaunch { Mine = (Archetype.Mine)dropper.RequiredProjectile };
        mine.OwnerId = Owner.GetId();
        mine.LauncherId = RequiredEquipment.GetId();

        foreach (ProjectileLaunchInfo launch in LaunchInfo(dropper, target))
        {
            FillLaunch(mine, launch);
            Owner.RequiredSystem.LaunchMine(mine);
        }
    }
}
