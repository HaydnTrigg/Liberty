using Liberty.Files.Profile;
using Liberty.Platform;

namespace Liberty.Graphics;

internal static class GraphicsSettings
{
    private const string Section = "Graphics";

    public static bool Debug => Number("Debug", 0) != 0;

    public static uint TraceFrame => Number("Trace", 0);

    public static bool TextureCensus => Number("TextureCensus", 0) != 0;

    private static uint Number(string key, uint defaultValue)
    {
        string? value = Settings.GetValue(Section, key);
        return value == null ? defaultValue : ProfileSection.ParseUnsigned(value);
    }
}
