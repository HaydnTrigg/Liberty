namespace Liberty.Rendering.Alchemy;

internal abstract class FxField : FxNode
{
    public override int ClassId => 200;

    public abstract void Prepare(FxAppearance appearance);

    public abstract void Affect(ref FxParticleMotion particle, ref float particleAge);

    public virtual void EndPass()
    {
    }
}
