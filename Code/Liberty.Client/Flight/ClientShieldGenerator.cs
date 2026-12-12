using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientShieldGenerator : ClientEquip
{
    public ClientShieldGenerator(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EquipDisconnecting && OwnerIsLivingPlayer())
        {
            Messaging.Say(s_shieldDestroyed);
        }

        base.Notify(@event, data);
    }

    internal static readonly uint s_shieldDestroyed = NicknameId.Create("shield_destroyed");
}
