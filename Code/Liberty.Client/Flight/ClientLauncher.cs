using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientLauncher : ClientEquip
{
    public LauncherEquip? Launcher()
    {
        return (LauncherEquip?)Equipment;
    }

    public ArchetypeClient.Launcher? ClientArchetype()
    {
        if (Equipment != null && Equipment.GetArchetype() != null)
        {
            return (ArchetypeClient.Launcher?)Equipment.GetArchetype()!.ClientObject;
        }
        return null;
    }

    public Archetype.Projectile? ProjectileArchetype()
    {
        return Equipment != null ? Launcher()!.ProjectileArchetype() : null;
    }

    public ArchetypeClient.Projectile? ProjectileClientArchetype()
    {
        Archetype.Projectile? projectile = ProjectileArchetype();
        return projectile != null ? (ArchetypeClient.Projectile?)projectile.ClientObject : null;
    }

    public ScriptHandle Script = new();

    public ArchetypeClient.SoundArchetype? DryFireSound;

    public ArchetypeClient.SoundArchetype? ShotSound;

    public Sound.Source? OneShotSource;

    public EffectArchetype? ConstantEffect;

    public Archetype.Explosion? Explosion;

    public List<ParticleEffect> Flashes = [];

    public EffectArchetype? SparksArchetype;

    public EffectInstance Sparks = new();

    internal static readonly uint s_multiSparks = NicknameId.Create("multi_sparks02");

    internal const float FireAheadDistance = 1e10f;

    public ClientLauncher(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
        DryFireSound = null;
        ShotSound = null;
        OneShotSource = null;
        ConstantEffect = null;
        Explosion = null;
        SparksArchetype = null;

        Archetype.Launcher? archetype = (Archetype.Launcher?)this.Equipment!.GetArchetype();
        if (archetype!.UseAnimation.Value.Length != 0)
        {
            Script.Create(archetype.ScriptSet, Launcher()!.GetRootIndex(), archetype.UseAnimation.Value);
        }

        if (!ClientArchetype()!.DryFireSound.IsEmpty())
        {
            DryFireSound = ArchetypeClient.IniSound.Find(ClientArchetype()!.DryFireSound);
            if (DryFireSound != null)
            {
                DryFireSound.AddRef();
            }
        }

        ArchetypeClient.Projectile? projectile = ProjectileClientArchetype();
        if (!projectile!.OneShotSound.IsEmpty())
        {
            ShotSound = ArchetypeClient.IniSound.Find(projectile.OneShotSound);
            if (ShotSound != null)
            {
                ShotSound.AddRef();
            }
        }
        if (!projectile.ConstantEffect.IsEmpty())
        {
            ConstantEffect = EffectArchetype.Find(projectile.ConstantEffect.Id);
            if (ConstantEffect != null)
            {
                ConstantEffect.AddRef();
            }
            else
            {
                GameLog.Error(
                    $"{ProjectileArchetype()!.Nickname.GetString()}: [Effect] const_effect_name {projectile.ConstantEffect.GetString()} is missing from effects.ini.");
            }
        }

        if (!ProjectileArchetype()!.ExplosionArchetype.IsEmpty())
        {
            Explosion = Archetype.GetExplosion(ProjectileArchetype()!.ExplosionArchetype);
            if (Explosion != null)
            {
                ExplosionResources.AddReference(Explosion);
            }
        }

        SparksArchetype = EffectArchetype.Find(s_multiSparks);
        if (SparksArchetype != null)
        {
            SparksArchetype.AddRef();
        }
    }

    protected override void Destruct()
    {
        if (OneShotSource != null)
        {
            OneShotSource.Stop();
            OneShotSource.Release();
            OneShotSource = null;
        }
        foreach (ParticleEffect flash in Flashes)
        {
            flash.Attach(null, -1, Transform.Identity);
            flash.Stop();
            flash.Release();
        }
        Flashes.Clear();
        if (Explosion != null)
        {
            ExplosionResources.Release(Explosion);
        }
        if (ConstantEffect != null)
        {
            ConstantEffect.Release();
        }
        if (ShotSound != null)
        {
            ShotSound.Release();
        }
        if (DryFireSound != null)
        {
            DryFireSound.Release();
        }
        AnimationDatabase.Remove(Script.Handle);
        Script.Release();
        if (SparksArchetype != null)
        {
            SparksArchetype.Release();
        }
        Sparks.Release();
        Sparks.Delete();
        Script.Delete();
        base.Destruct();
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EquipDisconnecting)
        {
            AnimationDatabase.Remove(Script.Handle);
            Script.Release();
            Owner!.Effects.Remove(Sparks);
            foreach (ParticleEffect flash in Flashes)
            {
                flash.Stop();
                flash.Release();
            }
            Flashes.Clear();
        }

        base.Notify(@event, data);
    }

    public override bool Update(float deltaTime)
    {
        if (!GameMode.IsSinglePlayer() && Equipment != null)
        {
            LauncherEquip? launcher = this.Launcher();
            if (launcher!.IsConnected() && launcher.IsDisabled())
            {
                if (!Sparks.Alive())
                {
                    Transform transform = Transform.Identity;
                    CreateEffectFactory.Basic.Create(EffectArchetype.Find(s_multiSparks), Owner, launcher.GetRootIndex(), transform, Sparks);
                }
            }
            else if (Sparks.Alive())
            {
                Owner!.Effects.Remove(Sparks);
            }
        }

        return base.Update(deltaTime);
    }

    public void PlayOneShot(in Vector position, int count)
    {
        if (ShotSound == null)
        {
            return;
        }

        if (OneShotSource == null)
        {
            OneShotSource = new Sound.Source3D();
        }
        OneShotSource.SetPosition(position);
        OneShotSource.SetVolume((float)(-(ShotSound.GetAttenuation() * (count - 1))));
        OneShotSource.SetPitch(ShotSound.GetPitch());
        if (!OneShotSource.IsOn())
        {
            OneShotSource.PlayFrom(ShotSound, 0);
        }
        else
        {
            OneShotSource.SetOffset(0);
        }
    }

    public IdString OneShotSound()
    {
        IdString name = new IdString();
        if (ShotSound != null)
        {
            ArchetypeClient.SoundArchetype? sound = ShotSound.GetLodSound();
            if (sound != null)
            {
                name = sound.Nickname;
            }
        }
        return name;
    }

    public void FireEffects()
    {
        ArchetypeClient.Launcher? clientArchetype = ClientArchetype();
        if (Equipment == null || Equipment.IsDestroyed())
        {
            return;
        }
        Vector position = Launcher()!.GetBarrelWorldPosition(0);

        if (Script.Handle != -1)
        {
            EngineHost.Animation.ScriptStart(Script.Handle, 0, 0.0f, 1.0f, 0.0f, 1.0f, 1.0f, null);
            AnimationDatabase.Add(Script.Handle);
        }

        if (Ship.Cast(Space.GetPlayer()) == Equipment.GetOwner())
        {
            if (clientArchetype!.LightAnimation.Length == 0)
            {
                return;
            }

            LightAnimations.Animation? animation = LightAnimations.FindAnimation(clientArchetype.LightAnimation);
            if (animation == null)
            {
                GameLog.Warning($"light animation ({clientArchetype.LightAnimation}) is not defined");
                return;
            }

            GameLight? light = GameLight.Create(position, new Rgba(255, 255, 255, 255), clientArchetype.FlashRadius);
            if (light == null)
            {
                GameLog.Warning($"Light creation for gun failed: {Equipment.GetArchetype()!.Nickname.GetString()}");
                return;
            }

            light.SetVelocity(Owner!.GetVelocity());
            if (!light.Play(animation, 1.0f, 1.0f, 0.0f))
            {
                light.Disable();
            }
            light.Release();
        }

        if (clientArchetype!.FlashParticleName.IsEmpty())
        {
            return;
        }

        foreach (ParticleEffect old in Flashes)
        {
            old.ReleaseAlchemy();
            old.Stop();
            old.Release();
        }
        Flashes.Clear();

        foreach (LauncherEquip.Barrel barrel in Launcher()!.Barrels)
        {
            EffectArchetype? flashEffect = EffectArchetype.Find(clientArchetype.FlashParticleName.Id);
            ParticleEffect flash = new ParticleEffect(0);
            flash.Attach(Owner, barrel.HardpointIndex, new Transform(barrel.Orientation, barrel.Position));
            if (flash.StartEffect(flashEffect))
            {
                Flashes.Add(flash);
            }
            else
            {
                flash.Release();
            }
        }
    }

    public virtual bool FireAhead()
    {
        Vector position = Launcher()!.GetAverageBarrelWorldPosition();
        Vector direction = Launcher()!.GetAverageBarrelWorldDirection();
        direction.Resize(FireAheadDistance);
        Vector target = position + direction;
        bool fired = Fire(target);
        if (fired)
        {
            FireWeaponRequest packet = new FireWeaponRequest();
            packet.Object = Owner!.GetId();
            packet.HardpointIds.Add(Equipment!.GetId());
            packet.Target = target;
            ClientMain.Server!.FireWeapon(Player.ClientId, packet);
        }
        return fired;
    }

    public virtual bool Fire(in Vector target)
    {
        LauncherEquip? launcher = this.Launcher();
        FireResult result = launcher!.Fire(target);
        if (result == FireResult.Success)
        {
            FireEffects();
            launcher.ConsumeFireResources();
            if (Space.IsPlayerShip(Owner!.GetId()) && launcher.Projectile!.RequiresAmmo)
            {
                EquipmentItem? ammo = Player.FindCargo(launcher.Projectile.GetId());
                if (ammo != null)
                {
                    int count = (int)launcher.GetProjectilesPerFire();
                    Player.RemoveItem(ammo.Id, count);
                }
            }
            CurrentSystem.OnPlayerFired(Owner.GetId());
            return true;
        }

        switch (result)
        {
            case FireResult.CruiseActive:
            case FireResult.Tradelane:
            case FireResult.CloakActive:
                if (Owner == Space.GetPlayer())
                {
                    ((ClientShip)Owner!).FireFailed();
                }
                break;

            case FireResult.AmmoRequirements:
                if (Owner == Space.GetPlayer() && Space.IsInside())
                {
                    Sound.Play(DryFireSound, null, false);
                }
                break;

            default:
                break;
        }
        return false;
    }

    public virtual void Fired(in Vector target)
    {
        LauncherEquip? launcher = this.Launcher();
        if (launcher != null)
        {
            FireEffects();
            if (!GameMode.IsSinglePlayer())
            {
                launcher.ConsumeFireResources();
            }
            CurrentSystem.OnPlayerFired(Owner!.GetId());
        }
    }
}
