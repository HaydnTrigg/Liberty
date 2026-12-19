using System;

namespace Liberty.Engine.Scene.Animation;

internal sealed class MotionStack
{
    private const int MaximumEntries = 256;

    private readonly MotionNode[] _list = new MotionNode[MaximumEntries];
    private int _index;

    public bool IsEmpty => _index == 0;

    public void Push(MotionNode node)
    {
        if (_index < MaximumEntries)
        {
            _list[_index++] = node;
        }
    }

    public MotionNode? Pop() => _index != 0 ? _list[--_index] : null;

    public void Clear()
    {
        Array.Clear(_list, 0, _index);
        _index = 0;
    }

    public void Evaluate(Span<float> destination) => Pop()?.Evaluate(destination, this);
}
