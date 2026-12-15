using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Server.Space;

public class ServerTractor : ServerEquipment
{
    public ServerTractor(Equip equipment, ServerEquippedObject owner) : base(equipment, owner)
    {
    }

    public override void Notify(Notification notification)
    {
        if (notification is TractoredLootArrivedNotification arrived)
        {
            Loot? loot = arrived.Arm.GetTarget();
            if (loot != null)
            {
                int count = ((Ship)Owner.CommonSimpleObject()).GetSpaceForCargoType(loot.RequiredContents);
                if (count != 0)
                {
                    ServerObject? @object = Owner.RequiredSystem.Find(loot.GetId(), [ObjectType.Loot]);
                    if (@object != null && !@object.IsDead())
                    {
                        Owner.RequiredSystem.TractorIn(@object, Owner, count, RequiredEquipment.GetId());
                    }
                }
            }
        }

        base.Notify(notification);
    }
}
