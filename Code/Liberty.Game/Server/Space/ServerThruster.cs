using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Server.Space;

public class ServerThruster : ServerEquipment
{
    public ServerThruster(Equip equipment, ServerEquippedObject owner) : base(equipment, owner)
    {
    }

    public override void Notify(Notification notification)
    {
        if (notification is not NotEnoughPowerNotification)
        {
            base.Notify(notification);
            return;
        }

        if (Owner.CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
        {
            Owner.ToggleThrusters(false, ClientId.None);
        }
    }
}
