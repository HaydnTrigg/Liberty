namespace Liberty.Game.Server.Space;

public class ServerCounterMeasureDropper : ServerLauncher
{
    public ServerCounterMeasureDropper(Equip? equipment, ServerEquippedObject? owner) : base(equipment, owner)
    {
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        if (@event != INotify.Event.CountermeasureAutoFire)
        {
            base.Notify(@event, data);
            return;
        }

        if (Owner.CommonSimpleObject().GetOwnerPlayer() == 0)
        {
            ushort id = Equipment.GetId();
            Owner.FireWeapons(new global::System.ReadOnlySpan<ushort>(in id), 1, null, -1);
        }
    }

    public override bool Fire(in Vector target)
    {
        if (Equipment == null || Equipment.IsDestroyed() || Owner.IsDead())
        {
            return false;
        }

        CounterMeasureDropperEquip dropper = (CounterMeasureDropperEquip)Equipment;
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
        CounterMeasureDropperEquip dropper = (CounterMeasureDropperEquip)Equipment;

        CounterMeasureLaunch counterMeasure = new CounterMeasureLaunch();
        counterMeasure.OwnerId = Owner.GetId();
        counterMeasure.CounterMeasure = dropper.CounterMeasureArchetype();
        counterMeasure.LauncherId = Equipment.GetId();

        foreach (ProjectileLaunchInfo launch in LaunchInfo(dropper, target))
        {
            FillLaunch(counterMeasure, launch);
            Owner.StarSystem.LaunchCountermeasure(counterMeasure);
        }
    }
}
