using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxCubeEmitter : FxEmitter
{
    private float _minAngle;
    private float _angleRange;
    private float _width;
    private float _height;
    private float _depth;

    private FxCubeEmitterProperties CubeProperties => (FxCubeEmitterProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxCubeEmitterProperties();

    internal override FxNode Clone() => CloneInto(new FxCubeEmitter());

    public override void Update(float seconds)
    {
        float time = _age + seconds;
        FxCubeEmitterProperties properties = CubeProperties;
        _width = properties.Width.Sample(_parameter, time);
        _height = properties.Height.Sample(_parameter, time);
        _depth = properties.Depth.Sample(_parameter, time);
        _minAngle = properties.MinSpread.Sample(_parameter, time) * MathConstants.DegreesToRadians;
        _angleRange = properties.MaxSpread.Sample(_parameter, time) * MathConstants.DegreesToRadians - _minAngle;
        base.Update(seconds);
    }

    protected override void Emit(float particleAge, in Vector position, in Vector velocity)
    {
        FxParticleMotion motion;
        motion.Velocity = FxMath.ConeDirection(_minAngle, _angleRange);
        float y = (FxRandom.Next() - 0.5f) * _height * 2.0f;
        float x = (FxRandom.Next() - 0.5f) * _width * 2.0f;
        float z = (FxRandom.Next() - 0.5f) * _depth * 2.0f;
        motion.Position = new Vector(x, y, z);
        Launch(motion, particleAge, position, velocity);
    }
}
