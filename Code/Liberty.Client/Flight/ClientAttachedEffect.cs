using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class ClientAttachedEffect : ClientEquip
{
    public ArchetypeClient.AttachedEffect? ClientArchetype()
    {
        return Equipment != null ? (ArchetypeClient.AttachedEffect?)Equipment.GetArchetype()!.ClientObject : null;
    }

    public EffectInstance Effect = new();

    protected override void Destruct()
    {
        Effect.Delete();
        base.Destruct();
    }

    public ClientAttachedEffect(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
        if (!ClientArchetype()!.Particles.IsEmpty())
        {
            AttachedFxEquip? effectEquipment = (AttachedFxEquip?)this.Equipment;
            global::Liberty.Engine.Scene.HardpointInfo placement = default;
            if (effectEquipment!.GetHardpointInfo(ref placement))
            {
                CreateEffectFactory.Basic.Create(ClientArchetype()!.Particles, this.Owner, effectEquipment.GetParentConnector(false),
                    new Transform(placement.Orientation, placement.Point), Effect);
            }
        }
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EquipDisconnecting)
        {
            Owner!.Effects.Remove(Effect);
        }

        base.Notify(@event, data);
    }

    public override bool Update(float deltaTime)
    {
        if (Equipment != null && !Equipment.IsDestroyed() && Effect.Effect != null && ClientArchetype()!.UseThrottle && Ship.Cast(Owner) != null)
        {
            Effect.Effect.SetStrength(Ship.Cast(Owner)!.GetThrottle());
        }
        return base.Update(deltaTime);
    }
}
