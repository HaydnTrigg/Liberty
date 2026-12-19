using Liberty.Client.Common;
using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public class EffectInstance
{
    public EffectInstance()
    {
    }

    public EffectInstance(Effect? effect)
    {
        Effect = effect;
        AddReference();
    }

    public EffectInstance(EffectArchetype? archetype, Effect? effect, Sound.Source? sound, GameLight? light)
    {
        Archetype = archetype;
        Sound = sound;
        Effect = effect;
        Light = light;
        AddReference();
    }

    public virtual void Delete() => Release();

    public void AddReference()
    {
        Effect?.AddReference();
        Sound?.AddRef();
        Light?.AddReference();
    }

    public void Release()
    {
        if (Effect != null)
        {
            Effect.Release();
            Effect = null;
        }
        if (Sound != null)
        {
            Sound.Release();
            Sound = null;
        }
        if (Light != null)
        {
            Light.Release();
            Light = null;
        }
        Archetype = null;
    }

    public void Stop()
    {
        Effect?.Stop();
        if (Sound != null)
        {
            Sound.Attach(null, Transform.Identity);
            Sound.Stop();
        }
        if (Light != null)
        {
            Light.StopAnimation();
            Light.Disable();
        }
        Release();
    }

    public void SetTransform(in Transform transform)
    {
        Effect?.SetTransform(transform);
        Sound?.SetPosition(transform.Translation);
        Light?.Place(transform);
    }

    public void SetVelocity(in Vector velocity)
    {
        Effect?.SetVelocity(velocity);
        Sound?.SetVelocity(velocity);
        Light?.SetVelocity(velocity);
    }

    public void Attach(SpaceObject? @object, EngineInstance? instance, in Transform transform)
    {
        Effect?.Attach(@object, instance, transform);
        Sound?.Attach(instance, transform);
        Light?.Attach(instance, transform);
    }

    public void SetStrength(float strength) => Effect?.SetStrength(strength);

    public bool Alive()
    {
        if (Effect != null && !Effect.Stopped)
        {
            return true;
        }
        if (Sound != null && Sound.IsOn())
        {
            return true;
        }
        if (Light != null && Light.Animation.Frames == null)
        {
            return true;
        }
        return false;
    }

    public EffectArchetype? Archetype;
    public Sound.Source? Sound;
    public Effect? Effect;
    public GameLight? Light;

    public EffectInstance Clone() => new EffectInstance(Archetype, Effect, Sound, Light);

    public void CopyFrom(EffectInstance other)
    {
        Release();
        Archetype = other.Archetype;
        Effect = other.Effect;
        Effect?.AddReference();
        Sound = other.Sound;
        Sound?.AddRef();
        Light = other.Light;
        Light?.AddReference();
    }
}
