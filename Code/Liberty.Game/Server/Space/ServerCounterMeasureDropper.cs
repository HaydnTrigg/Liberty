using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Server.Space;

public class ServerCounterMeasureDropper : ServerLauncher
{
    public ServerCounterMeasureDropper(Equip equipment, ServerEquippedObject owner) : base(equipment, owner)
    {
    }

    public override void Notify(Notification notification)
    {
        if (notification is not CountermeasureAutoFireNotification)
        {
            base.Notify(notification);
            return;
        }

        if (Owner.CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
        {
            ushort id = RequiredEquipment.GetId();
            Owner.FireWeapons(new global::System.ReadOnlySpan<ushort>(in id), 1, null, ClientId.Local);
        }
    }

    public override bool Fire(in Vector target)
    {
        if (Equipment == null || Equipment.IsDestroyed() || Owner.IsDead())
        {
            return false;
        }

        CounterMeasureDropperEquip dropper = (CounterMeasureDropperEquip)RequiredEquipment;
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
        CounterMeasureDropperEquip dropper = (CounterMeasureDropperEquip)RequiredEquipment;

        CounterMeasureLaunch counterMeasure = new CounterMeasureLaunch { CounterMeasure = (Archetype.CounterMeasure)dropper.RequiredProjectile };
        counterMeasure.OwnerId = Owner.GetId();
        counterMeasure.LauncherId = RequiredEquipment.GetId();

        foreach (ProjectileLaunchInfo launch in LaunchInfo(dropper, target))
        {
            FillLaunch(counterMeasure, launch);
            Owner.RequiredSystem.LaunchCountermeasure(counterMeasure);
        }
    }
}
