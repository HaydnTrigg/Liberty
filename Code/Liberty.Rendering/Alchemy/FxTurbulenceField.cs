using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxTurbulenceField : FxField
{
    private float _share;
    private float _magnitude;

    private FxTurbulenceFieldProperties TurbulenceProperties => (FxTurbulenceFieldProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxTurbulenceFieldProperties();

    internal override FxNode Clone() => CloneInto(new FxTurbulenceField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        float approach = TurbulenceProperties.Approach.Sample(_parameter, _age);
        _magnitude = TurbulenceProperties.Magnitude.Sample(_parameter, _age);
        _share = seconds * approach * 4.0f;
        if (_share > 1.0f)
        {
            _share = 1.0f;
        }
    }

    public override void Prepare(FxAppearance appearance)
    {
    }

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
        float y = (FxRandom.Next() - 0.5f) * 2.0f;
        float x = (FxRandom.Next() - 0.5f) * 2.0f;
        float z = (FxRandom.Next() - 0.5f) * 2.0f;
        Vector direction = new Vector(x, y, z) * FastMath.InverseSquareRoot(y * y + (x * x + z * z));
        direction = direction * (FxRandom.Next() * _magnitude);
        particle.Velocity = Vector.Lerp(particle.Velocity, direction, _share);
    }
}
