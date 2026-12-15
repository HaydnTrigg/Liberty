using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class LightEquip : ExternalEquip
{
    public LightEquip(EquippedObject owner, ushort id, Archetype.Light archetype, bool temporary) : base(EquipType.Light, owner, id, archetype, temporary)
    {
        if (archetype.AlwaysOn)
        {
            base.Activate(true);
        }
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public Archetype.Light LightArchetype()
    {
        return (Archetype.Light)archetype;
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
