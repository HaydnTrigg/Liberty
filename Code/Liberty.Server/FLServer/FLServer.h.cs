global using static Liberty.Server.FLServer_h;

namespace Liberty.Server;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 372)]
public partial struct ServerConfig
{
    [global::System.Runtime.InteropServices.FieldOffset(0)] public int version;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public Array33<char> name;
    [global::System.Runtime.InteropServices.FieldOffset(70)] public Array129<char> description;
    [global::System.Runtime.InteropServices.FieldOffset(328)] public Array17<char> password;
    [global::System.Runtime.InteropServices.FieldOffset(362)] public byte allow_new_players;
    [global::System.Runtime.InteropServices.FieldOffset(363)] public byte internet_accessible;
    [global::System.Runtime.InteropServices.FieldOffset(364)] public int max_players;
    [global::System.Runtime.InteropServices.FieldOffset(368)] public byte allow_pvp;
    [global::System.Runtime.InteropServices.FieldOffset(369)] public byte multiple_characters;

    public void Zero()
    {
        this = default;
    }
}

public partial class ServerConfigOverrides
{
    public string? name;
    public string? description;
    public string? password;
    public int? max_players;
    public bool? allow_new_players;
    public bool? allow_pvp;
    public bool? multiple_characters;
}

public partial class FLServerApp
{
    public ServerSettings m_settings = new();

    public enum ParseResult
    {
        PARSE_RUN = 0,
        PARSE_EXIT = 1,
    }

    private ServerConfigOverrides m_overrides = new();
    private CFile? m_bandwidthLog;
    private string m_censusPath = "";
}

public static partial class Globals
{
    public static FLServerApp? g_app;
}

public static partial class FLServer_h
{
    public const int CONFIG_NAME_CHARS = 32;
    public const int CONFIG_DESCRIPTION_CHARS = 128;
    public const int CONFIG_PASSWORD_CHARS = 16;
    public const int CONFIG_MIN_PLAYERS = 1;
    public const int CONFIG_MAX_PLAYERS = 128;
}
