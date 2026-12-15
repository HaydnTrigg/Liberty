using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientCloakingDevice : ClientEquip
{
    public ClientCloakingDevice(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
    }

    protected override void Destruct()
    {
        InstanceAppearance.Restore(Owner.GetIndex());
        base.Destruct();
    }

    private CloakingDeviceEquip RequiredCloak => (CloakingDeviceEquip)RequiredEquipment;

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case EquipDeactivatedNotification:
                InstanceAppearance.Restore(Owner.GetIndex());
                CreateEffectFactory.Basic.Create(RequiredCloak.CloakingDeviceArchetype().CloakinFx, Owner.GetTransform(), Owner.GetVelocity(),
                    null);
                break;

            case EquipActivatedNotification:
                CreateEffectFactory.Basic.Create(RequiredCloak.CloakingDeviceArchetype().CloakoutFx, Owner, RequiredCloak.GetRootIndex(), Transform.Identity, null);
                break;

            default:
                break;
        }

        base.Notify(notification);
    }
}
