global using static Liberty.Client.CliEngine_h;

namespace Liberty.Client;

public partial class EngineSource : Sound.Source3D
{
    public void play()
    {
        base.play(sound, 0);
    }

    public Archetype_Client.ISound? sound;
}

public partial class EngineTrailEffect : ParticleEffect
{
    public EngineTrailEffect() : base(0)
    {
        strength = 1.0f;
    }

    public float strength;
    public byte[] unknown88 = new byte[8];
}

public partial class EffectRef
{
    public EffectRef()
    {
        effect = null;
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();

    public EffectRef CopyFrom(Effect? other)
    {
        if (effect != other)
        {
            release();
            effect = other;
            effect!.addref();
        }
        return this;
    }

    public void release()
    {
        if (effect != null)
        {
            effect.release();
            effect = null;
        }
    }

    public Effect? Arrow()
    {
        return effect;
    }

    public Effect? ToEffect()
    {
        return effect;
    }

    public Effect? effect;
}

public partial class EngineNozzle
{
    public ushort archGroup;
    public EffectRef flame = new();
    public EffectRef trail = new();

    protected virtual void Destruct()
    {
        trail.Delete();
        flame.Delete();
    }

    public void Delete() => Destruct();
}

public partial class CliEngine : ClientEquip
{
    public Archetype_Client.CliEQEngine? cliarch()
    {
        return equip != null ? (Archetype_Client.CliEQEngine?)equip.EquipArch()!.cliObj : null;
    }

    public void remove_effects()
    {
        foreach (EngineNozzle nozzle in nozzles)
        {
            if (nozzle.flame.ToEffect() != null)
            {
                nozzle.flame.Arrow()!.stop();
                nozzle.flame.release();
            }
            if (nozzle.trail.ToEffect() != null)
            {
                nozzle.trail.Arrow()!.stop();
                nozzle.trail.release();
            }
        }
        nozzles.clear();
    }

    public CEEngine? engine()
    {
        return (CEEngine?)equip;
    }

    public Archetype.Engine? engine_arch()
    {
        return (Archetype.Engine?)equip!.EquipArch();
    }

    public StdVector<EngineNozzle> nozzles = new(() => new EngineNozzle());
    public float throttle;
    public float steadyTime;
    public float cruiseTime;
    public float attenuation;
    public float maxSpeed;
    public int cruiseState;
    public EngineSource? rumble;
    public EngineSource? characterStart;
    public EngineSource? characterLoop;
    public EngineSource? engineKill;
    public EngineSource? cruiseStart;
    public EngineSource? cruiseLoop;
    public EngineSource? cruiseStop;
    public EngineSource? cruiseDisrupt;
    public EngineSource? cruiseBackfire;
    public EffectArch? disruptEffect;
}

public static partial class CliEngine_h
{
    public const int CRUISE_OFF = 0;
    public const int CRUISE_DISRUPTED = 1;
    public const int CRUISE_CHARGING = 2;
    public const int CRUISE_ON = 3;
}
