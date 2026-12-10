
namespace Liberty.Client;
using static Liberty.Client.CliShield_cpp;

public partial class CliShield
{
    public CliShield(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        collapseSound = null;
        rebuiltSound = null;

        load_sounds();
    }

    protected override void Destruct()
    {
        release_sounds();
        base.Destruct();
    }

    public virtual void load_sounds()
    {
        Archetype_Client.CliEQShieldGenerator? cli = cliarch();
        if (cli != null)
        {
            if (!cli.shieldCollapseSound.IsEmpty())
            {
                collapseSound = SoundArch_Find(cli.shieldCollapseSound);
                collapseSound!.AddRef();
            }
            if (!cli.shieldRebuiltSound.IsEmpty())
            {
                rebuiltSound = SoundArch_Find(cli.shieldRebuiltSound);
                rebuiltSound!.AddRef();
            }
        }
    }

    public virtual void release_sounds()
    {
        if (collapseSound != null)
        {
            collapseSound.Release();
            collapseSound = null;
        }
        if (rebuiltSound != null)
        {
            rebuiltSound.Release();
            rebuiltSound = null;
        }
    }

    public override void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EQUIP_ACTIVATED:
                if (owner == Space_GetPlayer())
                {
                    Messaging_Say(SHIELD_ACTIVATED, false);
                }
                break;

            case INotify.Event.EQUIP_DEACTIVATED:
                if (owner == Space_GetPlayer() && !CShip.cast(owner)!.is_launching())
                {
                    Messaging_Say(SHIELD_DEACTIVATED, false);
                }
                break;

            case INotify.Event.SHIELD_OFFLINE:
                if (!owner!.is_fused())
                {
                    if (owner_is_living_player())
                    {
                        Messaging_Say(NNV_SHIELD_FAILED, false);
                    }

                    Transform transform = DALib.Engine.GetTransform(CEShield.cast(equip)!.GetRootIndex());
                    if (cliarch() != null)
                    {
                        basicEffectFactory.create(cliarch()!.shieldCollapseParticle, transform, equip!.GetOwner()!.get_velocity(),
                            null);
                    }
                    if (collapseSound != null)
                    {
                        PlaySoundAt(collapseSound, transform);
                    }
                }
                break;

            case INotify.Event.UPDATE_SHIELD_HEALTH:
                if (owner_is_living_player())
                {
                    Messaging_Say(SHIELD_RESTORED, false);
                }
                break;

            case INotify.Event.SET_SHIELD_INTERNAL:
                if ((bool)data! && rebuiltSound != null)
                {
                    PlaySoundAt(rebuiltSound, DALib.Engine.GetTransform(CEShield.cast(equip)!.GetRootIndex()));
                }
                ((EquippedObj)owner!).notify(@event, data);
                break;

            case INotify.Event.REMOVE_SHIELD_GENERATOR:
                release_sounds();
                load_sounds();
                break;

            default:
                break;
        }

        base.notify(@event, null);
    }

    public virtual void hit(CollisionInfo info, GameObject? other, ushort subObj)
    {
        if (cliarch() != null)
        {
            float speed = (other!.get_velocity() - owner!.get_velocity()).Magnitude();
            float damage = other.get_mass() * COLLISION_DAMAGE_FACTOR * speed;
            EffectArch? effect = cliarch()!.GetHitEffect(damage);

            EffectInstance instance = new EffectInstance();
            owner.add_hit_effect(other.get_id(), effect, info.position, info.normal, instance);
            if (instance.effect != null)
            {
                instance.effect.set_strength(equip!.GetRelativeHealth());
            }
            instance.Delete();
        }
    }

    public virtual void hit_by_munition(CollisionInfo info, GameObject? munition)
    {
        if (cliarch() != null)
        {
            Archetype.Munition? arch =
                (Archetype.Munition?)CProjectile.cast(munition!.CBase_state.cobj)!.projarch();
            float damage = arch!.hullDamage * ShieldEquipConsts.HULL_DAMAGE_FACTOR + arch.energyDamage;
            EffectArch? effect = cliarch()!.GetHitEffect(damage);

            EffectInstance instance = new EffectInstance();
            owner!.add_hit_effect(CMunition.cast(munition)!.get_owner(), effect, info.position, info.normal, instance);
            if (instance.effect != null)
            {
                instance.effect.set_strength(equip!.GetRelativeHealth());
            }

            Archetype_Client.CliMunition? cli = (Archetype_Client.CliMunition?)arch.cliObj;
            owner.add_impact_effect(cli!.GetHitEffect(), info.position, info.normal, CObject.cast(munition)!.get_velocity(),
                null);
            instance.Delete();
        }
    }
}

public partial class CliShieldGenerator
{
    public CliShieldGenerator(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
    }

    public override void notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EQUIP_DISCONNECTING && owner_is_living_player())
        {
            Messaging_Say(SHIELD_DESTROYED, false);
        }

        base.notify(@event, data);
    }
}

internal static partial class CliShield_cpp
{
    internal static readonly uint SHIELD_ACTIVATED = CreateID("shield_activated");
    internal static readonly uint SHIELD_DEACTIVATED = CreateID("shield_deactivated");
    internal static readonly uint NNV_SHIELD_FAILED = CreateID("nnv_shield_failed");
    internal static readonly uint SHIELD_RESTORED = CreateID("shield_restored");
    internal static readonly uint SHIELD_DESTROYED = CreateID("shield_destroyed");

    internal static void PlaySoundAt(Archetype_Client.ISound? sound, in Transform transform)
    {
        SoundParams @params = new SoundParams();
        @params.position = transform.Translation;
        @params.is_3d = 1;
        Sound_Play(sound, @params, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>(), false);
    }
}
