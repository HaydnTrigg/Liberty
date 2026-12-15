namespace Liberty.Server;

public class ServerSettings
{
    public void SetMultipleCharacters(bool allow)
    {
        Startup.MultipleCharacters = allow;
    }

    public bool GetAllowNewPlayers()
    {
        return Startup.AllowNewPlayers;
    }

    public bool GetAllowPvp()
    {
        return Startup.AllowPvp;
    }

    public string IniName = "";

    public string BandwidthLog = "";

    public string IniPath = "";

    public string LocalIniPath = "";

    public string ServerName = "";

    public string Description = "";

    public string Password = "";

    public global::System.Collections.Generic.List<int> LogKinds = new();

    public global::Liberty.Platform.LogSeverity LogLevel;

    public ServerStartupInfo Startup = new();

    public ServerSettings()
    {
        LogLevel = global::Liberty.Platform.LogSeverity.Trace1;

        Startup.Zero();

        Startup.AllowPvp = false;
        Startup.AllowNewPlayers = true;
        Startup.Port = global::Liberty.Network.HostSession.DefaultServerPort;

        IniName = "Liberty.ini";
        IniPath = "Liberty.ini";

        LogKinds.Add(ServerLog.GeneralLogKind);
    }

    public void SetIniPaths(string modulePath)
    {
        string folder = global::System.IO.Path.GetDirectoryName(modulePath) ?? "";
        IniPath = global::System.IO.Path.Join(folder, IniName);
        LocalIniPath = global::System.IO.Path.Join(folder, LocalIniPrefix + IniName);

        Startup.IniPath = IniPath;
    }

    public void SetBandwidthLog(string fileName)
    {
        BandwidthLog = fileName;
    }

    public void AddLogKind(int kind)
    {
        LogKinds.Add(kind);
    }

    public bool SetLogLevel(global::Liberty.Platform.LogSeverity level)
    {
        if (level <= global::Liberty.Platform.LogSeverity.Fatal || level >= global::Liberty.Platform.LogSeverity.Trace5)
        {
            return false;
        }

        LogLevel = level;
        return true;
    }

    public void SetMaxPlayers(int count)
    {
        if (count == 0)
        {
            return;
        }

        Startup.MaxPlayers = count;
    }

    public void SetPort(int port)
    {
        Startup.Port = port;
    }

    public void SetAllowNewPlayers(bool allow)
    {
        Startup.AllowNewPlayers = allow;
    }

    public void SetAllowPvp(bool allow)
    {
        Startup.AllowPvp = allow;
    }

    internal const string LocalIniPrefix = "SrvLocal-";
}
