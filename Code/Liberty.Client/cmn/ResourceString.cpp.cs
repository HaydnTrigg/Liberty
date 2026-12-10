
namespace Liberty.Client;
using static Liberty.Client.ResourceString_cpp;

public static partial class Globals
{
    public static int LoadResourceString(uint id, ref string buffer, int count)
    {
        if (count < 1)
        {
            return 0;
        }

        int length = LoadStringTableEntry(id, ref buffer, count);
        if (length == 0)
        {
            uint size = 0;
            string? text = null;
            if (RichDisplay_FindInfocard(id, ref text, ref size))
            {
                uint n = size - 1;
                if (n >= (uint)(count - 1))
                {
                    n = (uint)(count - 1);
                }
                uint available = text != null && text.Length > 0 ? (uint)(text.Length - 1) : 0;
                if (n > available)
                {
                    n = available;
                }
                buffer = n == 0 ? "" : Text.FromWide(global::System.MemoryExtensions.AsSpan(text, 1, (int)n));
                return (int)n;
            }
        }
        return length;
    }
}

internal static partial class ResourceString_cpp
{
    internal static int LoadStringTableEntry(uint id, ref string buffer, int count)
    {
        string? text = null;
        uint length = 0;
        if (!RichDisplay_FindString(id, ref text, ref length))
        {
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref buffer))
            {
                buffer = "";
            }
            return 0;
        }
        if (global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref buffer))
        {
            return (int)length;
        }

        uint n = (uint)(count - 1);
        if (n >= length)
        {
            n = length;
        }
        buffer = Text.FromWide(global::System.MemoryExtensions.AsSpan(text, 0, (int)n));
        return (int)n;
    }
}
