namespace Liberty.Graphics;

public ref struct ScopedState<T>
{
    private readonly ref T _state;
    private readonly T _saved;

    public ScopedState(ref T state, T value)
    {
        _state = ref state;
        _saved = state;
        state = value;
    }

    public readonly void Dispose() => _state = _saved;
}
