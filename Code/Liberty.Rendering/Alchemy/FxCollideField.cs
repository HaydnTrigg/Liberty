using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxCollideField : FxField
{
    private float _reflectivity;
    private float _lastSeconds;
    private Vector _normal;
    private Vector _point;
    private Vector _offset;

    internal override FxNodeProperties CreateProperties() => new FxCollideFieldProperties();

    internal override FxNode Clone() => CloneInto(new FxCollideField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        _reflectivity = ((FxCollideFieldProperties)Properties).Reflectivity.Sample(_parameter, _age);
        _lastSeconds = seconds;
    }

    public override void Prepare(FxAppearance appearance)
    {
        Transform toAppearance = GetRelativeTransform(appearance);
        _normal = toAppearance.Rotate(new Vector(0.0f, 1.0f, 0.0f));
        _normal.Normalize();
        _point = toAppearance.RotateTranslate(new Vector(1.0f, 0.0f, 1.0f));
        _offset = _normal * 5.0f;
    }

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
        Vector raised = particle.Position + _offset;
        float before = Vector.Dot(raised - _point, _normal);
        if (before < 0.0f)
        {
            return;
        }
        Vector step = particle.Velocity * _lastSeconds;
        if (Vector.Dot(step, _normal) > 0.0f)
        {
            return;
        }
        Vector lowered = step - _offset;
        float after = Vector.Dot(raised + lowered - _point, _normal);
        if (after > 0.0f)
        {
            return;
        }
        float crossing = before / (before - after);
        particle.Position = lowered * crossing + raised;
        float speed = particle.Velocity.Magnitude();
        if (speed > 0.001)
        {
            particle.Velocity = Vector.Reflection(_normal, particle.Velocity / speed);
            particle.Velocity = particle.Velocity * -(speed * _reflectivity);
            particle.Position = particle.Position - particle.Velocity * ((1.0f - crossing) * _lastSeconds);
        }
    }
}
