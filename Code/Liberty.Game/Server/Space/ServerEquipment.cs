using System;
using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Server.Space;

public class ServerEquipment : INotify
{
    public Equip? Equipment;
    public readonly ServerEquippedObject Owner;

    public Equip RequiredEquipment => Equipment ?? throw new InvalidOperationException("The server equipment lost its equipment.");

    public ServerEquipment(Equip equipment, ServerEquippedObject owner)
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

    public virtual void Notify(Notification notification)
    {
        if (notification is EquipDisconnectingNotification)
        {
            RequiredEquipment.NotifyDisconnecting(this);
            Equipment = null;
        }
    }
}
