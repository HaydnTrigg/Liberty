using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientTractor : ClientEquip
{
    public TractorEquip? Tractor()
    {
        return (TractorEquip?)Equipment;
    }

    public ArchetypeClient.Tractor? ClientArchetype()
    {
        return Equipment != null ? (ArchetypeClient.Tractor?)Equipment.GetArchetype()!.ClientObject : null;
    }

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

    public ClientTractor(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
        OperatingEffect = null;
        CompleteSound = null;

        if (!ClientArchetype()!.OperatingEffect.IsEmpty())
        {
            OperatingEffect = EffectArchetype.Find(ClientArchetype()!.OperatingEffect.Id);
            if (OperatingEffect != null)
            {
                OperatingEffect.AddRef();
            }
        }
        if (!ClientArchetype()!.TractorCompleteSound.IsEmpty())
        {
            CompleteSound = ArchetypeClient.IniSound.Find(ClientArchetype()!.TractorCompleteSound);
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

    public override void Notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EquipDisconnecting:
                Owner!.Effects.Remove(Beam);
                Owner.Effects.Remove(Operating);
                break;

            case INotify.Event.EquipActivated:
                StartBeam();
                if (OperatingEffect != null)
                {
                    Transform transform = Transform.Identity;
                    CreateEffectFactory.Basic.Create(OperatingEffect, Owner, Owner!.GetIndex(), transform, Operating);
                }
                break;

            case INotify.Event.EquipDeactivated:
                {
                    PlayOptions parameters = new PlayOptions();
                    parameters.Position = Tractor()!.GetSourcePosition();
                    parameters.Is3d = true;
                    Sound.Play(CompleteSound, parameters, false);
                }
                Owner!.Effects.Remove(Beam);
                Owner.Effects.Remove(Operating);
                break;

            case INotify.Event.TractorRefused:
                if (Owner == Space.GetPlayer() && Tractor()!.CountActiveArms() == 0)
                {
                    SayFailure((TractorFailureCode)data!);
                }
                break;

            case INotify.Event.TractorArmFailed:
                if (Owner == Space.GetPlayer() && Tractor()!.CountActiveArms() == 1)
                {
                    SayFailure(((TractorArm)data!).GetErrorCode());
                }
                break;

            default:
                break;
        }

        base.Notify(@event, data);
    }

    public void ItemTractored(uint item, uint count)
    {
        if (Equipment == null || Equipment.IsDestroyed())
        {
            return;
        }

        TractorEquip? equipment = Tractor();
        TractorArm? arm = equipment!.GetTractorArm(item);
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
            Owner!.Effects.Add(temporary);
            temporary.Delete();
            EffectInstance beamCopy = new EffectInstance(effect);
            Beam.CopyFrom(beamCopy);
            beamCopy.Delete();
        }
        effect.Release();
    }
}
