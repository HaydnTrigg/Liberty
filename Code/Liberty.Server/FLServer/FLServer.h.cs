global using static Liberty.Server.FLServer_h;

namespace Liberty.Server;

public sealed partial class ServerConfig
{
    public string name = "";
    public string description = "";
    public string password = "";
    public bool allow_new_players = true;
    public bool internet_accessible = true;
    public int max_players = 16;
    public bool allow_pvp;
    public bool multiple_characters = true;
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
    private global::System.IO.StreamWriter? m_bandwidthLog;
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
