using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Engine.Scene;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientAttachedEffect : ClientEquip
{
    public readonly EffectInstance Effect = new();

    public override void Delete()
    {
        Effect.Delete();
        base.Delete();
    }

    public ClientAttachedEffect(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
        if (!RequiredClientArchetype.Particles.IsEmpty())
        {
            AttachedFxEquip effectEquipment = (AttachedFxEquip)this.RequiredEquipment;
            HardpointInfo placement = default;
            if (effectEquipment.GetHardpointInfo(ref placement))
            {
                CreateEffectFactory.Basic.Create(RequiredClientArchetype.Particles, this.Owner, effectEquipment.GetParentConnector(false),
                    new Transform(placement.Orientation, placement.Point), Effect);
            }
        }
    }

    public override void Notify(Notification notification)
    {
        if (notification is EquipDisconnectingNotification)
        {
            Owner.Effects.Remove(Effect);
        }

        base.Notify(notification);
    }

    public override bool Update(float deltaTime)
    {
        if (Equipment != null && !RequiredEquipment.IsDestroyed() && Effect.Effect != null && RequiredClientArchetype.UseThrottle && Ship.Cast(Owner) != null)
        {
            Effect.Effect.SetStrength(((Ship)Owner.RequiredCommonObject).GetThrottle());
        }
        return base.Update(deltaTime);
    }

    public ArchetypeClient.AttachedEffect RequiredClientArchetype => RequiredEquipment.GetArchetype().RequireClientObject<ArchetypeClient.AttachedEffect>();
}
