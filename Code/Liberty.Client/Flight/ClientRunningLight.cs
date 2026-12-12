using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class ClientRunningLight : ClientEquip
{
    public ArchetypeClient.Light? ClientArchetype()
    {
        return Equipment != null ? (ArchetypeClient.Light?)Equipment.GetArchetype()!.ClientObject : null;
    }

    public EffectInstance Light = new();

    protected override void Destruct()
    {
        Light.Delete();
        base.Destruct();
    }

    public ClientRunningLight(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
        if (equipment!.IsActive())
        {
            CreateLight();
        }
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EquipDeactivated:
                if (Light.Alive())
                {
                    Owner!.Effects.Remove(Light);
                }
                break;

            case INotify.Event.EquipActivated:
                if (!Light.Alive())
                {
                    CreateLight();
                }
                break;

            case INotify.Event.EquipDisconnecting:
                Owner!.Effects.Remove(Light);
                break;

            default:
                break;
        }

        base.Notify(@event, data);
    }

    public void CreateLight()
    {
        LightEquip? lightEquipment = (LightEquip?)Equipment;
        FlashLight flash = new FlashLight(Owner == Space.GetPlayer());
        global::Liberty.Engine.Scene.HardpointInfo placement = default;
        if (lightEquipment!.GetHardpointInfo(ref placement))
        {
            flash.Attach(Owner, lightEquipment.GetParentConnector(false), new Transform(placement.Orientation, placement.Point));
            if (flash.Init(ClientArchetype()))
            {
                EffectInstance temporary = new EffectInstance(flash);
                Light.CopyFrom(temporary);
                temporary.Delete();
                Owner!.Effects.Add(Light);
            }
        }
        flash.Release();
    }
}
