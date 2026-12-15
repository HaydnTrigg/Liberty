using System;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientEquip : INotify
{
    public Equip? Equipment;
    public readonly ClientGameObject Owner;
    public Archetype.Explosion? SeparationExplosion;

    public ClientEquip(Equip equipment, ClientGameObject owner)
    {
        this.Equipment = equipment;
        this.Owner = owner;
        SeparationExplosion = null;

        equipment.ConnectClientEquip(this);
        AttachedEquip? attached = AttachedEquip.Cast(equipment);
        if (attached != null && !attached.AttachedEquipmentArchetype().SeparationExplosion.IsEmpty())
        {
            SeparationExplosion = Archetype.GetExplosion(attached.AttachedEquipmentArchetype().SeparationExplosion);
            if (SeparationExplosion != null)
            {
                ExplosionResources.AddReference(SeparationExplosion);
            }
        }
    }

    protected virtual void Destruct()
    {
        if (Equipment != null)
        {
            Equipment.NotifyDisconnecting(this);
        }
        if (SeparationExplosion != null)
        {
            ExplosionResources.Release(SeparationExplosion);
        }
    }

    public void Delete() => Destruct();

    public virtual void Notify(Notification notification)
    {
        if (notification is EquipDisconnectingNotification)
        {
            RequiredEquipment.NotifyDisconnecting(this);
            Equipment = null;
        }
    }

    public virtual bool Update(float deltaTime)
    {
        return Equipment != null;
    }

    public bool OwnerIsLivingPlayer()
    {
        return Owner == Space.GetPlayer() && !Owner.IsVanished() && ((Ship)Owner.RequiredCommonObject).GetHitPoints() > 0.0f;
    }

    public Equip RequiredEquipment => Equipment ?? throw new InvalidOperationException("The equipment is disconnected.");
}
