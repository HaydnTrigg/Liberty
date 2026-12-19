using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientRepairDroid : ClientEquip
{
    public readonly EffectInstance ActiveEffect = new();

    public ClientRepairDroid(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
    }

    public override void Delete()
    {
        ActiveEffect.Delete();
        base.Delete();
    }

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case EquipDeactivatedNotification:
                Owner.Effects.Remove(ActiveEffect);
                if (Space.GetPlayer() == Owner && !Owner.IsVanished())
                {
                    Messaging.Say(RequiredEquipment.GetHitPoints() > 0.0f ? s_repairDroidDeactivated : s_repairDroidExhausted);
                }
                break;

            case EquipActivatedNotification:
                ActiveEffect.Stop();
                CreateEffectFactory.Basic.Create(RequiredClientArchetype.ActiveEffect, Owner, Owner.GetInstance(), Transform.Identity, ActiveEffect);
                if (Space.GetPlayer() == Owner && !Owner.IsVanished())
                {
                    Messaging.Say(s_repairDroidActivated);
                }
                break;

            default:
                break;
        }

        base.Notify(notification);
    }

    internal static readonly uint s_repairDroidActivated = NicknameId.Create("repair_droid_activated");

    internal static readonly uint s_repairDroidDeactivated = NicknameId.Create("repair_droid_deactivated");

    internal static readonly uint s_repairDroidExhausted = NicknameId.Create("repair_droid_exhausted");

    public ArchetypeClient.RepairDroid RequiredClientArchetype => RequiredEquipment.GetArchetype().RequireClientObject<ArchetypeClient.RepairDroid>();
}
