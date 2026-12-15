using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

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

    public ClientShield(Equip equipment, ClientGameObject owner) : base(equipment, owner)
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
                CollapseSound = Require(ArchetypeClient.IniSound.Find(clientArchetype.ShieldCollapseSound));
                CollapseSound.AddRef();
            }
            if (!clientArchetype.ShieldRebuiltSound.IsEmpty())
            {
                RebuiltSound = Require(ArchetypeClient.IniSound.Find(clientArchetype.ShieldRebuiltSound));
                RebuiltSound.AddRef();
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

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case EquipActivatedNotification:
                if (Owner == Space.GetPlayer())
                {
                    Messaging.Say(s_shieldActivated);
                }
                break;

            case EquipDeactivatedNotification:
                if (Owner == Space.GetPlayer() && !((Ship)Owner.RequiredCommonObject).IsLaunching())
                {
                    Messaging.Say(s_shieldDeactivated);
                }
                break;

            case ShieldOfflineNotification:
                if (!Owner.IsFused())
                {
                    if (OwnerIsLivingPlayer())
                    {
                        Messaging.Say(s_shieldFailed);
                    }

                    Transform transform = EngineHost.Engine.GetTransform(((ShieldEquip)RequiredEquipment).GetRootIndex());
                    if (ClientArchetype() is { } clientArchetype)
                    {
                        CreateEffectFactory.Basic.Create(clientArchetype.ShieldCollapseParticle, transform, RequiredEquipment.GetOwner().GetVelocity(),
                            null);
                    }
                    if (CollapseSound != null)
                    {
                        PlaySoundAt(CollapseSound, transform);
                    }
                }
                break;

            case UpdateShieldHealthNotification:
                if (OwnerIsLivingPlayer())
                {
                    Messaging.Say(s_shieldRestored);
                }
                break;

            case SetShieldInternalNotification shield:
                if (shield.Online && RebuiltSound != null)
                {
                    PlaySoundAt(RebuiltSound, EngineHost.Engine.GetTransform(((ShieldEquip)RequiredEquipment).GetRootIndex()));
                }
                ((ClientEquippedObject)Owner).Notify(notification);
                break;

            case RemoveShieldGeneratorNotification:
                ReleaseSounds();
                LoadSounds();
                break;

            default:
                break;
        }

        base.Notify(notification);
    }

    public virtual void Hit(CollisionContact collision, ClientGameObject other)
    {
        if (ClientArchetype() is { } clientArchetype)
        {
            float speed = (other.GetVelocity() - Owner.GetVelocity()).Magnitude();
            float damage = other.GetMass() * GameConstants.CollisionDamageFactor * speed;
            EffectArchetype? effect = clientArchetype.GetHitEffect(damage);

            EffectInstance instance = new EffectInstance();
            Owner.AddHitEffect(other.GetId(), effect, collision.Position, collision.Normal);
            if (instance.Effect != null)
            {
                instance.Effect.SetStrength(RequiredEquipment.GetRelativeHealth());
            }
            instance.Delete();
        }
    }

    public virtual void HitByMunition(CollisionContact collision, ClientGameObject munition)
    {
        if (ClientArchetype() is { } clientArchetype)
        {
            Archetype.Munition archetype =
                (Archetype.Munition)((Projectile)munition.RequiredCommonObject).ProjectileArchetype();
            float damage = archetype.HullDamage * ShieldConstants.HullDamageFactor + archetype.EnergyDamage;
            EffectArchetype? effect = clientArchetype.GetHitEffect(damage);

            EffectInstance instance = new EffectInstance();
            Owner.AddHitEffect(((Munition)munition.RequiredCommonObject).GetOwner(), effect, collision.Position, collision.Normal);
            if (instance.Effect != null)
            {
                instance.Effect.SetStrength(RequiredEquipment.GetRelativeHealth());
            }

            ArchetypeClient.Munition clientMunition = (ArchetypeClient.Munition)archetype.RequiredClientObject;
            Owner.AddImpactEffect(clientMunition.GetHitEffect(), collision.Position, collision.Normal, munition.RequiredCommonObject.GetVelocity(),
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
