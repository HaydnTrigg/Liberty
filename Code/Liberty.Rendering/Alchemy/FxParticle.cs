namespace Liberty.Rendering.Alchemy;

internal abstract class FxParticle<TSelf> where TSelf : FxParticle<TSelf>
{
    public TSelf? Next;

    public TSelf? Previous;

    public int Slot;

    public FxParticleMotion Motion;

    public float Age;

    public float LifeSpan;

    public float InverseLifeSpan;
}
