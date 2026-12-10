using Liberty.Engine.Mathematics;
using Liberty.Engine.Thorn;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxEmitter : FxNode
{
    private Vector lastPosition;
    private float lastTime;
    private bool needsReset = true;
    private float remainder;

    protected FxAppearance? appearance;

    protected float pressure;

    protected float particleLifeSpan;

    protected Transform toAppearance = Transform.Identity;

    public override int ClassId => 300;

    public FxAppearance? Appearance => appearance;

    private FxEmitterProperties EmitterProperties => (FxEmitterProperties)Properties;

    protected abstract void Emit(float particleAge, in Vector position, in Vector velocity);

    internal (float LastTime, float Remainder) EmissionState => (lastTime, remainder);

    public void SetAppearance(FxAppearance? target)
    {
        target?.AddReference();
        appearance?.Release();
        appearance = target;
        needsReset = true;
        appearance?.AddEmitter();
    }

    public override void SetFlags(FxNodeFlags value)
    {
        if (appearance != null && (value & FxNodeFlags.Detached) != 0)
        {
            appearance.RemoveEmitter();
        }
        flags = value;
    }

    internal override void Destroy() => appearance?.Release();

    public override void Update(float seconds)
    {
        Advance(seconds);
        if (appearance == null)
        {
            return;
        }
        if (appearance.IsDetached || (flags & FxNodeFlags.Detached) != 0)
        {
            appearance.Release();
            appearance = null;
            return;
        }

        toAppearance = GetRelativeTransform(appearance);
        FxEmitterProperties properties = EmitterProperties;
        pressure = properties.Pressure.Sample(parameter, age);
        particleLifeSpan = properties.InitLifeSpan.Sample(parameter, age);
        float rate = properties.Frequency.Sample(parameter, age);

        float elapsed = age - lastTime;
        int count = CRuntime.Truncate(elapsed * rate);
        if (needsReset)
        {
            count += properties.InitialParticles;
            needsReset = false;
            lastPosition = world.Translation;
        }

        FxAnimatedSingle bursts = properties.EmitCount.GetKeyCurve(0);
        int keys = bursts.KeyCount;
        for (int index = 0; index < keys; index++)
        {
            float time = bursts.GetKeyTime(index);
            if (!(time < lastTime))
            {
                if (time > age)
                {
                    break;
                }
                count = CRuntime.Truncate(count + bursts.GetKey(index).Value);
            }
        }

        remainder += properties.LodCurve.Sample(parameter, intensity) * count;
        count = CRuntime.Truncate(remainder);
        remainder -= count;
        if (count == 0)
        {
            if (rate == 0.0f)
            {
                lastTime = age;
            }
            return;
        }

        Vector offset = world.InverseRotateTranslate(lastPosition);
        Vector velocity = default;
        lastPosition = world.Translation;
        Vector step = offset / count;
        if (elapsed > 0.0f)
        {
            Vector direction = offset / -elapsed;
            float approach = properties.VelocityApproach.Sample(parameter, age);
            velocity = direction * approach;
        }

        float dt = 1.0f / count * elapsed;
        float t = elapsed;
        if (appearance.parent == parent)
        {
            step = default;
            offset = default;
        }

        float limit = properties.MaxParticles.Sample(parameter, age);
        float room = limit - appearance.ParticleCount;
        if (room < count)
        {
            count = CRuntime.Truncate(room);
        }

        appearance.BeginEmission();
        while (count > 0)
        {
            t -= dt;
            offset = offset - step;
            Emit(t, offset, velocity);
            count--;
        }
        appearance.EndEmission();
        lastTime += elapsed;
    }

    protected void Launch(FxParticleMotion motion, float particleAge, in Vector position, in Vector velocity)
    {
        motion.Velocity = motion.Velocity * pressure;
        motion.Position = motion.Position + motion.Velocity * particleAge;
        motion.Position = motion.Position + position;
        motion.Velocity = motion.Velocity + velocity;
        motion.Velocity = toAppearance.Rotate(motion.Velocity);
        motion.Position = toAppearance.RotateTranslate(motion.Position);
        if (appearance!.AdmitParticle(motion, particleAge, particleLifeSpan))
        {
            appearance.EmitParticle(motion, particleAge, particleLifeSpan);
        }
    }
}

internal sealed class FxConeEmitterProperties : FxEmitterProperties
{
    public readonly FxAnimatedSingleRamp MinRadius = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxRadius = FxAnimatedSingleRamp.Constant(1.0f);

    public readonly FxAnimatedSingleRamp MinSpread = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxSpread = FxAnimatedSingleRamp.Constant(0.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.ConeEmitterMinRadius => MinRadius,
        FxPropertyKeys.ConeEmitterMaxRadius => MaxRadius,
        FxPropertyKeys.ConeEmitterMinSpread => MinSpread,
        FxPropertyKeys.ConeEmitterMaxSpread => MaxSpread,
        _ => base.GetAnimatedSingleRamp(key),
    };
}

