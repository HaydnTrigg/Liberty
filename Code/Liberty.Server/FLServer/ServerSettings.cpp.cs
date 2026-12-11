
namespace Liberty.Server;
using static Liberty.Server.ServerSettings_cpp;

public partial class ServerSettings
{
    public ServerSettings()
    {
        m_logLevel = (int)global::Liberty.Platform.LogSeverity.Trace1;

        m_startup.Zero();

        m_startup.allowPvp = false;
        m_startup.allowNewPlayers = true;
        m_startup.port = 14041;

        m_iniName = "Liberty.ini";
        m_iniPath = "Liberty.ini";

        m_logKinds.Add(GENERAL_LOG_KIND);
    }

    public void SetIniPaths(string? module_path)
    {
        string folder = global::System.IO.Path.GetDirectoryName(module_path) ?? "";
        m_iniPath = global::System.IO.Path.Join(folder, m_iniName);
        m_localIniPath = global::System.IO.Path.Join(folder, LOCAL_INI_PREFIX + m_iniName);

        m_startup.iniPath = m_iniPath;
    }

    public void SetBandwidthLog(string? file_name)
    {
        m_bandwidthLog = file_name!;
    }

    public void AddLogKind(int kind)
    {
        m_logKinds.Add(kind);
    }

    public bool SetLogLevel(int level)
    {
        if (level <= 0 || level >= 8)
        {
            return false;
        }

        m_logLevel = level;
        return true;
    }

    public void SetMaxPlayers(int count)
    {
        if (count == 0)
        {
            return;
        }

        m_startup.maxPlayers = count;
    }

    public void SetPort(int port)
    {
        m_startup.port = port;
    }

    public void SetAllowNewPlayers(bool allow)
    {
        m_startup.allowNewPlayers = allow;
    }

    public void SetAllowPvp(bool allow)
    {
        m_startup.allowPvp = allow;
    }
}

internal static partial class ServerSettings_cpp
{
    internal const string LOCAL_INI_PREFIX = "SrvLocal-";
}
