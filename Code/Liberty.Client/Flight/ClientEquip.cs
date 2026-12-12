namespace Liberty.Client.Flight;

public class ClientEquip : INotify
{
    public Equip? Equipment;
    public ClientGameObject? Owner;
    public Archetype.Explosion? SeparationExplosion;

    public ClientEquip(Equip? equipment, ClientGameObject? owner)
    {
        this.Equipment = equipment;
        this.Owner = owner;
        SeparationExplosion = null;

        equipment!.ConnectClientEquip(this);
        AttachedEquip? attached = AttachedEquip.Cast(equipment);
        if (attached != null && !attached.AttachedEquipmentArchetype()!.SeparationExplosion.IsEmpty())
        {
            SeparationExplosion = Archetype.GetExplosion(attached.AttachedEquipmentArchetype()!.SeparationExplosion);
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

    public virtual void Notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EquipDisconnecting)
        {
            Equipment!.NotifyDisconnecting(this);
            Equipment = null;
        }
    }

    public virtual bool Update(float deltaTime)
    {
        return Equipment != null;
    }

    public bool OwnerIsLivingPlayer()
    {
        return Owner == Space.GetPlayer() && !Owner!.IsVanished() && Ship.Cast(Owner)!.GetHitPoints() > 0.0f;
    }
}
