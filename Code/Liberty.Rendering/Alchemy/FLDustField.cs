using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal sealed class FLDustField : FxField
{
    private float _radius;
    private float _radiusSquared;

    internal override FxNodeProperties CreateProperties() => new FLDustFieldProperties();

    internal override FxNode Clone() => CloneInto(new FLDustField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        _radius = ((FLDustFieldProperties)Properties).Radius.Sample(_parameter, _age);
        _radiusSquared = _radius * _radius;
    }

    public override void Prepare(FxAppearance appearance)
    {
    }

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
        Vector local = _world.InverseRotateTranslate(particle.Position);
        float distanceSquared = local.Z * local.Z + local.X * local.X + local.Y * local.Y;
        if (distanceSquared > _radiusSquared)
        {
            particleAge = float.MaxValue;
            return;
        }
        float front = (float)(1.0 - (_radius - local.Z) / (_radius + _radius));
        float edge = 1.0f;
        if (local.Z < 0.0f)
        {
            float inner = _radiusSquared * 0.8f;
            if (distanceSquared > inner)
            {
                edge = 1.0f - (distanceSquared - inner) / (_radiusSquared - inner);
            }
        }
        particleAge = front * edge * 10.0f;
    }
}
