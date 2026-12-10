
namespace Liberty.Server;
using static Liberty.Server.ServerConfig_cpp;
using MemoryMarshal = global::System.Runtime.InteropServices.MemoryMarshal;

public static partial class Globals
{
    public static void DefaultServerConfig(ref ServerConfig config)
    {
        config.Zero();
        config.version = CONFIG_VERSION;
        config.allow_new_players = 1;
        config.internet_accessible = 1;
        config.max_players = 16;
        config.multiple_characters = 1;
    }

    public static bool ReadServerConfig(ref ServerConfig config)
    {
        string path = "";
        Players.MakeLocalUserPath(ref path, CONFIG_FILE);

        CFile? file = CFile.fopen(path, "rb");
        if (file == null)
        {
            return false;
        }

        CFile.fread(Bytes(ref config.version), sizeof(int), 1, file);
        if (config.version >= CONFIG_VERSION_2 && config.version <= CONFIG_VERSION)
        {
            CFile.fread(MemoryMarshal.AsBytes((global::System.Span<char>)config.name), 33 * sizeof(char), 1, file);
            CFile.fread(MemoryMarshal.AsBytes((global::System.Span<char>)config.description), 129 * sizeof(char), 1, file);
            CFile.fread(MemoryMarshal.AsBytes((global::System.Span<char>)config.password), 17 * sizeof(char), 1, file);
            CFile.fread(Bytes(ref config.allow_new_players), 1, 1, file);
            CFile.fread(Bytes(ref config.internet_accessible), 1, 1, file);
            CFile.fread(Bytes(ref config.max_players), sizeof(int), 1, file);
            if (config.version >= CONFIG_VERSION_3)
            {
                CFile.fread(Bytes(ref config.allow_pvp), 1, 1, file);
            }
            if (config.version >= CONFIG_VERSION)
            {
                CFile.fread(Bytes(ref config.multiple_characters), 1, 1, file);
            }
        }
        CFile.fclose(file);

        config.name[CONFIG_NAME_CHARS] = '\0';
        config.description[CONFIG_DESCRIPTION_CHARS] = '\0';
        config.password[CONFIG_PASSWORD_CHARS] = '\0';
        return true;
    }

    public static void WriteServerConfig(in ServerConfig config)
    {
        Players.BuildLocalUserDir();

        string path = "";
        Players.MakeLocalUserPath(ref path, CONFIG_FILE);

        CFile? file = CFile.fopen(path, "wb");
        if (file != null)
        {
            int version = CONFIG_VERSION;
            ServerConfig copy = config;
            CFile.fwrite(Bytes(ref version), sizeof(int), 1, file);
            CFile.fwrite(MemoryMarshal.AsBytes((global::System.Span<char>)copy.name), 33 * sizeof(char), 1, file);
            CFile.fwrite(MemoryMarshal.AsBytes((global::System.Span<char>)copy.description), 129 * sizeof(char), 1, file);
            CFile.fwrite(MemoryMarshal.AsBytes((global::System.Span<char>)copy.password), 17 * sizeof(char), 1, file);
            CFile.fwrite(Bytes(ref copy.allow_new_players), 1, 1, file);
            CFile.fwrite(Bytes(ref copy.internet_accessible), 1, 1, file);
            CFile.fwrite(Bytes(ref copy.max_players), sizeof(int), 1, file);
            CFile.fwrite(Bytes(ref copy.allow_pvp), 1, 1, file);
            CFile.fwrite(Bytes(ref copy.multiple_characters), 1, 1, file);
            CFile.fclose(file);
        }
    }

    public static void ApplyServerConfigOverrides(ref ServerConfig config, ServerConfigOverrides overrides)
    {
        if (overrides.name != null)
        {
            SetField(config.name, CONFIG_NAME_CHARS, overrides.name);
        }
        if (overrides.description != null)
        {
            SetField(config.description, CONFIG_DESCRIPTION_CHARS, overrides.description);
        }
        if (overrides.password != null)
        {
            SetField(config.password, CONFIG_PASSWORD_CHARS, overrides.password);
        }
        if (overrides.max_players.HasValue)
        {
            config.max_players = overrides.max_players.Value;
        }
        if (overrides.allow_new_players.HasValue)
        {
            config.allow_new_players = (byte)(overrides.allow_new_players.Value ? 1 : 0);
        }
        if (overrides.allow_pvp.HasValue)
        {
            config.allow_pvp = (byte)(overrides.allow_pvp.Value ? 1 : 0);
        }
        if (overrides.multiple_characters.HasValue)
        {
            config.multiple_characters = (byte)(overrides.multiple_characters.Value ? 1 : 0);
        }
    }

    public static bool ValidateServerConfig(in ServerConfig config)
    {
        uint error = Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR);

        if (config.max_players < CONFIG_MIN_PLAYERS || config.max_players > CONFIG_MAX_PLAYERS)
        {
            ServerLogf(error, "Please check the number of people that you want to let play at one time.  That number must be between %d and %d.", CONFIG_MIN_PLAYERS, CONFIG_MAX_PLAYERS);
            return false;
        }
        if (config.name[0] == 0)
        {
            ServerLogf(error, "You must provide a name for your server (-name:<name>).");
            return false;
        }
        return true;
    }
}

internal static partial class ServerConfig_cpp
{
    public const int CONFIG_VERSION_2 = 2;
    public const int CONFIG_VERSION_3 = 3;
    public const int CONFIG_VERSION = 4;
    internal const string CONFIG_FILE = "LibertyServer.cfg";

    internal static global::System.Span<byte> Bytes<T>(ref T value) where T : unmanaged =>
        MemoryMarshal.AsBytes(new global::System.Span<T>(ref value));

    internal static void SetField(global::System.Span<char> field, int chars, string value)
    {
        int i = 0;
        for (; i < chars && i < value.Length && value[i] != '\0'; i++)
        {
            field[i] = value[i];
        }
        for (; i < chars; i++)
        {
            field[i] = '\0';
        }
        field[chars] = '\0';
    }
}
