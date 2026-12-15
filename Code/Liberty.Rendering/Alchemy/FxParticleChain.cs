namespace Liberty.Rendering.Alchemy;

internal sealed class FxParticleChain<TParticle> where TParticle : FxParticle<TParticle>, new()
{
    public TParticle? Head;

    public TParticle? Tail;

    public void PushBack(TParticle particle)
    {
        particle.Next = null;
        particle.Previous = Tail;
        if (Tail != null)
        {
            Tail.Next = particle;
        }
        else
        {
            Head = particle;
        }
        Tail = particle;
    }

    public void PushFront(TParticle particle)
    {
        particle.Previous = null;
        particle.Next = Head;
        if (Head != null)
        {
            Head.Previous = particle;
        }
        else
        {
            Tail = particle;
        }
        Head = particle;
    }

    public TParticle? Unlink(TParticle particle)
    {
        TParticle? following = particle.Next;
        TParticle? previous = particle.Previous;
        if (previous != null)
        {
            previous.Next = following;
        }
        else
        {
            Head = following;
        }
        if (following != null)
        {
            following.Previous = previous;
        }
        else
        {
            Tail = previous;
        }
        particle.Previous = null;
        particle.Next = null;
        return following;
    }
}
