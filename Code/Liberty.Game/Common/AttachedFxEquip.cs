using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class AttachedFxEquip : ExternalEquip
{
    public AttachedFxEquip(EquippedObject owner, ushort id, Archetype.AttachedFxEquip archetype, bool temporary) : base(EquipType.AttachedFx, owner, id, archetype, temporary)
    {
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public override void NotifyCollisionGroupDestroyed(ushort group)
    {
        if (IsUnderCollisionGroup(this, Owner, ParentConnector, group))
        {
            Disconnect();
            Notify(new EquipDisconnectingNotification());
        }
    }
}
