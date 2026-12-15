using Liberty.Client.Common;
using Liberty.Platform;

namespace Liberty.Client.Flight;

public abstract class CreateEffectFactory
{
    public bool Create(in IdString name, SpaceObject? owner, int engineInstance, in Transform transform, EffectInstance? instance)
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

    public abstract Effect? CreateEffect();

    public abstract Sound.Source? CreateSound();

    public abstract GameLight? CreateLight();

    public static BasicEffectFactory Basic = new();
    public static CameraEffectFactory Camera = new();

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
                GameLog.Warning($"couldnt open light for {archetype.Nickname.GetString()}");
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

    public bool Create(EffectArchetype? archetype, SpaceObject? owner, int engineInstance, in Transform transform, EffectInstance? instance)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects) || archetype == null)
        {
            return false;
        }

        EffectInstance parts = new EffectInstance(archetype, null, null, null);
        if (ClientConfig.IsOptionOn(ConfigOption.Particles) && archetype.VisualEffect != null && archetype.VisualEffect.Nickname.Value.Length != 0)
        {
            parts.Effect = CreateEffect();
        }
        if (archetype.SoundEffect != null)
        {
            parts.Sound = CreateSound();
        }
        if (archetype.LightRadius > 0.0f)
        {
            parts.Light = CreateLight();
        }

        parts.Attach(owner, engineInstance, transform);

        Setup(parts, archetype);

        if (instance != null)
        {
            instance.CopyFrom(parts);
        }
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
            parts.Effect = CreateEffect();
        }
        if (archetype.SoundEffect != null)
        {
            parts.Sound = CreateSound();
        }
        if (archetype.LightRadius > 0.0f)
        {
            parts.Light = CreateLight();
        }

        parts.SetTransform(transform);
        parts.SetVelocity(velocity);

        if (!Setup(parts, archetype))
        {
            parts.Delete();
            return false;
        }

        if (instance != null)
        {
            instance.CopyFrom(parts);
        }
        parts.Delete();
        return true;
    }
}
