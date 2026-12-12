using System;
using System.Collections.Immutable;

namespace Liberty.Game.Content;

public sealed class NamedValue
{
    public string? Name { get; init; }

    public int Value { get; init; }

    public static bool Find(ImmutableArray<NamedValue> table, uint count, string? name, ref int value)
    {
        for (uint entryIndex = 0; entryIndex < count; entryIndex++)
        {
            if (table[(int)entryIndex].Name != null && string.Equals(name, table[(int)entryIndex].Name, StringComparison.OrdinalIgnoreCase))
            {
                value = table[(int)entryIndex].Value;
                return true;
            }
        }
        return false;
    }

    public static void Find(ImmutableArray<NamedValue> table, uint count, string? name, ref uint value)
    {
        for (uint entryIndex = 0; entryIndex < count; entryIndex++)
        {
            if (table[(int)entryIndex].Name != null && string.Equals(name, table[(int)entryIndex].Name, StringComparison.OrdinalIgnoreCase))
            {
                value = (uint)table[(int)entryIndex].Value;
                return;
            }
        }
    }
}
