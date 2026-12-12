using System;

namespace Liberty.Client.Flight;

public class NameValue
{
    public string? Name;
    public uint Value;

    public static bool Find(NameValue[] table, string? key, ref uint result, uint count)
    {
        for (uint entryIndex = 0; entryIndex < count; entryIndex++)
        {
            NameValue entry = table[entryIndex];
            if (entry.Name != null && string.Equals(key, entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                result = entry.Value;
                return true;
            }
        }
        return false;
    }
}
