using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Content;

public static class NameLimits
{
    public const int Nickname = 47;

    public const int LongName = 63;

    public const int ShortName = 31;

    public const int FileName = 127;

    public const int MissionName = 59;

    public const int MissionType = 23;

    public const int Line = 255;

    [return: NotNullIfNotNull(nameof(text))]
    public static string? Cut(string? text, int maxLength)
    {
        return text is null || text.Length <= maxLength ? text : text.Substring(0, maxLength);
    }
}
