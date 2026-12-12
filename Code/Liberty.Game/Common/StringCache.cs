using System.Collections.Generic;
using Liberty.Files.Text;

namespace Liberty.Game.Common;

public static class StringCache
{
    public static string? Allocate(string? text, bool unique)
    {
        if (text == null || text.Length == 0)
        {
            return s_emptyString;
        }

        int length = text.Length;
        if (unique)
        {
            if (!Fits(length))
            {
                return s_emptyString;
            }
            s_poolTop -= (uint)(length + 1);
            string copy = new string(text.ToCharArray());
            return copy;
        }

        s_strings ??= new Dictionary<string, string>(AsciiLowerCaseComparer.Instance);
        if (s_strings.TryGetValue(text, out string? found))
        {
            return found;
        }

        if (!Fits(length))
        {
            return s_emptyString;
        }
        string cached = new string(text.ToCharArray());
        s_strings[cached] = cached;
        s_poolBottom += (uint)(length + 1);
        return cached;
    }

    public static void Shutdown()
    {
        s_strings = null;
    }

    internal static string s_emptyString = "";

    internal const uint PoolSize = 0x180000;

    internal static uint s_poolBottom = 1;

    internal static uint s_poolTop = StringCache.PoolSize;

    internal static Dictionary<string, string>? s_strings;

    internal static bool Fits(int length)
    {
        if ((uint)length + 1 > StringCache.s_poolTop - StringCache.s_poolBottom)
        {
            GameLog.Error($"StringCache overflow! ({((int)(StringCache.PoolSize / 1024))} KB)");
            return false;
        }
        return true;
    }
}
