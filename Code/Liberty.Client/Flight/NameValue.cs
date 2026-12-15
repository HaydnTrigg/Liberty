using System;

namespace Liberty.Client.Flight;

public class NameValue<T>
    where T : struct
{
    public string? Name;
    public T Value = default;

    public static bool Find(NameValue<T>[] table, string? key, ref T result)
    {
        foreach (NameValue<T> entry in table)
        {
            if (entry.Name != null && string.Equals(key, entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                result = entry.Value;
                return true;
            }
        }
        return false;
    }
}
