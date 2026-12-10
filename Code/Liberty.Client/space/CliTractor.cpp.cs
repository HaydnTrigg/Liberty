
namespace Liberty.Client;
using static Liberty.Client.CliTractor_cpp;

public partial class CliTractor
{
    public CliTractor(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        operatingEffect = null;
        completeSound = null;

        if (!cliarch()!.operatingEffect.IsEmpty())
        {
            operatingEffect = EffectArch_Find(cliarch()!.operatingEffect.id);
            if (operatingEffect != null)
            {
                operatingEffect.AddRef(true);
            }
        }
        if (!cliarch()!.tractorCompleteSnd.IsEmpty())
        {
            completeSound = SoundArch_Find(cliarch()!.tractorCompleteSnd);
            if (completeSound != null)
            {
                completeSound.AddRef();
            }
        }
    }

    protected override void Destruct()
    {
        if (operatingEffect != null)
        {
            operatingEffect.Release();
        }
        if (completeSound != null)
        {
            completeSound.Release();
        }
        operating.Delete();
        beam.Delete();
        base.Destruct();
    }

    public override void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EQUIP_DISCONNECTING:
                owner!.effects.remove(beam);
                owner.effects.remove(operating);
                break;

            case INotify.Event.EQUIP_ACTIVATED:
                start_beam();
                if (operatingEffect != null)
                {
                    Transform transform = Transform.Identity;
                    basicEffectFactory.create(operatingEffect, owner, owner!.get_index(), transform, operating);
                }
                break;

            case INotify.Event.EQUIP_DEACTIVATED:
                {
                    SoundParams @params = new SoundParams();
                    @params.position = tractor()!.GetSourcePos();
                    @params.is_3d = 1;
                    Sound_Play(completeSound, @params, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>(), false);
                }
                owner!.effects.remove(beam);
                owner.effects.remove(operating);
                break;

            case INotify.Event.TRACTOR_REFUSED:
                if (owner == Space_GetPlayer() && tractor()!.CountActiveArms() == 0)
                {
                    SayFailure((TractorFailureCode)data!);
                }
                break;

            case INotify.Event.TRACTOR_ARM_FAILED:
                if (owner == Space_GetPlayer() && tractor()!.CountActiveArms() == 1)
                {
                    SayFailure(((TractorArm)data!).GetErrorCode());
                }
                break;

            default:
                break;
        }

        base.notify(@event, data);
    }

    public void item_tractored(uint item, uint count)
    {
        if (equip == null || equip.IsDestroyed())
        {
            return;
        }

        CETractor? equipment = tractor();
        TractorArm? arm = equipment!.GetTractorArm(item);
        if (arm != null)
        {
            CLoot? loot = arm.GetTarget();
            int left = loot != null ? (int)(loot.get_units() - count) : 0;
            if (left > 0)
            {
                return;
            }
            if (owner == Space_GetPlayer() || !global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                equipment.RemoveTarget(item);
            }
        }
    }

    public bool start_beam()
    {
        TractorEffect effect = new TractorEffect();
        bool started = effect.init(this);
        if (started)
        {
            EffectInstance temporary = new EffectInstance(effect);
            owner!.effects.add(temporary);
            temporary.Delete();
            EffectInstance temporary1 = new EffectInstance(effect);
            beam.CopyFrom(temporary1);
            temporary1.Delete();
        }
        effect.release();
        return started;
    }
}

internal static partial class CliTractor_cpp
{
    internal static readonly uint NNV_TRACTOR_FAILURE = CreateID("nnv_tractor_failure");
    internal static readonly uint TARGET_OUT_OF_RANGE = CreateID("target_out_of_range");

    internal static void SayFailure(TractorFailureCode code)
    {
        switch (code)
        {
            case TractorFailureCode.TRACTOR_OUT_OF_RANGE:
                Messaging_Say(TARGET_OUT_OF_RANGE, false);
                break;

            case TractorFailureCode.TRACTOR_NO_CARGO_ROOM:
            case TractorFailureCode.TRACTOR_NO_BATTERY_ROOM:
            case TractorFailureCode.TRACTOR_NO_REPAIR_KIT_ROOM:
            case TractorFailureCode.TRACTOR_NO_AMMO_ROOM:
                Messaging_Say(NNV_TRACTOR_FAILURE, false);
                break;

            default:
                break;
        }
    }
}
