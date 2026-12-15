using System;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxParticle<TSelf> where TSelf : FxParticle<TSelf>, new()
{
    public FxPooledAppearance<TSelf> Owner
    {
        get => field ?? throw new InvalidOperationException("The particle belongs to no appearance.");
        set;
    }

    public TSelf? Next;

    public TSelf? Previous;

    public int Slot;

    public FxParticleMotion Motion;

    public float Age;

    public float LifeSpan;

    public float InverseLifeSpan;
}
