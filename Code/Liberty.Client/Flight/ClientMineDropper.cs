using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientMineDropper : ClientLauncher
{
    public ClientMineDropper(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EquipDisconnecting && OwnerIsLivingPlayer())
        {
            Messaging.Say(s_mineDropperDestroyed);
        }

        base.Notify(@event, data);
    }

    internal static readonly uint s_mineDropperDestroyed = NicknameId.Create("mine_dropper_destroyed");
}
