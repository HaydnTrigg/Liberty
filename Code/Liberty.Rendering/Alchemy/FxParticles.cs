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

internal sealed class FxParticleChain<TParticle> where TParticle : FxParticle<TParticle>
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

internal sealed class FxPool<TParticle> where TParticle : FxParticle<TParticle>, new()
{
    private readonly TParticle[] slots;
    private readonly int[] next;
    private readonly int[] previous;
    private int usedHead = -1;
    private int usedTail = -1;
    private int freeHead = -1;
    private int freeTail = -1;

    public FxPool(int count)
    {
        slots = new TParticle[count];
        next = new int[count];
        previous = new int[count];
        for (int index = 0; index < count; index++)
        {
            slots[index] = new TParticle { Slot = index };
            PushBack(ref freeHead, ref freeTail, index);
        }
        FreeCount = count;
    }

    public int FreeCount { get; private set; }

    public TParticle? Oldest => usedHead >= 0 ? slots[usedHead] : null;

    public TParticle Allocate()
    {
        int index = freeHead;
        FreeCount--;
        Unlink(ref freeHead, ref freeTail, index);
        PushBack(ref usedHead, ref usedTail, index);
        return slots[index];
    }

    public void Free(TParticle particle)
    {
        Unlink(ref usedHead, ref usedTail, particle.Slot);
        PushBack(ref freeHead, ref freeTail, particle.Slot);
        FreeCount++;
    }

    private void PushBack(ref int head, ref int tail, int index)
    {
        next[index] = -1;
        previous[index] = tail;
        if (tail >= 0)
        {
            next[tail] = index;
        }
        else
        {
            head = index;
        }
        tail = index;
    }

    private void Unlink(ref int head, ref int tail, int index)
    {
        if (previous[index] >= 0)
        {
            next[previous[index]] = next[index];
        }
        else
        {
            head = next[index];
        }
        if (next[index] >= 0)
        {
            previous[next[index]] = previous[index];
        }
        else
        {
            tail = previous[index];
        }
        next[index] = -1;
        previous[index] = -1;
    }
}
