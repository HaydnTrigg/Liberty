using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientMineDropper : ClientLauncher
{
    public ClientMineDropper(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
    }

    public override void Notify(Notification notification)
    {
        if (notification is EquipDisconnectingNotification && OwnerIsLivingPlayer())
        {
            Messaging.Say(s_mineDropperDestroyed);
        }

        base.Notify(notification);
    }

    internal static readonly uint s_mineDropperDestroyed = NicknameId.Create("mine_dropper_destroyed");
}
