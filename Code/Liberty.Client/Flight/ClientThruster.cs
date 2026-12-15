using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientThruster : ClientEquip
{
    public EffectInstance Flame = new();

    protected override void Destruct()
    {
        Flame.Delete();
        base.Destruct();
    }

    public ClientThruster(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
        ThrusterEquip thruster = (ThrusterEquip)this.RequiredEquipment;
        ArchetypeClient.Thruster clientArchetype =
            (ArchetypeClient.Thruster)thruster.GetArchetype().RequiredClientObject;
        if (clientArchetype.HardpointParticles.Value.Length != 0 && !clientArchetype.Particles.IsEmpty())
        {
            int index = default;
            global::Liberty.Engine.Scene.HardpointInfo placement = default;
            if (Hierarchy.FindHardpointInParentSpace(thruster.GetRootIndex(), clientArchetype.HardpointParticles, ref index, ref placement))
            {
                CreateEffectFactory.Basic.Create(clientArchetype.Particles, this.Owner, index, new Transform(placement.Orientation, placement.Point),
                    Flame);
            }
            else
            {
                GameLog.Warning($"Thruster hardpoint not found: {clientArchetype.HardpointParticles.Value}");
            }
        }
    }

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case EquipDisconnectingNotification:
                if (OwnerIsLivingPlayer())
                {
                    Messaging.Say(s_thrusterDestroyed);
                }
                Owner.Effects.Remove(Flame);
                break;

            case EquipActivatedNotification:
                if (Flame.Effect != null)
                {
                    Flame.Effect.SetStrength(1.0f);
                }
                break;

            case EquipDeactivatedNotification:
                if (Flame.Effect != null)
                {
                    Flame.Effect.SetStrength(0.0f);
                }
                break;

            case NotEnoughPowerNotification:
                if (Owner.OwnerPlayer() == Player.ClientId)
                {
                    Owner.ToggleThrusters(false, Player.ClientId);
                }
                break;

            default:
                break;
        }

        base.Notify(notification);
    }

    internal static readonly uint s_thrusterDestroyed = NicknameId.Create("thruster_destroyed");
}
