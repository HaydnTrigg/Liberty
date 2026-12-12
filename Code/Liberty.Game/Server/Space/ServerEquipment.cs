namespace Liberty.Game.Server.Space;

public class ServerEquipment : INotify
{
    public Equip? Equipment;
    public ServerEquippedObject? Owner;

    public ServerEquipment(Equip? equipment, ServerEquippedObject? owner)
    {
        this.Equipment = equipment;
        this.Owner = owner;
        equipment.ConnectServerEquip(this);
    }

    protected virtual void Destruct()
    {
        if (Equipment != null)
        {
            Equipment.NotifyDisconnecting(this);
        }
    }

    public void Delete() => Destruct();

    public virtual void Update(float delta)
    {
    }

    public virtual void Notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EquipDisconnecting)
        {
            Equipment.NotifyDisconnecting(this);
            Equipment = null;
        }
    }
}
