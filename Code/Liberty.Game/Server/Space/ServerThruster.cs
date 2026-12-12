namespace Liberty.Game.Server.Space;

public class ServerThruster : ServerEquipment
{
    public ServerThruster(Equip? equipment, ServerEquippedObject? owner) : base(equipment, owner)
    {
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        if (@event != INotify.Event.NotEnoughPower)
        {
            base.Notify(@event, data);
            return;
        }

        if (Owner.CommonSimpleObject().GetOwnerPlayer() == 0)
        {
            Owner.ToggleThrusters(false, 0);
        }
    }
}
