namespace Liberty.Game.Runtime;

public static class Text
{
    public static string Fit(string? text, int maxChars)
    {
        if (text is null)
        {
            return null!;
        }
        return text.Length <= maxChars ? text : text[..System.Math.Max(maxChars, 0)];
    }

    public static string FromWide(System.ReadOnlySpan<char> text)
    {
        int length = System.MemoryExtensions.IndexOf(text, (char)0);
        return new string(length < 0 ? text : text[..length]);
    }

    public static string FromWide(System.ReadOnlySpan<ushort> text) =>
        FromWide(System.Runtime.InteropServices.MemoryMarshal.Cast<ushort, char>(text));
}
