using System;
using System.IO;
using Liberty.Files.Ini;
using Liberty.Network;
using Liberty.Platform;

namespace Liberty.Server;

public sealed class ServerConfig
{
    private const int MinPlayerCount = 1;
    private const int MaxPlayerCount = 128;
    private const int MaxNameCharacters = 32;
    private const int MaxDescriptionCharacters = 128;
    private const int MaxPasswordCharacters = 16;
    private const int OldestConfigVersion = 2;
    private const int PvpConfigVersion = 3;
    private const int ConfigVersion = 4;
    private const string ConfigFile = "LibertyServer.cfg";

    public string Name = "";
    public string Description = "";
    public string Password = "";
    public bool AllowNewPlayers = true;
    public bool InternetAccessible = true;
    public int MaxPlayers = Protocol.DefaultMaxPlayers;
    public bool AllowPvp;
    public bool MultipleCharacters = true;

    private static string FilePath => ServerModule.Current.Players.MakeLocalUserPath(ConfigFile);

    public static ServerConfig Read()
    {
        ServerConfig config = new();
        try
        {
            using BinaryReader reader = new(new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            int version = reader.ReadInt32();
            if (version < OldestConfigVersion || version > ConfigVersion)
            {
                return config;
            }
            config.Name = ReadText(reader, MaxNameCharacters);
            config.Description = ReadText(reader, MaxDescriptionCharacters);
            config.Password = ReadText(reader, MaxPasswordCharacters);
            config.AllowNewPlayers = reader.ReadBoolean();
            config.InternetAccessible = reader.ReadBoolean();
            config.MaxPlayers = reader.ReadInt32();
            config.AllowPvp = version >= PvpConfigVersion ? reader.ReadBoolean() : config.AllowPvp;
            config.MultipleCharacters = version >= ConfigVersion ? reader.ReadBoolean() : config.MultipleCharacters;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
        return config;
    }

    public void Write()
    {
        ServerModule.Current.Players.BuildLocalUserDirectory();
        try
        {
            using BinaryWriter writer = new(new FileStream(FilePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite));
            writer.Write(ConfigVersion);
            WriteText(writer, Name, MaxNameCharacters);
            WriteText(writer, Description, MaxDescriptionCharacters);
            WriteText(writer, Password, MaxPasswordCharacters);
            writer.Write(AllowNewPlayers);
            writer.Write(InternetAccessible);
            writer.Write(MaxPlayers);
            writer.Write(AllowPvp);
            writer.Write(MultipleCharacters);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    public bool TrySet(string option)
    {
        int colon = option.IndexOf(':');
        string value = option[(colon + 1)..];
        switch (colon < 0 ? "" : option[..colon].ToLowerInvariant())
        {
            case "name":
                Name = FixedField.Text(value, MaxNameCharacters);
                return true;
            case "description":
                Description = FixedField.Text(value, MaxDescriptionCharacters);
                return true;
            case "password":
                Password = FixedField.Text(value, MaxPasswordCharacters);
                return true;
            case "players":
                MaxPlayers = Numbers.ParseClampedInt(value);
                return true;
            case "newplayers":
                AllowNewPlayers = ParseFlag(value);
                return true;
            case "pvp":
                AllowPvp = ParseFlag(value);
                return true;
            case "multichar":
                MultipleCharacters = ParseFlag(value);
                return true;
            default:
                return false;
        }
    }

    public bool Validate()
    {
        if (MaxPlayers < MinPlayerCount || MaxPlayers > MaxPlayerCount)
        {
            Log.Write(LogSeverity.Error, $"Please check the number of people that you want to let play at one time.  That number must be between {MinPlayerCount} and {MaxPlayerCount}.");
            return false;
        }
        if (Name.Length == 0)
        {
            Log.Write(LogSeverity.Error, "You must provide a name for your server (-name:<name>).");
            return false;
        }
        return true;
    }

    private static bool ParseFlag(string value) =>
        value == "1" || value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("on", StringComparison.OrdinalIgnoreCase) || value.Equals("true", StringComparison.OrdinalIgnoreCase);

    private static string ReadText(BinaryReader reader, int maxCharacters) =>
        FixedField.Text(Text.FromUtf16(reader.ReadBytes((maxCharacters + 1) * sizeof(char))), maxCharacters);

    private static void WriteText(BinaryWriter writer, string text, int maxCharacters) =>
        writer.Write(Text.ToUtf16(text.PadRight(maxCharacters + 1, '\0')));
}
