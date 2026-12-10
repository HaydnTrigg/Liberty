using System;

namespace Liberty.Game.Runtime;

public static partial class ModuleStatics
{
    public static void RestoreReadOnly<T>(T current, T fresh, string name)
    {
        switch (current)
        {
            case null when fresh is null:
            case ValueType or string when Equals(current, fresh):
                return;
            case Array array when fresh is Array copy && copy.Length == array.Length:
                Array.Copy(copy, array, array.Length);
                return;
            case ValueType or string:
                throw new InvalidOperationException($"the static readonly {name} changed from its initializer");
            default:
                throw new InvalidOperationException($"the static readonly {name} holds a {current?.GetType().Name ?? "null"}, which cannot be put back: make it a plain static");
        }
    }
}
