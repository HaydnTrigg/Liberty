using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientCounterMeasureDropper : ClientLauncher
{
    public ClientCounterMeasureDropper(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.CountermeasureAutoFire:
                if (Owner!.OwnerPlayer() == Player.ClientId)
                {
                    ushort id = Equipment!.GetId();
                    Owner.FireWeapons(new global::System.ReadOnlySpan<ushort>(in id), 1, null, (int)Player.ClientId);
                }
                break;

            case INotify.Event.EquipDisconnecting:
                if (OwnerIsLivingPlayer())
                {
                    Messaging.Say(s_countermeasureDropperDestroyed);
                }
                break;

            default:
                break;
        }

        base.Notify(@event, data);
    }

    internal static readonly uint s_countermeasureDropperDestroyed = NicknameId.Create("countermeasure_dropper_destroyed");
}
