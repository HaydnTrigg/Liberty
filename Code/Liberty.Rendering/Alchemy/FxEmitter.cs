using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxEmitter : FxNode
{
    private Vector _lastPosition;
    private float _lastTime;
    private bool _needsReset = true;
    private float _remainder;

    protected FxAppearance? Appearance;

    protected float Pressure;

    protected float ParticleLifeSpan;

    protected Transform ToAppearance = Transform.Identity;

    public override int ClassId => 300;

    private FxEmitterProperties EmitterProperties => (FxEmitterProperties)Properties;

    protected abstract void Emit(float particleAge, in Vector position, in Vector velocity);

    public void SetAppearance(FxAppearance? target)
    {
        target?.AddReference();
        Appearance?.Release();
        Appearance = target;
        _needsReset = true;
        Appearance?.AddEmitter();
    }

    public override void SetFlags(FxNodeFlags value)
    {
        if (Appearance != null && (value & FxNodeFlags.Detached) != 0)
        {
            Appearance.RemoveEmitter();
        }
        _flags = value;
    }

    internal override void Destroy() => Appearance?.Release();

    public override void Update(float seconds)
    {
        Advance(seconds);
        if (Appearance == null)
        {
            return;
        }
        if (Appearance.IsDetached || (_flags & FxNodeFlags.Detached) != 0)
        {
            Appearance.Release();
            Appearance = null;
            return;
        }

        ToAppearance = GetRelativeTransform(Appearance);
        FxEmitterProperties properties = EmitterProperties;
        Pressure = properties.Pressure.Sample(_parameter, _age);
        ParticleLifeSpan = properties.InitialLifeSpan.Sample(_parameter, _age);
        float rate = properties.Frequency.Sample(_parameter, _age);

        float elapsed = _age - _lastTime;
        int count = FloatConversion.DoubleToInt(elapsed * rate);
        if (_needsReset)
        {
            count += properties.InitialParticles;
            _needsReset = false;
            _lastPosition = _world.Translation;
        }

        FxAnimatedSingle bursts = properties.EmitCount.GetKeyCurve(0);
        int keys = bursts.KeyCount;
        for (int index = 0; index < keys; index++)
        {
            float time = bursts.GetKeyTime(index);
            if (!(time < _lastTime))
            {
                if (time > _age)
                {
                    break;
                }
                count = FloatConversion.DoubleToInt(count + bursts.GetKey(index).Value);
            }
        }

        _remainder += properties.LodCurve.Sample(_parameter, _intensity) * count;
        count = FloatConversion.DoubleToInt(_remainder);
        _remainder -= count;
        if (count == 0)
        {
            if (rate == 0.0f)
            {
                _lastTime = _age;
            }
            return;
        }

        Vector offset = _world.InverseRotateTranslate(_lastPosition);
        Vector velocity = default;
        _lastPosition = _world.Translation;
        Vector step = offset / count;
        if (elapsed > 0.0f)
        {
            Vector direction = offset / -elapsed;
            float approach = properties.VelocityApproach.Sample(_parameter, _age);
            velocity = direction * approach;
        }

        float interval = 1.0f / count * elapsed;
        float particleAge = elapsed;
        if (Appearance._parent == _parent)
        {
            step = default;
            offset = default;
        }

        float limit = properties.MaxParticles.Sample(_parameter, _age);
        float room = limit - Appearance.ParticleCount;
        if (room < count)
        {
            count = FloatConversion.DoubleToInt(room);
        }

        Appearance.BeginEmission();
        while (count > 0)
        {
            particleAge -= interval;
            offset = offset - step;
            Emit(particleAge, offset, velocity);
            count--;
        }
        Appearance.EndEmission();
        _lastTime += elapsed;
    }

    protected void Launch(FxParticleMotion motion, float particleAge, in Vector position, in Vector velocity)
    {
        motion.Velocity = motion.Velocity * Pressure;
        motion.Position = motion.Position + motion.Velocity * particleAge;
        motion.Position = motion.Position + position;
        motion.Velocity = motion.Velocity + velocity;
        motion.Velocity = ToAppearance.Rotate(motion.Velocity);
        motion.Position = ToAppearance.RotateTranslate(motion.Position);
        if (Appearance!.AdmitParticle(motion, particleAge, ParticleLifeSpan))
        {
            Appearance.EmitParticle(motion, particleAge, ParticleLifeSpan);
        }
    }
}
