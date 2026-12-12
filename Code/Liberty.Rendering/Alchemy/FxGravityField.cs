using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxGravityField : FxField
{
    private float _impulse;
    private Vector _localGravity;

    internal override FxNodeProperties CreateProperties() => new FxGravityFieldProperties();

    internal override FxNode Clone() => CloneInto(new FxGravityField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        _impulse = ((FxGravityFieldProperties)Properties).Gravity.Sample(_parameter, _age) * seconds;
    }

    public override void Prepare(FxAppearance appearance) => _localGravity = GetRelativeTransform(appearance).Rotate(new Vector(0.0f, -_impulse, 0.0f));

    public override void Affect(ref FxParticleMotion particle, ref float particleAge) =>
        particle.Velocity = particle.Velocity + _localGravity;
}
