using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxAirField : FxField
{
    private float _magnitude;
    private float _share;
    private Vector _target;

    private FxAirFieldProperties AirProperties => (FxAirFieldProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxAirFieldProperties();

    internal override FxNode Clone()
    {
        FxAirField node = CloneInto(new FxAirField());
        node._target = _target;
        return node;
    }

    public override void Update(float seconds)
    {
        Advance(seconds);
        float approach = AirProperties.Approach.Sample(_parameter, _age);
        _magnitude = AirProperties.Magnitude.Sample(_parameter, _age);
        _share = seconds * approach * 4.0f;
        if (_share > 1.0f)
        {
            _share = 1.0f;
        }
    }

    public override void Prepare(FxAppearance appearance) => _target = GetRelativeTransform(appearance).Rotate(new Vector(0.0f, _magnitude, 0.0f));

    public override void Affect(ref FxParticleMotion particle, ref float particleAge) =>
        particle.Velocity = Vector.Lerp(particle.Velocity, _target, _share);
}
