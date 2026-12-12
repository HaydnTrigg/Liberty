using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientShield : ClientEquip
{
    public ArchetypeClient.ShieldGenerator? ClientArchetype()
    {
        if (Equipment == null)
        {
            return null;
        }
        Archetype.ShieldGenerator? generator = ((ShieldEquip)Equipment).ShieldGeneratorArchetype();
        return generator != null ? (ArchetypeClient.ShieldGenerator?)generator.ClientObject : null;
    }

    public ArchetypeClient.SoundArchetype? CollapseSound;

    public ArchetypeClient.SoundArchetype? RebuiltSound;

    public ClientShield(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
        CollapseSound = null;
        RebuiltSound = null;

        LoadSounds();
    }

    protected override void Destruct()
    {
        ReleaseSounds();
        base.Destruct();
    }

    public virtual void LoadSounds()
    {
        ArchetypeClient.ShieldGenerator? clientArchetype = ClientArchetype();
        if (clientArchetype != null)
        {
            if (!clientArchetype.ShieldCollapseSound.IsEmpty())
            {
                CollapseSound = ArchetypeClient.IniSound.Find(clientArchetype.ShieldCollapseSound);
                CollapseSound!.AddRef();
            }
            if (!clientArchetype.ShieldRebuiltSound.IsEmpty())
            {
                RebuiltSound = ArchetypeClient.IniSound.Find(clientArchetype.ShieldRebuiltSound);
                RebuiltSound!.AddRef();
            }
        }
    }

    public virtual void ReleaseSounds()
    {
        if (CollapseSound != null)
        {
            CollapseSound.Release();
            CollapseSound = null;
        }
        if (RebuiltSound != null)
        {
            RebuiltSound.Release();
            RebuiltSound = null;
        }
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EquipActivated:
                if (Owner == Space.GetPlayer())
                {
                    Messaging.Say(s_shieldActivated);
                }
                break;

            case INotify.Event.EquipDeactivated:
                if (Owner == Space.GetPlayer() && !Ship.Cast(Owner)!.IsLaunching())
                {
                    Messaging.Say(s_shieldDeactivated);
                }
                break;

            case INotify.Event.ShieldOffline:
                if (!Owner!.IsFused())
                {
                    if (OwnerIsLivingPlayer())
                    {
                        Messaging.Say(s_shieldFailed);
                    }

                    Transform transform = EngineHost.Engine.GetTransform(ShieldEquip.Cast(Equipment)!.GetRootIndex());
                    if (ClientArchetype() != null)
                    {
                        CreateEffectFactory.Basic.Create(ClientArchetype()!.ShieldCollapseParticle, transform, Equipment!.GetOwner()!.GetVelocity(),
                            null);
                    }
                    if (CollapseSound != null)
                    {
                        PlaySoundAt(CollapseSound, transform);
                    }
                }
                break;

            case INotify.Event.UpdateShieldHealth:
                if (OwnerIsLivingPlayer())
                {
                    Messaging.Say(s_shieldRestored);
                }
                break;

            case INotify.Event.SetShieldInternal:
                if ((bool)data! && RebuiltSound != null)
                {
                    PlaySoundAt(RebuiltSound, EngineHost.Engine.GetTransform(ShieldEquip.Cast(Equipment)!.GetRootIndex()));
                }
                ((ClientEquippedObject)Owner!).Notify(@event, data);
                break;

            case INotify.Event.RemoveShieldGenerator:
                ReleaseSounds();
                LoadSounds();
                break;

            default:
                break;
        }

        base.Notify(@event, null);
    }

    public virtual void Hit(CollisionContact collision, ClientGameObject? other)
    {
        if (ClientArchetype() != null)
        {
            float speed = (other!.GetVelocity() - Owner!.GetVelocity()).Magnitude();
            float damage = other.GetMass() * GameConstants.CollisionDamageFactor * speed;
            EffectArchetype? effect = ClientArchetype()!.GetHitEffect(damage);

            EffectInstance instance = new EffectInstance();
            Owner.AddHitEffect(other.GetId(), effect, collision.Position, collision.Normal);
            if (instance.Effect != null)
            {
                instance.Effect.SetStrength(Equipment!.GetRelativeHealth());
            }
            instance.Delete();
        }
    }

    public virtual void HitByMunition(CollisionContact collision, ClientGameObject? munition)
    {
        if (ClientArchetype() != null)
        {
            Archetype.Munition? archetype =
                (Archetype.Munition?)Projectile.Cast(munition!.Link.CommonObject)!.ProjectileArchetype();
            float damage = archetype!.HullDamage * ShieldConstants.HullDamageFactor + archetype.EnergyDamage;
            EffectArchetype? effect = ClientArchetype()!.GetHitEffect(damage);

            EffectInstance instance = new EffectInstance();
            Owner!.AddHitEffect(Munition.Cast(munition)!.GetOwner(), effect, collision.Position, collision.Normal);
            if (instance.Effect != null)
            {
                instance.Effect.SetStrength(Equipment!.GetRelativeHealth());
            }

            ArchetypeClient.Munition? clientMunition = (ArchetypeClient.Munition?)archetype.ClientObject;
            Owner.AddImpactEffect(clientMunition!.GetHitEffect(), collision.Position, collision.Normal, GameObject.Cast(munition)!.GetVelocity(),
                null);
            instance.Delete();
        }
    }

    internal static readonly uint s_shieldActivated = NicknameId.Create("shield_activated");

    internal static readonly uint s_shieldDeactivated = NicknameId.Create("shield_deactivated");

    internal static readonly uint s_shieldFailed = NicknameId.Create("nnv_shield_failed");

    internal static readonly uint s_shieldRestored = NicknameId.Create("shield_restored");

    internal static void PlaySoundAt(ArchetypeClient.SoundArchetype? sound, in Transform transform)
    {
        PlayOptions parameters = new PlayOptions();
        parameters.Position = transform.Translation;
        parameters.Is3d = true;
        Sound.Play(sound, parameters, false);
    }
}
