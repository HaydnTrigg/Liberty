
namespace Liberty.Client;

public partial class EffectLink
{
    public EffectLink()
    {
        effect = null;
        prev = null;
        next = null;
    }

    public EffectLink? next;
    public EffectLink? prev;
    public Effect? effect;
}

public abstract partial class Effect
{

    public abstract float get_sphere(ref Vector center);

    public abstract bool is_active();

    public abstract bool update_visibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera);

    public abstract bool update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera);

    public abstract bool draw(global::Liberty.Engine.Cameras.IRenderCamera? camera);

    public void show()
    {
        thisFrame = true;
        add();
    }

    public void set_transform(in Transform t)
    {
        transform = t;
    }

    public void set_velocity(in Vector v)
    {
        velocity = v;
    }

    public VisEffectArch? arch;
    public bool thisFrame;
    public bool stopped;
    public float priority;
    public Transform transform = Transform.Identity;
    public int instance;
    public Watcher<IObjRW> owner = new();
    public Vector velocity;
    public int refs;
    public int kind;
    public EffectLink link = new();
}

public partial class ParticleEffect : Effect
{
    public override bool is_active()
    {
        return true;
    }

    public global::Liberty.Rendering.Alchemy.FxEffect? effect;
    public global::Liberty.Rendering.Alchemy.FxNode? node;
    public float radius;
    public float runTime;
    public bool shown;
    public bool ownsAlchemy;
    public bool ownsArch;
    public bool started;
    public float lod;
}

public partial class BeamEffect : Effect
{
    public override float get_sphere(ref Vector center)
    {
        Transform world = get_world_transform();
        center = world.Translation;
        return radius;
    }

    public override bool is_active()
    {
        return true;
    }

    public static TPrimitiveBuilder<RPVertex> builder = new();
    public VisBeamArch? beamArch;
    public bool shown;
    public bool hit;
    public bool player;
    public bool playerShot;
    public float radius;
    public float elapsed;
    public float fading;
    public float passTime;
}

public partial class CameraParticles : Effect
{
    public override bool is_active()
    {
        return true;
    }

    public float timeLeft;
    public bool closeBy;
    public global::Liberty.Engine.Cameras.IRenderCamera? camera;
}

public partial class EffectInstance : IClone<EffectInstance>
{
    public EffectInstance()
    {
        arch = null;
        sound = null;
        effect = null;
        light = null;
    }

    public EffectInstance(Effect? e)
    {
        arch = null;
        sound = null;
        effect = e;
        light = null;
        addref();
    }

    public EffectInstance(EffectArch? a, Effect? e, Sound.Source? s, GameLight? l)
    {
        arch = a;
        sound = s;
        effect = e;
        light = l;
        addref();
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();

    public void addref()
    {
        if (effect != null)
        {
            effect.addref();
        }
        if (sound != null)
        {
            sound.AddRef();
        }
        if (light != null)
        {
            light.addref();
        }
    }

    public void release()
    {
        if (effect != null)
        {
            effect.release();
            effect = null;
        }
        if (sound != null)
        {
            sound.Release();
            sound = null;
        }
        if (light != null)
        {
            light.release();
            light = null;
        }
        arch = null;
    }

    public void stop()
    {
        if (effect != null)
        {
            effect.stop();
        }
        if (sound != null)
        {
            sound.attach(-1, Transform.Identity);
            sound.stop();
        }
        if (light != null)
        {
            light.stop_animation();
            light.disable();
        }
        release();
    }

    public void set_transform(in Transform transform)
    {
        if (effect != null)
        {
            effect.set_transform(transform);
        }
        if (sound != null)
        {
            sound.set_position(transform.Translation);
        }
        if (light != null)
        {
            light.place(transform);
        }
    }

    public void set_velocity(in Vector velocity)
    {
        if (effect != null)
        {
            effect.set_velocity(velocity);
        }
        if (sound != null)
        {
            sound.set_velocity(velocity);
        }
        if (light != null)
        {
            light.set_velocity(velocity);
        }
    }

    public void attach(IObjRW? @object, int instance, in Transform transform)
    {
        if (effect != null)
        {
            effect.attach(@object, instance, transform);
        }
        if (sound != null)
        {
            sound.attach(instance, transform);
        }
        if (light != null)
        {
            light.attach(instance, transform);
        }
    }

    public void set_strength(float strength)
    {
        if (effect != null)
        {
            effect.set_strength(strength);
        }
    }

    public bool alive()
    {
        if (effect != null && !effect.stopped)
        {
            return true;
        }
        if (sound != null && sound.IsOn())
        {
            return true;
        }
        if (light != null && light.anim.frames == null)
        {
            return true;
        }
        return false;
    }

    public EffectArch? arch;
    public Sound.Source? sound;
    public Effect? effect;
    public GameLight? light;

    public EffectInstance Clone()
    {
        return new EffectInstance(arch, effect, sound, light);
    }

    public void CopyFrom(EffectInstance other)
    {
        release();
        arch = other.arch;
        effect = other.effect;
        if (effect != null)
        {
            effect.addref();
        }
        sound = other.sound;
        if (sound != null)
        {
            sound.AddRef();
        }
        light = other.light;
        if (light != null)
        {
            light.addref();
        }
    }
}

public partial class EffectList
{
    protected virtual void Destruct()
    {
        clear(0);
    }

    public void Delete() => Destruct();

    public StdList<EffectInstance> list = new(() => new EffectInstance());
}
