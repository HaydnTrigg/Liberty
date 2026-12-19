using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace Liberty.Engine.Scene;

public abstract class ComponentSlot
{
    private static int s_count;

    private protected ComponentSlot() => Index = Interlocked.Increment(ref s_count) - 1;

    private protected int Index { get; }

    internal void Clear(object?[] values)
    {
        if (Index < values.Length)
        {
            values[Index] = null;
        }
    }
}

public sealed class ComponentSlot<T> : ComponentSlot
{
    internal bool TryGet(object?[] values, [MaybeNullWhen(false)] out T value)
    {
        if (Index < values.Length && values[Index] is T found)
        {
            value = found;
            return true;
        }
        value = default;
        return false;
    }

    internal void Set(ref object?[] values, T value)
    {
        if (Index >= values.Length)
        {
            Array.Resize(ref values, Index + 1);
        }
        values[Index] = value;
    }
}
