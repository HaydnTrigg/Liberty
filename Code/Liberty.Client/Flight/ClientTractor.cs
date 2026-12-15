using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientTractor : ClientEquip
{
    public EffectInstance Beam = new();

    public EffectInstance Operating = new();

    public EffectArchetype? OperatingEffect;

    public ArchetypeClient.SoundArchetype? CompleteSound;

    internal static readonly uint s_tractorFailure = NicknameId.Create("nnv_tractor_failure");

    internal static readonly uint s_targetOutOfRange = NicknameId.Create("target_out_of_range");

    internal static void SayFailure(TractorFailureCode code)
    {
        switch (code)
        {
            case TractorFailureCode.OutOfRange:
                Messaging.Say(s_targetOutOfRange);
                break;

            case TractorFailureCode.NoCargoRoom:
            case TractorFailureCode.NoBatteryRoom:
            case TractorFailureCode.NoRepairKitRoom:
            case TractorFailureCode.NoAmmoRoom:
                Messaging.Say(s_tractorFailure);
                break;

            default:
                break;
        }
    }

    public ClientTractor(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
        OperatingEffect = null;
        CompleteSound = null;

        if (!RequiredClientArchetype.OperatingEffect.IsEmpty())
        {
            OperatingEffect = EffectArchetype.Find(RequiredClientArchetype.OperatingEffect.Id);
            if (OperatingEffect != null)
            {
                OperatingEffect.AddRef();
            }
        }
        if (!RequiredClientArchetype.TractorCompleteSound.IsEmpty())
        {
            CompleteSound = ArchetypeClient.IniSound.Find(RequiredClientArchetype.TractorCompleteSound);
            if (CompleteSound != null)
            {
                CompleteSound.AddRef();
            }
        }
    }

    protected override void Destruct()
    {
        if (OperatingEffect != null)
        {
            OperatingEffect.Release();
        }
        if (CompleteSound != null)
        {
            CompleteSound.Release();
        }
        Operating.Delete();
        Beam.Delete();
        base.Destruct();
    }

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case EquipDisconnectingNotification:
                Owner.Effects.Remove(Beam);
                Owner.Effects.Remove(Operating);
                break;

            case EquipActivatedNotification:
                StartBeam();
                if (OperatingEffect != null)
                {
                    Transform transform = Transform.Identity;
                    CreateEffectFactory.Basic.Create(OperatingEffect, Owner, Owner.GetIndex(), transform, Operating);
                }
                break;

            case EquipDeactivatedNotification:
                {
                    PlayOptions parameters = new PlayOptions();
                    parameters.Position = RequiredTractor.GetSourcePosition();
                    parameters.Is3d = true;
                    Sound.Play(CompleteSound, parameters, false);
                }
                Owner.Effects.Remove(Beam);
                Owner.Effects.Remove(Operating);
                break;

            case TractorRefusedNotification refused:
                if (Owner == Space.GetPlayer() && RequiredTractor.CountActiveArms() == 0)
                {
                    SayFailure(refused.Code);
                }
                break;

            case TractorArmFailedNotification failed:
                if (Owner == Space.GetPlayer() && RequiredTractor.CountActiveArms() == 1)
                {
                    SayFailure(failed.Arm.GetErrorCode());
                }
                break;

            default:
                break;
        }

        base.Notify(notification);
    }

    public void ItemTractored(ObjectId item, uint count)
    {
        if (Equipment == null || Equipment.IsDestroyed())
        {
            return;
        }

        TractorEquip equipment = RequiredTractor;
        TractorArm? arm = equipment.GetTractorArm(item);
        if (arm != null)
        {
            Loot? loot = arm.GetTarget();
            int unitsLeft = loot != null ? (int)(loot.GetUnits() - count) : 0;
            if (unitsLeft > 0)
            {
                return;
            }
            if (Owner == Space.GetPlayer() || !GameMode.IsSinglePlayer())
            {
                equipment.RemoveTarget(item);
            }
        }
    }

    public void StartBeam()
    {
        TractorEffect effect = new TractorEffect();
        bool started = effect.Init(this);
        if (started)
        {
            EffectInstance temporary = new EffectInstance(effect);
            Owner.Effects.Add(temporary);
            temporary.Delete();
            EffectInstance beamCopy = new EffectInstance(effect);
            Beam.CopyFrom(beamCopy);
            beamCopy.Delete();
        }
        effect.Release();
    }

    public TractorEquip RequiredTractor => (TractorEquip)RequiredEquipment;

    public ArchetypeClient.Tractor RequiredClientArchetype => RequiredEquipment.GetArchetype().RequireClientObject<ArchetypeClient.Tractor>();
}
