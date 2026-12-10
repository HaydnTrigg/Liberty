
namespace Liberty.Client;

public abstract partial class CreateEffectFactory
{
    public bool create(in ID_String name, IObjRW? owner, int index, in Transform transform, EffectInstance? instance)
    {
        bool made = false;
        if (!name.IsEmpty())
        {
            made = create(EffectArch_Find(name.id), owner, index, transform, instance);
        }
        return made;
    }

    public bool create(in ID_String name, in Transform transform, in Vector velocity, EffectInstance? instance)
    {
        bool made = false;
        if (!name.IsEmpty())
        {
            made = create(EffectArch_Find(name.id), transform, velocity, instance);
        }
        return made;
    }

    public abstract Effect? create_effect();

    public abstract Sound.Source? create_sound();

    public abstract GameLight? create_light();
}

public partial class basic_effect_factory : CreateEffectFactory
{
    public override Effect? create_effect()
    {
        return new ParticleEffect(0);
    }

    public override Sound.Source? create_sound()
    {
        return new Sound.Source3D();
    }

    public override GameLight? create_light()
    {
        return new GameLight();
    }
}

public partial class camera_effect_factory : CreateEffectFactory
{
    public override Effect? create_effect()
    {
        return new CameraParticles();
    }

    public override Sound.Source? create_sound()
    {
        return new Sound.Source(1);
    }

    public override GameLight? create_light()
    {
        return new GameLight();
    }
}

public partial class CreateEffectFactory
{
    public bool setup(EffectInstance? instance, EffectArch? arch)
    {
        if (instance!.effect != null)
        {
            if (!instance.effect.start_effect(arch))
            {
                instance.effect.release();
                instance.effect = null;
            }
        }
        if (instance.sound != null)
        {
            instance.sound.set_loop(arch!.looping);
            if (arch.snd_effect == null || !instance.sound.play(arch.snd_effect, 0))
            {
                instance.sound.Release();
                instance.sound = null;
            }
        }
        if (instance.light != null)
        {
            instance.light.set_type(EngineLight.POINT, true);
            instance.light.set_color((RGB)arch!.lgt_color);
            instance.light.set_falloff(arch.lgt_radius);
            if (!instance.light.enable())
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: couldnt open light for %s",
                    "Lancer/space/CreateEffect.h", 148, arch.nickname.get_string());
                instance.light.release();
                instance.light = null;
            }
            else if (arch.lgt_effect.name.Length != 0)
            {
                Light.AnimationArch? anim = Light.FindAnimation(arch.lgt_effect.name);
                instance.light.play(anim, arch.lgt_effect.range_scale, arch.lgt_effect.time_scale, 0.0f);
            }
        }
        return instance.alive();
    }

    public bool create(EffectArch? arch, IObjRW? owner, int index, in Transform transform, EffectInstance? instance)
    {
        if (GetConfigOption((int)CONFIG_EFFECTS) == 0 || arch == null)
        {
            return false;
        }

        EffectInstance effect = new EffectInstance(arch, null, null, null);
        if (GetConfigOption((int)CONFIG_PARTICLES) != 0 && arch.vis_effect != null && arch.vis_effect.nickname.value.Length != 0)
        {
            effect.effect = create_effect();
        }
        if (arch.snd_effect != null)
        {
            effect.sound = create_sound();
        }
        if (arch.lgt_radius > 0.0f)
        {
            effect.light = create_light();
        }

        effect.attach(owner, index, transform);

        setup(effect, arch);

        if (instance != null)
        {
            instance.CopyFrom(effect);
        }
        if (owner != null)
        {
            ((GameObject)owner).effects.add(effect);
        }
        effect.Delete();
        return true;
    }

    public bool create(EffectArch? arch, in Transform transform, in Vector velocity, EffectInstance? instance)
    {
        if (GetConfigOption((int)CONFIG_EFFECTS) == 0 || arch == null)
        {
            return false;
        }

        EffectInstance effect = new EffectInstance(arch, null, null, null);
        if (GetConfigOption((int)CONFIG_PARTICLES) != 0 && arch.vis_effect != null && arch.vis_effect.nickname.value.Length != 0)
        {
            effect.effect = create_effect();
        }
        if (arch.snd_effect != null)
        {
            effect.sound = create_sound();
        }
        if (arch.lgt_radius > 0.0f)
        {
            effect.light = create_light();
        }

        effect.set_transform(transform);
        effect.set_velocity(velocity);

        if (!setup(effect, arch))
        {
            effect.Delete();
            return false;
        }

        if (instance != null)
        {
            instance.CopyFrom(effect);
        }
        effect.Delete();
        return true;
    }
}

public static partial class Globals
{
    public static basic_effect_factory basicEffectFactory = new();
    public static camera_effect_factory cameraEffectFactory = new();
}
