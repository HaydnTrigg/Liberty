using System;
using System.Globalization;
using System.IO;
using Liberty.Files.Ini;
using Liberty.Network;
using Liberty.Platform;

namespace Liberty.Server;

public sealed class ServerConfig
{
    private const int MinPlayerCount = 1;
    private const int MaxPlayerCount = Protocol.MaxPlayers;
    private const int MaxNameCharacters = Protocol.MaxServerNameLength;
    private const int MaxDescriptionCharacters = Protocol.MaxServerDescriptionLength;
    private const int MaxPasswordCharacters = 16;
    private const string ConfigFile = "LibertyServer.ini";
    private const string ConfigSection = "Server";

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
        IniReader ini = new();
        if (!ini.Open(FilePath))
        {
            return config;
        }
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader(ConfigSection))
            {
                continue;
            }
            while (ini.ReadValue())
            {
                if (ini.IsValue("name"))
                {
                    config.Name = FixedField.Text(ini.Value, MaxNameCharacters);
                }
                else if (ini.IsValue("description"))
                {
                    config.Description = FixedField.Text(ini.Value, MaxDescriptionCharacters);
                }
                else if (ini.IsValue("password"))
                {
                    config.Password = FixedField.Text(ini.Value, MaxPasswordCharacters);
                }
                else if (ini.IsValue("new_players"))
                {
                    config.AllowNewPlayers = ini.GetBool(0);
                }
                else if (ini.IsValue("internet"))
                {
                    config.InternetAccessible = ini.GetBool(0);
                }
                else if (ini.IsValue("max_players"))
                {
                    config.MaxPlayers = ini.GetInt(0);
                }
                else if (ini.IsValue("pvp"))
                {
                    config.AllowPvp = ini.GetBool(0);
                }
                else if (ini.IsValue("multiple_characters"))
                {
                    config.MultipleCharacters = ini.GetBool(0);
                }
            }
        }
        return config;
    }

    public void Write()
    {
        ServerModule.Current.Players.BuildLocalUserDirectory();
        string text = string.Create(CultureInfo.InvariantCulture,
            $"[{ConfigSection}]\r\nname = {Name}\r\ndescription = {Description}\r\npassword = {Password}\r\n" +
            $"new_players = {Flag(AllowNewPlayers)}\r\ninternet = {Flag(InternetAccessible)}\r\nmax_players = {MaxPlayers}\r\n" +
            $"pvp = {Flag(AllowPvp)}\r\nmultiple_characters = {Flag(MultipleCharacters)}\r\n");
        try
        {
            File.WriteAllText(FilePath, text);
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

    private static string Flag(bool value) => value ? "true" : "false";
}
