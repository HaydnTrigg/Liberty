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

    private static string[] get_string_buffers = Arrays.Text(4);

    private static int get_string_next = 0;

    public readonly string? get_string()
    {
        int text = get_string_next++ & 3;
        get_string_buffers[text] = "0x" + CRuntime._itoa((int)id, 16);
        return get_string_buffers[text];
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
            unique_count++;
            return copy;
        }

        if (strings == null)
        {
            strings = new StdMap<string?, string?>(CRuntime.StrICmpOrder);
        }
        var found = strings.find(text);
        if (found != strings.end())
        {
            return found.Value.second;
        }

        if (!fits(length))
        {
            return pool;
        }
        string copy1 = new string(text.ToCharArray());
        strings[copy1] = copy1;
        pool_bottom += (uint)(length + 1);
        cached_count++;
        return copy1;
    }

    public static void StringShutdown()
    {
        strings = null;
    }
}

internal static partial class StringCache_cpp
{
    internal static string pool { get; set => field = Text.Fit(value, 1572863); } = "";
    internal const uint pool_size = 0x180000;

    internal static uint pool_bottom = 1;
    internal static uint pool_top = pool_size;
    internal static int cached_count = 1;
    internal static int unique_count = 0;

    public partial class StringLess
    {
        public bool Invoke(string? a, string? b)
        {
            return CRuntime.StrICmp(a, b) < 0;
        }
    }

    internal static StdMap<string?, string?>? strings;

    internal static bool fits(int length)
    {
        if ((uint)length + 1 > pool_top - pool_bottom)
        {
            COMMON_ERROR("Common/StringCache.cpp", 52, "StringCache overflow! (%d KB)", (int)(pool_size / 1024));
            return false;
        }
        return true;
    }
}
