namespace Liberty.Game.Content;

public static partial class Globals
{
    public const int MaxNicknameLength = 47;
    public const int MaxLongNameLength = 63;
    public const int MaxShortNameLength = 31;
    public const int MaxFileNameLength = 127;
    public const int MaxMissionNameLength = 59;
    public const int MaxMissionTypeLength = 23;
    public const int MaxLineLength = 255;

    public static string CutText(string? text, int max)
    {
        return text is null || text.Length <= max ? text! : text.Substring(0, max);
    }
}