internal sealed class FxConeEmitter : FxEmitter
{
    private float minSpread;
    private float spreadRange;
    private float minRadius;
    private float radiusRange;

    private FxConeEmitterProperties ConeProperties => (FxConeEmitterProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxConeEmitterProperties();

    internal override FxNode Clone() => CloneInto(new FxConeEmitter());

    public override void Update(float seconds)
    {
        float time = age + seconds;
        FxConeEmitterProperties properties = ConeProperties;
        minRadius = properties.MinRadius.Sample(parameter, time);
        radiusRange = properties.MaxRadius.Sample(parameter, time) - minRadius;
        minSpread = properties.MinSpread.Sample(parameter, time) * MathConstants.DegreesToRadians;
        spreadRange = properties.MaxSpread.Sample(parameter, time) * MathConstants.DegreesToRadians - minSpread;
        base.Update(seconds);
    }

    protected override void Emit(float particleAge, in Vector position, in Vector velocity)
    {
        FxParticleMotion motion;
        motion.Velocity = FxMath.ConeDirection(minSpread, spreadRange);
        motion.Position = motion.Velocity * (FxRandom.Next() * radiusRange + minRadius);
        Launch(motion, particleAge, position, velocity);
    }
}

internal sealed class FxCubeEmitterProperties : FxEmitterProperties
{
    public readonly FxAnimatedSingleRamp Width = FxAnimatedSingleRamp.Constant(5.0f);

    public readonly FxAnimatedSingleRamp Height = FxAnimatedSingleRamp.Constant(5.0f);

    public readonly FxAnimatedSingleRamp Depth = FxAnimatedSingleRamp.Constant(5.0f);

    public readonly FxAnimatedSingleRamp MinSpread = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxSpread = FxAnimatedSingleRamp.Constant(15.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.CubeEmitterWidth => Width,
        FxPropertyKeys.CubeEmitterHeight => Height,
        FxPropertyKeys.CubeEmitterDepth => Depth,
        FxPropertyKeys.CubeEmitterMinSpread => MinSpread,
        FxPropertyKeys.CubeEmitterMaxSpread => MaxSpread,
        _ => base.GetAnimatedSingleRamp(key),
    };
}

internal sealed class FxCubeEmitter : FxEmitter
{
    private float minAngle;
    private float angleRange;
    private float width;
    private float height;
    private float depth;

    private FxCubeEmitterProperties CubeProperties => (FxCubeEmitterProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxCubeEmitterProperties();

    internal override FxNode Clone() => CloneInto(new FxCubeEmitter());

    public override void Update(float seconds)
    {
        float time = age + seconds;
        FxCubeEmitterProperties properties = CubeProperties;
        width = properties.Width.Sample(parameter, time);
        height = properties.Height.Sample(parameter, time);
        depth = properties.Depth.Sample(parameter, time);
        minAngle = properties.MinSpread.Sample(parameter, time) * MathConstants.DegreesToRadians;
        angleRange = properties.MaxSpread.Sample(parameter, time) * MathConstants.DegreesToRadians - minAngle;
        base.Update(seconds);
    }

    protected override void Emit(float particleAge, in Vector position, in Vector velocity)
    {
        FxParticleMotion motion;
        motion.Velocity = FxMath.ConeDirection(minAngle, angleRange);
        float y = (FxRandom.Next() - 0.5f) * height * 2.0f;
        float x = (FxRandom.Next() - 0.5f) * width * 2.0f;
        float z = (FxRandom.Next() - 0.5f) * depth * 2.0f;
        motion.Position = new Vector(x, y, z);
        Launch(motion, particleAge, position, velocity);
    }
}

internal sealed class FxSphereEmitterProperties : FxEmitterProperties
{
    public readonly FxAnimatedSingleRamp MinRadius = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp MaxRadius = FxAnimatedSingleRamp.Constant(1.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.SphereEmitterMinRadius => MinRadius,
        FxPropertyKeys.SphereEmitterMaxRadius => MaxRadius,
        _ => base.GetAnimatedSingleRamp(key),
    };
}

internal sealed class FxSphereEmitter : FxEmitter
{
    private float minRadius;
    private float radiusRange;

    private FxSphereEmitterProperties SphereProperties => (FxSphereEmitterProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxSphereEmitterProperties();

    internal override FxNode Clone() => CloneInto(new FxSphereEmitter());

    public override void Update(float seconds)
    {
        float time = age + seconds;
        FxSphereEmitterProperties properties = SphereProperties;
        minRadius = properties.MinRadius.Sample(parameter, time);
        radiusRange = properties.MaxRadius.Sample(parameter, time) - minRadius;
        base.Update(seconds);
    }

    protected override void Emit(float particleAge, in Vector position, in Vector velocity)
    {
        FxParticleMotion motion;
        motion.Velocity = FxMath.RandomDirection();
        motion.Position = motion.Velocity * (FxRandom.Next() * radiusRange + minRadius);
        Launch(motion, particleAge, position, velocity);
    }
}
