using System.Collections.Generic;
using Liberty.Files.Text;
using static Liberty.Game.Common.StringCache_cpp;

namespace Liberty.Game.Common;

public partial struct CacheString
{
    public void clear()
    {
        value = pool;
    }
}

public partial struct ID_String
{
    public void clear()
    {
        id = 0;
    }

    public readonly bool IsEmpty()
    {
        return id == 0;
    }

    public readonly string get_string()
    {
        return $"0x{id:x}";
    }
}

public static partial class Globals
{
    public static string? StringAlloc(string? text, bool unique)
    {
        if (text == null || text.Length == 0)
        {
            return pool;
        }

        int length = text.Length;
        if (unique)
        {
            if (!fits(length))
            {
                return pool;
            }
            pool_top -= (uint)(length + 1);
            string copy = new string(text.ToCharArray());
            return copy;
        }

        strings ??= new Dictionary<string, string>(AsciiLowerCaseComparer.Instance);
        if (strings.TryGetValue(text, out string? found))
        {
            return found;
        }

        if (!fits(length))
        {
            return pool;
        }
        string copy1 = new string(text.ToCharArray());
        strings[copy1] = copy1;
        pool_bottom += (uint)(length + 1);
        return copy1;
    }

    public static void StringShutdown()
    {
        strings = null;
    }
}

internal static partial class StringCache_cpp
{
    internal static string pool = "";
    internal const uint pool_size = 0x180000;

    internal static uint pool_bottom = 1;
    internal static uint pool_top = pool_size;

    internal static Dictionary<string, string>? strings;

    internal static bool fits(int length)
    {
        if ((uint)length + 1 > pool_top - pool_bottom)
        {
            COMMON_ERROR("Common/StringCache.cpp", 52, $"StringCache overflow! ({((int)(pool_size / 1024))} KB)");
            return false;
        }
        return true;
    }
}
