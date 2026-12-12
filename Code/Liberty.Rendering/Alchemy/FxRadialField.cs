using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxRadialField : FxField
{
    private float _negativeMagnitude;
    private float _blend;
    private float _inverseRadius;
    private Vector _center;

    private FxRadialFieldProperties RadialProperties => (FxRadialFieldProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxRadialFieldProperties();

    internal override FxNode Clone() => CloneInto(new FxRadialField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        float radius = RadialProperties.Radius.Sample(_parameter, _age);
        if (radius < 0.001)
        {
            radius = 0.001f;
        }
        _inverseRadius = 1.0f / radius;
        float approach = RadialProperties.Approach.Sample(_parameter, _age);
        _negativeMagnitude = -RadialProperties.Magnitude.Sample(_parameter, _age);
        _blend = seconds * approach * 4.0f;
        if (_blend > 1.0f)
        {
            _blend = 1.0f;
        }
    }

    public override void Prepare(FxAppearance appearance) => _center = GetRelativeTransform(appearance).Translation;

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
        Vector offset = _center - particle.Position;
        float distance = MathF.Sqrt(Vector.Dot(offset, offset)) * _inverseRadius;
        if (distance > 1.0f)
        {
            distance = 1.0f;
        }
        offset = offset * (RadialProperties.Attenuation.Sample(_parameter, distance) * _negativeMagnitude);
        particle.Velocity = Vector.Lerp(particle.Velocity, offset, _blend);
    }
}
