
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

    internal static char[] LoadMotd_buffer = new char[MOTD_MAX_CHARS + 1];

    public static void LoadMotd()
    {
        string path = "";
        Players.MakeLocalUserPath(ref path, MOTD_FILE);

        CFile? file = CFile.fopen(path, "rb");
        if (file != null)
        {
            global::System.Array.Clear(LoadMotd_buffer);
            CFile.fread(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(LoadMotd_buffer)), MOTD_MAX_CHARS * sizeof(char), 1, file);
            CFile.fclose(file);

            s_motd = Text.FromWide(LoadMotd_buffer);
            Players.SetMOTD(ref s_motd);
        }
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
