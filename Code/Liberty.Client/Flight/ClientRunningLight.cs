using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Engine.Scene;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientRunningLight : ClientEquip
{
    public readonly EffectInstance Light = new();

    public override void Delete()
    {
        Light.Delete();
        base.Delete();
    }

    public ClientRunningLight(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
        if (equipment.IsActive())
        {
            CreateLight();
        }
    }

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case EquipDeactivatedNotification:
                if (Light.Alive())
                {
                    Owner.Effects.Remove(Light);
                }
                break;

            case EquipActivatedNotification:
                if (!Light.Alive())
                {
                    CreateLight();
                }
                break;

            case EquipDisconnectingNotification:
                Owner.Effects.Remove(Light);
                break;

            default:
                break;
        }

        base.Notify(notification);
    }

    public void CreateLight()
    {
        LightEquip lightEquipment = (LightEquip)RequiredEquipment;
        FlashLight flash = new FlashLight(Owner == Space.GetPlayer());
        HardpointInfo placement = default;
        if (lightEquipment.GetHardpointInfo(ref placement))
        {
            flash.Attach(Owner, lightEquipment.GetParentConnector(false), new Transform(placement.Orientation, placement.Point));
            if (flash.Init(lightEquipment.GetArchetype().RequireClientObject<ArchetypeClient.Light>()))
            {
                EffectInstance temporary = new EffectInstance(flash);
                Light.CopyFrom(temporary);
                temporary.Delete();
                Owner.Effects.Add(Light);
            }
        }
        flash.Release();
    }
}
