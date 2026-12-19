using System;
using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientEquip : INotify
{
    public Equip? Equipment;
    public readonly ClientGameObject Owner;
    public Archetype.Explosion? SeparationExplosion;
    public uint DestroyedMessage;

    public ClientEquip(Equip equipment, ClientGameObject owner)
    {
        this.Equipment = equipment;
        this.Owner = owner;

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

    public virtual void Delete()
    {
        Equipment?.NotifyDisconnecting(this);
        if (SeparationExplosion != null)
        {
            ExplosionResources.Release(SeparationExplosion);
        }
    }

    public virtual void Notify(Notification notification)
    {
        if (notification is EquipDisconnectingNotification)
        {
            if (!NicknameId.IsNull(DestroyedMessage) && OwnerIsLivingPlayer())
            {
                Messaging.Say(DestroyedMessage);
            }
            RequiredEquipment.NotifyDisconnecting(this);
            Equipment = null;
        }
    }

    public virtual bool Update(float deltaTime) => Equipment != null;

    public bool OwnerIsLivingPlayer() =>
        Owner == Space.GetPlayer() && !Owner.IsVanished() && ((Ship)Owner.RequiredCommonObject).GetHitPoints() > 0.0f;

    internal static readonly uint s_mineDropperDestroyed = NicknameId.Create("mine_dropper_destroyed");

    internal static readonly uint s_shieldDestroyed = NicknameId.Create("shield_destroyed");

    public Equip RequiredEquipment => Equipment ?? throw new InvalidOperationException("The equipment is disconnected.");
}
