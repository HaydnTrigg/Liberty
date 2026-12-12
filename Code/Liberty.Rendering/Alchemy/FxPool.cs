namespace Liberty.Rendering.Alchemy;

internal sealed class FxPool<TParticle> where TParticle : FxParticle<TParticle>, new()
{
    private readonly TParticle[] _slots;
    private readonly int[] _next;
    private readonly int[] _previous;
    private int _usedHead = -1;
    private int _usedTail = -1;
    private int _freeHead = -1;
    private int _freeTail = -1;

    public FxPool(int count)
    {
        _slots = new TParticle[count];
        _next = new int[count];
        _previous = new int[count];
        for (int index = 0; index < count; index++)
        {
            _slots[index] = new TParticle { Slot = index };
            PushBack(ref _freeHead, ref _freeTail, index);
        }
        FreeCount = count;
    }

    public int FreeCount { get; private set; }

    public TParticle? Oldest => _usedHead >= 0 ? _slots[_usedHead] : null;

    public TParticle Allocate()
    {
        int index = _freeHead;
        FreeCount--;
        Unlink(ref _freeHead, ref _freeTail, index);
        PushBack(ref _usedHead, ref _usedTail, index);
        return _slots[index];
    }

    public void Free(TParticle particle)
    {
        Unlink(ref _usedHead, ref _usedTail, particle.Slot);
        PushBack(ref _freeHead, ref _freeTail, particle.Slot);
        FreeCount++;
    }

    private void PushBack(ref int head, ref int tail, int index)
    {
        _next[index] = -1;
        _previous[index] = tail;
        if (tail >= 0)
        {
            _next[tail] = index;
        }
        else
        {
            head = index;
        }
        tail = index;
    }

    private void Unlink(ref int head, ref int tail, int index)
    {
        if (_previous[index] >= 0)
        {
            _next[_previous[index]] = _next[index];
        }
        else
        {
            head = _next[index];
        }
        if (_next[index] >= 0)
        {
            _previous[_next[index]] = _previous[index];
        }
        else
        {
            tail = _previous[index];
        }
        _next[index] = -1;
        _previous[index] = -1;
    }
}
