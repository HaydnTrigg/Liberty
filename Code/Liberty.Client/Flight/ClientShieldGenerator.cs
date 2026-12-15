using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientShieldGenerator : ClientEquip
{
    public ClientShieldGenerator(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
    }

    public override void Notify(Notification notification)
    {
        if (notification is EquipDisconnectingNotification && OwnerIsLivingPlayer())
        {
            Messaging.Say(s_shieldDestroyed);
        }

        base.Notify(notification);
    }

    internal static readonly uint s_shieldDestroyed = NicknameId.Create("shield_destroyed");
}
