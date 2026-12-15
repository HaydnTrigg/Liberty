using BinaryPrimitives = global::System.Buffers.Binary.BinaryPrimitives;

namespace Liberty.Server;

public sealed class ServerConfig
{
    public string Name = "";

    public string Description = "";

    public string Password = "";

    public bool AllowNewPlayers = true;

    public bool InternetAccessible = true;

    public int MaxPlayers = global::Liberty.Network.HostSession.DefaultMaxPlayers;

    public bool AllowPvp;

    public bool MultipleCharacters = true;

    public const int MaxNameCharacters = 32;

    public const int MaxDescriptionCharacters = 128;

    public const int MaxPasswordCharacters = 16;

    public const int MinPlayerCount = 1;

    public const int MaxPlayerCount = 128;

    internal byte[] ToBytes()
    {
        byte[] image = new byte[FileSize];
        BinaryPrimitives.WriteInt32LittleEndian(image, ConfigVersion);
        WriteText(image, NameOffset, Name);
        WriteText(image, DescriptionOffset, Description);
        WriteText(image, PasswordOffset, Password);
        image[AllowNewPlayersOffset] = (byte)(AllowNewPlayers ? 1 : 0);
        image[InternetAccessibleOffset] = (byte)(InternetAccessible ? 1 : 0);
        BinaryPrimitives.WriteInt32LittleEndian(global::System.MemoryExtensions.AsSpan(image, MaxPlayersOffset), MaxPlayers);
        image[AllowPvpOffset] = (byte)(AllowPvp ? 1 : 0);
        image[MultipleCharactersOffset] = (byte)(MultipleCharacters ? 1 : 0);
        return image;
    }

    internal static ServerConfig FromBytes(byte[] image)
    {
        return new ServerConfig
        {
            Name = ReadText(image, NameOffset, MaxNameCharacters),
            Description = ReadText(image, DescriptionOffset, MaxDescriptionCharacters),
            Password = ReadText(image, PasswordOffset, MaxPasswordCharacters),
            AllowNewPlayers = image[AllowNewPlayersOffset] != 0,
            InternetAccessible = image[InternetAccessibleOffset] != 0,
            MaxPlayers = BinaryPrimitives.ReadInt32LittleEndian(global::System.MemoryExtensions.AsSpan(image, MaxPlayersOffset)),
            AllowPvp = image[AllowPvpOffset] != 0,
            MultipleCharacters = image[MultipleCharactersOffset] != 0,
        };
    }

    private static void WriteText(byte[] image, int offset, string text)
    {
        for (int characterIndex = 0; characterIndex < text.Length; characterIndex++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(image, offset + characterIndex * sizeof(char)), text[characterIndex]);
        }
    }

    private static string ReadText(byte[] image, int offset, int maxCharacters)
    {
        global::System.Text.StringBuilder text = new();
        for (int characterIndex = 0; characterIndex < maxCharacters; characterIndex++)
        {
            char character = (char)BinaryPrimitives.ReadUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(image, offset + characterIndex * sizeof(char)));
            if (character == '\0')
            {
                break;
            }
            text.Append(character);
        }
        return text.ToString();
    }

    public static ServerConfig Read()
    {
        ServerConfig config = new();
        string path = ServerModule.Current.Players.MakeLocalUserPath(ConfigFile);

        global::System.IO.FileStream file;
        try
        {
            file = new(path, global::System.IO.FileMode.Open, global::System.IO.FileAccess.Read, global::System.IO.FileShare.ReadWrite);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            return config;
        }

        byte[] stored = new byte[FileSize];
        int length;
        using (file)
        {
            length = file.ReadAtLeast(stored, stored.Length, throwOnEndOfStream: false);
        }

        byte[] image = config.ToBytes();
        global::System.Array.Copy(stored, image, global::System.Math.Min(length, sizeof(int)));
        int version = BinaryPrimitives.ReadInt32LittleEndian(image);
        if (version >= OldestConfigVersion && version <= ConfigVersion)
        {
            int size = version >= ConfigVersion ? FileSize : version >= PvpConfigVersion ? MultipleCharactersOffset : AllowPvpOffset;
            global::System.Array.Copy(stored, image, global::System.Math.Min(length, size));
        }
        return ServerConfig.FromBytes(image);
    }

    public static void Write(ServerConfig config)
    {
        ServerModule.Current.Players.BuildLocalUserDirectory();

        string path = ServerModule.Current.Players.MakeLocalUserPath(ConfigFile);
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

    public static void ApplyOverrides(ServerConfig config, ServerConfigOverrides overrides)
    {
        if (overrides.Name != null)
        {
            config.Name = FixedField.Text(overrides.Name, MaxNameCharacters);
        }
        if (overrides.Description != null)
        {
            config.Description = FixedField.Text(overrides.Description, MaxDescriptionCharacters);
        }
        if (overrides.Password != null)
        {
            config.Password = FixedField.Text(overrides.Password, MaxPasswordCharacters);
        }
        if (overrides.MaxPlayers.HasValue)
        {
            config.MaxPlayers = overrides.MaxPlayers.Value;
        }
        if (overrides.AllowNewPlayers.HasValue)
        {
            config.AllowNewPlayers = overrides.AllowNewPlayers.Value;
        }
        if (overrides.AllowPvp.HasValue)
        {
            config.AllowPvp = overrides.AllowPvp.Value;
        }
        if (overrides.MultipleCharacters.HasValue)
        {
            config.MultipleCharacters = overrides.MultipleCharacters.Value;
        }
    }

    public static bool Validate(ServerConfig config)
    {
        global::Liberty.Platform.LogSeverity error = global::Liberty.Platform.LogSeverity.Error;

        if (config.MaxPlayers < MinPlayerCount || config.MaxPlayers > MaxPlayerCount)
        {
            ServerLog.Write(error, $"Please check the number of people that you want to let play at one time.  That number must be between {MinPlayerCount} and {MaxPlayerCount}.");
            return false;
        }
        if (config.Name.Length == 0)
        {
            ServerLog.Write(error, "You must provide a name for your server (-name:<name>).");
            return false;
        }
        return true;
    }

    public const int OldestConfigVersion = 2;

    public const int PvpConfigVersion = 3;

    public const int ConfigVersion = 4;

    internal const string ConfigFile = "LibertyServer.cfg";

    internal const int NameOffset = sizeof(int);

    internal const int DescriptionOffset = NameOffset + (MaxNameCharacters + 1) * sizeof(char);

    internal const int PasswordOffset = DescriptionOffset + (MaxDescriptionCharacters + 1) * sizeof(char);

    internal const int AllowNewPlayersOffset = PasswordOffset + (MaxPasswordCharacters + 1) * sizeof(char);

    internal const int InternetAccessibleOffset = AllowNewPlayersOffset + 1;

    internal const int MaxPlayersOffset = InternetAccessibleOffset + 1;

    internal const int AllowPvpOffset = MaxPlayersOffset + sizeof(int);

    internal const int MultipleCharactersOffset = AllowPvpOffset + 1;

    internal const int FileSize = MultipleCharactersOffset + 1;
}
