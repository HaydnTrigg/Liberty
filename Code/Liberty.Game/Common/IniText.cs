using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public static class IniText
{
    public static void ParseGuid(string text, ref Guid guid)
    {
        int brace = text.IndexOf('{');
        guid = Guid.TryParse(brace < 0 ? text : text[brace..], out Guid parsed) ? parsed : default;
    }

    public static double ParseNumber(string text)
    {
        return Numbers.ParseNumber(text);
    }

    public static string? Field(string text, uint index)
    {
        return Numbers.CommaSeparatedField(text, index).ToString();
    }

    public static double FieldNumber(string text, uint index)
    {
        return Numbers.ParseDouble(IniText.Field(text, index));
    }
}
