using System;
using Liberty.Client.Common;
using Liberty.Platform;
using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public sealed class CreateEffectFactory(Func<Effect?> createEffect, Func<Sound.Source?> createSound)
{
    public bool Create(in IdString name, SpaceObject? owner, EngineInstance? engineInstance, in Transform transform, EffectInstance? instance)
    {
        bool made = false;
        if (!name.IsEmpty())
        {
            made = Create(EffectArchetype.Find(name.Id), owner, engineInstance, transform, instance);
        }
        return made;
    }

    public bool Create(in IdString name, in Transform transform, in Vector velocity, EffectInstance? instance)
    {
        bool made = false;
        if (!name.IsEmpty())
        {
            made = Create(EffectArchetype.Find(name.Id), transform, velocity, instance);
        }
        return made;
    }

    public static readonly CreateEffectFactory Basic = new(() => new ParticleEffect(EffectType.None), () => new Sound.Source3D());
    public static readonly CreateEffectFactory Camera = new(() => new CameraFlash(), () => new Sound.Source(true));

    public bool Setup(EffectInstance instance, EffectArchetype archetype)
    {
        if (instance.Effect != null)
        {
            if (!instance.Effect.StartEffect(archetype))
            {
                instance.Effect.Release();
                instance.Effect = null;
            }
        }
        if (instance.Sound != null)
        {
            instance.Sound.SetLoop(archetype.Looping);
            if (archetype.SoundEffect == null || !instance.Sound.PlayFrom(archetype.SoundEffect, 0))
            {
                instance.Sound.Release();
                instance.Sound = null;
            }
        }
        if (instance.Light != null)
        {
            instance.Light.SetType(LightType.Point, true);
            instance.Light.SetColor((Rgb)archetype.LightColor);
            instance.Light.SetFalloff(archetype.LightRadius);
            if (!instance.Light.Enable())
            {
                Log.Warning($"couldnt open light for {archetype.Nickname.GetString()}");
                instance.Light.Release();
                instance.Light = null;
            }
            else if (archetype.Light.Name.Length != 0)
            {
                LightAnimations.Animation? animation = LightAnimations.FindAnimation(archetype.Light.Name);
                instance.Light.Play(animation, archetype.Light.RangeScale, archetype.Light.TimeScale, 0.0f);
            }
        }
        return instance.Alive();
    }

    public bool Create(EffectArchetype? archetype, SpaceObject? owner, EngineInstance? engineInstance, in Transform transform, EffectInstance? instance)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects) || archetype == null)
        {
            return false;
        }

        EffectInstance parts = new EffectInstance(archetype, null, null, null);
        if (ClientConfig.IsOptionOn(ConfigOption.Particles) && archetype.VisualEffect != null && archetype.VisualEffect.Nickname.Value.Length != 0)
        {
            parts.Effect = createEffect();
        }
        if (archetype.SoundEffect != null)
        {
            parts.Sound = createSound();
        }
        if (archetype.LightRadius > 0.0f)
        {
            parts.Light = new GameLight();
        }

        parts.Attach(owner, engineInstance, transform);

        Setup(parts, archetype);

        instance?.CopyFrom(parts);
        if (owner != null)
        {
            ((ClientGameObject)owner).Effects.Add(parts);
        }
        parts.Delete();
        return true;
    }

    public bool Create(EffectArchetype? archetype, in Transform transform, in Vector velocity, EffectInstance? instance)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects) || archetype == null)
        {
            return false;
        }

        EffectInstance parts = new EffectInstance(archetype, null, null, null);
        if (ClientConfig.IsOptionOn(ConfigOption.Particles) && archetype.VisualEffect != null && archetype.VisualEffect.Nickname.Value.Length != 0)
        {
            parts.Effect = createEffect();
        }
        if (archetype.SoundEffect != null)
        {
            parts.Sound = createSound();
        }
        if (archetype.LightRadius > 0.0f)
        {
            parts.Light = new GameLight();
        }

        parts.SetTransform(transform);
        parts.SetVelocity(velocity);

        if (!Setup(parts, archetype))
        {
            parts.Delete();
            return false;
        }

        instance?.CopyFrom(parts);
        parts.Delete();
        return true;
    }
}
