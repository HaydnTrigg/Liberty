using System;

namespace Liberty.Game.Common;

public static class IniText
{
    public static void ParseGuid(string? text, ref Guid guid)
    {
        int brace = text!.IndexOf('{');
        guid = Guid.TryParse(brace < 0 ? text : text[brace..], out Guid parsed) ? parsed : default;
    }

    public static double ParseNumber(string? text)
    {
        return global::Liberty.Files.Ini.IniReader.ParseNumber(text!);
    }

    public static string? Field(string? text, uint index)
    {
        return global::Liberty.Files.Ini.IniReader.CommaSeparatedField(text!, index);
    }

    public static double FieldNumber(string? text, uint index)
    {
        return LeadingNumber.Real(IniText.Field(text, index));
    }
}
