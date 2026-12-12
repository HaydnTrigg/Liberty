using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxSphereEmitter : FxEmitter
{
    private float _minRadius;
    private float _radiusRange;

    private FxSphereEmitterProperties SphereProperties => (FxSphereEmitterProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxSphereEmitterProperties();

    internal override FxNode Clone() => CloneInto(new FxSphereEmitter());

    public override void Update(float seconds)
    {
        float time = _age + seconds;
        FxSphereEmitterProperties properties = SphereProperties;
        _minRadius = properties.MinRadius.Sample(_parameter, time);
        _radiusRange = properties.MaxRadius.Sample(_parameter, time) - _minRadius;
        base.Update(seconds);
    }

    protected override void Emit(float particleAge, in Vector position, in Vector velocity)
    {
        FxParticleMotion motion;
        motion.Velocity = FxMath.RandomDirection();
        motion.Position = motion.Velocity * (FxRandom.Next() * _radiusRange + _minRadius);
        Launch(motion, particleAge, position, velocity);
    }
}
