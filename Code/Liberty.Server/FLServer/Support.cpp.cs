
namespace Liberty.Server;
using static Liberty.Server.Support_cpp;

public static partial class Globals
{
    public static void SetVersion(uint major, uint minor, uint build)
    {
        s_version = (int)((build & 0xFFFF) | ((((major & 0xFF) << 8) | (minor & 0xFF)) << 16));
    }

    public static int VersionPacked()
    {
        return s_version;
    }

    public static int VersionMajor()
    {
        return (s_version >> 24) & 0xFF;
    }

    public static int VersionMinor()
    {
        return (s_version >> 16) & 0xFF;
    }

    public static int VersionBuild()
    {
        return s_version & 0xFFFF;
    }

    public static void LoadMotd()
    {
        string path = ServerModule.Current.Players.MakeLocalUserPath(MOTD_FILE);

        byte[] bytes = new byte[MOTD_MAX_CHARS * sizeof(char)];
        try
        {
            using global::System.IO.FileStream file = new(path, global::System.IO.FileMode.Open, global::System.IO.FileAccess.Read,
                global::System.IO.FileShare.ReadWrite);
            file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            return;
        }

        s_motd = FieldText(global::Liberty.Game.Text.FromUtf16(bytes), MOTD_MAX_CHARS);
        ServerModule.Current.Players.SetMOTD(ref s_motd);
    }

    public static void ApplyFloatingPointMode()
    {
    }
}

internal static partial class Support_cpp
{
    public const int MOTD_MAX_CHARS = 5120;
    internal static int s_version = 0;
    internal static string s_motd = "";
    internal const string MOTD_FILE = "motd.dat";
}
