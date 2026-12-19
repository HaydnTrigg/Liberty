using System;

namespace Liberty.Game.Server;

public static class FixedField
{
    public static string Text(string text, int limit)
    {
        int end = text.IndexOf('\0');
        return text.Substring(0, Math.Min(end < 0 ? text.Length : end, limit));
    }
}
