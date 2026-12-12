namespace Liberty.Client.Flight;

public class ClientCloakingDevice : ClientEquip
{
    public ClientCloakingDevice(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
    }

    protected override void Destruct()
    {
        InstanceAppearance.Restore(Owner!.GetIndex());
        base.Destruct();
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        CloakingDeviceEquip? cloak = (CloakingDeviceEquip?)Equipment;
        switch (@event)
        {
            case INotify.Event.EquipDeactivated:
                InstanceAppearance.Restore(Owner!.GetIndex());
                CreateEffectFactory.Basic.Create(cloak!.CloakingDeviceArchetype()!.CloakinFx, Owner.GetTransform(), Owner.GetVelocity(),
                    null);
                break;

            case INotify.Event.EquipActivated:
                CreateEffectFactory.Basic.Create(cloak!.CloakingDeviceArchetype()!.CloakoutFx, Owner, cloak.GetRootIndex(), Transform.Identity, null);
                break;

            default:
                break;
        }

        base.Notify(@event, data);
    }
}
