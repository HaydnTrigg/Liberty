using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxConeEmitter : FxEmitter
{
    private float _minSpread;
    private float _spreadRange;
    private float _minRadius;
    private float _radiusRange;

    private FxConeEmitterProperties ConeProperties => (FxConeEmitterProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxConeEmitterProperties();

    internal override FxNode Clone() => CloneInto(new FxConeEmitter());

    public override void Update(float seconds)
    {
        float time = _age + seconds;
        FxConeEmitterProperties properties = ConeProperties;
        _minRadius = properties.MinRadius.Sample(_parameter, time);
        _radiusRange = properties.MaxRadius.Sample(_parameter, time) - _minRadius;
        _minSpread = properties.MinSpread.Sample(_parameter, time) * MathConstants.DegreesToRadians;
        _spreadRange = properties.MaxSpread.Sample(_parameter, time) * MathConstants.DegreesToRadians - _minSpread;
        base.Update(seconds);
    }

    protected override void Emit(float particleAge, in Vector position, in Vector velocity)
    {
        FxParticleMotion motion;
        motion.Velocity = FxMath.ConeDirection(_minSpread, _spreadRange);
        motion.Position = motion.Velocity * (FxRandom.Next() * _radiusRange + _minRadius);
        Launch(motion, particleAge, position, velocity);
    }
}
