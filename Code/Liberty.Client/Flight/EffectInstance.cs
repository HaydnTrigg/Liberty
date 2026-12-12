using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class EffectInstance
{
    public EffectInstance()
    {
        Archetype = null;
        Sound = null;
        Effect = null;
        Light = null;
    }

    public EffectInstance(Effect? effect)
    {
        Archetype = null;
        Sound = null;
        Effect = effect;
        Light = null;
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

    protected virtual void Destruct()
    {
        Release();
    }

    public void Delete() => Destruct();

    public void AddReference()
    {
        if (Effect != null)
        {
            Effect.AddReference();
        }
        if (Sound != null)
        {
            Sound.AddRef();
        }
        if (Light != null)
        {
            Light.AddReference();
        }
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
        if (Effect != null)
        {
            Effect.Stop();
        }
        if (Sound != null)
        {
            Sound.Attach(-1, Transform.Identity);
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
        if (Effect != null)
        {
            Effect.SetTransform(transform);
        }
        if (Sound != null)
        {
            Sound.SetPosition(transform.Translation);
        }
        if (Light != null)
        {
            Light.Place(transform);
        }
    }

    public void SetVelocity(in Vector velocity)
    {
        if (Effect != null)
        {
            Effect.SetVelocity(velocity);
        }
        if (Sound != null)
        {
            Sound.SetVelocity(velocity);
        }
        if (Light != null)
        {
            Light.SetVelocity(velocity);
        }
    }

    public void Attach(SpaceObject? @object, int instance, in Transform transform)
    {
        if (Effect != null)
        {
            Effect.Attach(@object, instance, transform);
        }
        if (Sound != null)
        {
            Sound.Attach(instance, transform);
        }
        if (Light != null)
        {
            Light.Attach(instance, transform);
        }
    }

    public void SetStrength(float strength)
    {
        if (Effect != null)
        {
            Effect.SetStrength(strength);
        }
    }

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

    public EffectInstance Clone()
    {
        return new EffectInstance(Archetype, Effect, Sound, Light);
    }

    public void CopyFrom(EffectInstance other)
    {
        Release();
        Archetype = other.Archetype;
        Effect = other.Effect;
        if (Effect != null)
        {
            Effect.AddReference();
        }
        Sound = other.Sound;
        if (Sound != null)
        {
            Sound.AddRef();
        }
        Light = other.Light;
        if (Light != null)
        {
            Light.AddReference();
        }
    }
}
