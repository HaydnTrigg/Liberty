using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientRepairDroid : ClientEquip
{
    public ArchetypeClient.RepairDroid? ClientArchetype()
    {
        return Equipment != null ? (ArchetypeClient.RepairDroid?)Equipment.GetArchetype()!.ClientObject : null;
    }

    public EffectInstance ActiveEffect = new();

    public ClientRepairDroid(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
    }

    protected override void Destruct()
    {
        ActiveEffect.Delete();
        base.Destruct();
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EquipDeactivated:
                Owner!.Effects.Remove(ActiveEffect);
                if (Space.GetPlayer() == Owner && !Owner.IsVanished())
                {
                    Messaging.Say(Equipment!.GetHitPoints() > 0.0f ? s_repairDroidDeactivated : s_repairDroidExhausted);
                }
                break;

            case INotify.Event.EquipActivated:
                ActiveEffect.Stop();
                CreateEffectFactory.Basic.Create(ClientArchetype()!.ActiveEffect, Owner, Owner!.GetIndex(), Transform.Identity, ActiveEffect);
                if (Space.GetPlayer() == Owner && !Owner.IsVanished())
                {
                    Messaging.Say(s_repairDroidActivated);
                }
                break;

            default:
                break;
        }

        base.Notify(@event, data);
    }

    internal static readonly uint s_repairDroidActivated = NicknameId.Create("repair_droid_activated");

    internal static readonly uint s_repairDroidDeactivated = NicknameId.Create("repair_droid_deactivated");

    internal static readonly uint s_repairDroidExhausted = NicknameId.Create("repair_droid_exhausted");
}
