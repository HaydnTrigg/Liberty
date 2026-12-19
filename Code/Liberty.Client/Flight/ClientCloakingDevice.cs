using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientCloakingDevice : ClientEquip
{
    public ClientCloakingDevice(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
    }

    public override void Delete()
    {
        InstanceAppearance.Restore(Owner.GetInstance());
        base.Delete();
    }

    private CloakingDeviceEquip RequiredCloak => (CloakingDeviceEquip)RequiredEquipment;

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case EquipDeactivatedNotification:
                InstanceAppearance.Restore(Owner.GetInstance());
                CreateEffectFactory.Basic.Create(RequiredCloak.CloakingDeviceArchetype().CloakinFx, Owner.GetTransform(), Owner.GetVelocity(),
                    null);
                break;

            case EquipActivatedNotification:
                CreateEffectFactory.Basic.Create(RequiredCloak.CloakingDeviceArchetype().CloakoutFx, Owner, RequiredCloak.GetRootInstance(), Transform.Identity, null);
                break;

            default:
                break;
        }

        base.Notify(notification);
    }
}
