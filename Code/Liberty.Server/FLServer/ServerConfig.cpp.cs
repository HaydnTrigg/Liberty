
namespace Liberty.Server;
using static Liberty.Server.ServerConfig_cpp;
using BinaryPrimitives = global::System.Buffers.Binary.BinaryPrimitives;

public sealed partial class ServerConfig
{
    internal byte[] ToBytes()
    {
        byte[] image = new byte[FILE_SIZE];
        BinaryPrimitives.WriteInt32LittleEndian(image, CONFIG_VERSION);
        WriteText(image, NAME_OFFSET, name);
        WriteText(image, DESCRIPTION_OFFSET, description);
        WriteText(image, PASSWORD_OFFSET, password);
        image[ALLOW_NEW_PLAYERS_OFFSET] = (byte)(allow_new_players ? 1 : 0);
        image[INTERNET_ACCESSIBLE_OFFSET] = (byte)(internet_accessible ? 1 : 0);
        BinaryPrimitives.WriteInt32LittleEndian(global::System.MemoryExtensions.AsSpan(image, MAX_PLAYERS_OFFSET), max_players);
        image[ALLOW_PVP_OFFSET] = (byte)(allow_pvp ? 1 : 0);
        image[MULTIPLE_CHARACTERS_OFFSET] = (byte)(multiple_characters ? 1 : 0);
        return image;
    }

    internal static ServerConfig FromBytes(byte[] image)
    {
        return new ServerConfig
        {
            name = ReadText(image, NAME_OFFSET, CONFIG_NAME_CHARS),
            description = ReadText(image, DESCRIPTION_OFFSET, CONFIG_DESCRIPTION_CHARS),
            password = ReadText(image, PASSWORD_OFFSET, CONFIG_PASSWORD_CHARS),
            allow_new_players = image[ALLOW_NEW_PLAYERS_OFFSET] != 0,
            internet_accessible = image[INTERNET_ACCESSIBLE_OFFSET] != 0,
            max_players = BinaryPrimitives.ReadInt32LittleEndian(global::System.MemoryExtensions.AsSpan(image, MAX_PLAYERS_OFFSET)),
            allow_pvp = image[ALLOW_PVP_OFFSET] != 0,
            multiple_characters = image[MULTIPLE_CHARACTERS_OFFSET] != 0,
        };
    }

    private static void WriteText(byte[] image, int offset, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(image, offset + i * 2), text[i]);
        }
    }

    private static string ReadText(byte[] image, int offset, int chars)
    {
        global::System.Text.StringBuilder text = new();
        for (int i = 0; i < chars; i++)
        {
            char character = (char)BinaryPrimitives.ReadUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(image, offset + i * 2));
            if (character == '\0')
            {
                break;
            }
            text.Append(character);
        }
        return text.ToString();
    }
}

public static partial class Globals
{
    public static ServerConfig ReadServerConfig()
    {
        ServerConfig config = new();
        string path = ServerModule.Current.Players.MakeLocalUserPath(CONFIG_FILE);

        global::System.IO.FileStream file;
        try
        {
            file = new(path, global::System.IO.FileMode.Open, global::System.IO.FileAccess.Read, global::System.IO.FileShare.ReadWrite);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            return config;
        }

        byte[] stored = new byte[FILE_SIZE];
        int length;
        using (file)
        {
            length = file.ReadAtLeast(stored, stored.Length, throwOnEndOfStream: false);
        }

        byte[] image = config.ToBytes();
        global::System.Array.Copy(stored, image, global::System.Math.Min(length, sizeof(int)));
        int version = BinaryPrimitives.ReadInt32LittleEndian(image);
        if (version >= CONFIG_VERSION_2 && version <= CONFIG_VERSION)
        {
            int size = version >= CONFIG_VERSION ? FILE_SIZE : version >= CONFIG_VERSION_3 ? MULTIPLE_CHARACTERS_OFFSET : ALLOW_PVP_OFFSET;
            global::System.Array.Copy(stored, image, global::System.Math.Min(length, size));
        }
        return ServerConfig.FromBytes(image);
    }

    public static void WriteServerConfig(ServerConfig config)
    {
        ServerModule.Current.Players.BuildLocalUserDir();

        string path = ServerModule.Current.Players.MakeLocalUserPath(CONFIG_FILE);
        try
        {
            using global::System.IO.FileStream file = new(path, global::System.IO.FileMode.Create, global::System.IO.FileAccess.Write,
                global::System.IO.FileShare.ReadWrite);
            file.Write(config.ToBytes());
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
        }
    }

    public static void ApplyServerConfigOverrides(ServerConfig config, ServerConfigOverrides overrides)
    {
        if (overrides.name != null)
        {
            config.name = FieldText(overrides.name, CONFIG_NAME_CHARS);
        }
        if (overrides.description != null)
        {
            config.description = FieldText(overrides.description, CONFIG_DESCRIPTION_CHARS);
        }
        if (overrides.password != null)
        {
            config.password = FieldText(overrides.password, CONFIG_PASSWORD_CHARS);
        }
        if (overrides.max_players.HasValue)
        {
            config.max_players = overrides.max_players.Value;
        }
        if (overrides.allow_new_players.HasValue)
        {
            config.allow_new_players = overrides.allow_new_players.Value;
        }
        if (overrides.allow_pvp.HasValue)
        {
            config.allow_pvp = overrides.allow_pvp.Value;
        }
        if (overrides.multiple_characters.HasValue)
        {
            config.multiple_characters = overrides.multiple_characters.Value;
        }
    }

    public static bool ValidateServerConfig(ServerConfig config)
    {
        global::Liberty.Platform.LogSeverity error = global::Liberty.Platform.LogSeverity.Error;

        if (config.max_players < CONFIG_MIN_PLAYERS || config.max_players > CONFIG_MAX_PLAYERS)
        {
            ServerLogf(error, $"Please check the number of people that you want to let play at one time.  That number must be between {CONFIG_MIN_PLAYERS} and {CONFIG_MAX_PLAYERS}.");
            return false;
        }
        if (config.name.Length == 0)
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

    internal const int NAME_OFFSET = sizeof(int);
    internal const int DESCRIPTION_OFFSET = NAME_OFFSET + (CONFIG_NAME_CHARS + 1) * sizeof(char);
    internal const int PASSWORD_OFFSET = DESCRIPTION_OFFSET + (CONFIG_DESCRIPTION_CHARS + 1) * sizeof(char);
    internal const int ALLOW_NEW_PLAYERS_OFFSET = PASSWORD_OFFSET + (CONFIG_PASSWORD_CHARS + 1) * sizeof(char);
    internal const int INTERNET_ACCESSIBLE_OFFSET = ALLOW_NEW_PLAYERS_OFFSET + 1;
    internal const int MAX_PLAYERS_OFFSET = INTERNET_ACCESSIBLE_OFFSET + 1;
    internal const int ALLOW_PVP_OFFSET = MAX_PLAYERS_OFFSET + sizeof(int);
    internal const int MULTIPLE_CHARACTERS_OFFSET = ALLOW_PVP_OFFSET + 1;
    internal const int FILE_SIZE = MULTIPLE_CHARACTERS_OFFSET + 1;
}
