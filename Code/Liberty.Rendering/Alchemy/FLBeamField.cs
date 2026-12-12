namespace Liberty.Rendering.Alchemy;

internal sealed class FLBeamField : FxField
{
    internal override FxNode Clone() => CloneInto(new FLBeamField());

    public override void Prepare(FxAppearance appearance)
    {
    }

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
    }
}
