using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientCounterMeasureDropper : ClientLauncher
{
    public ClientCounterMeasureDropper(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
    }

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case CountermeasureAutoFireNotification:
                if (Owner.OwnerPlayer() == Player.ClientId)
                {
                    ushort id = RequiredEquipment.GetId();
                    Owner.FireWeapons(new global::System.ReadOnlySpan<ushort>(in id), 1, null, Player.ClientId);
                }
                break;

            case EquipDisconnectingNotification:
                if (OwnerIsLivingPlayer())
                {
                    Messaging.Say(s_countermeasureDropperDestroyed);
                }
                break;

            default:
                break;
        }

        base.Notify(notification);
    }

    internal static readonly uint s_countermeasureDropperDestroyed = NicknameId.Create("countermeasure_dropper_destroyed");
}
