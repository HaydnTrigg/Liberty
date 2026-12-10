
namespace Liberty.Server;
using static Liberty.Server.ServerSettings_cpp;

public partial class ServerSettings
{
    public ServerSettings()
    {
        m_logLevel = Fdump.SEV_TRACE_1;

        m_iniName = "";
        m_bandwidthLog = "";
        m_dir = "";
        m_drive = "";
        m_iniPath = "";
        m_localIniPath = "";
        m_startup.Zero();

        m_startup.allowPvp = false;
        m_startup.allowNewPlayers = true;
        m_startup.port = 14041;

        m_iniName = "Liberty.ini";
        m_iniPath = "Liberty.ini";

        m_logKinds.push_back(Fdump.ERR_GENERAL);
    }

    public bool SetIniPaths(string? module_path)
    {
        if (module_path!.Length != 0)
        {
            string local_name;

            CRuntime._splitpath(module_path, out string drive, out string dir, out _, out _);
            m_drive = drive;
            m_dir = dir;
            m_iniPath = CRuntime._makepath(m_drive, m_dir, m_iniName, null);

            local_name = LOCAL_INI_PREFIX;
            local_name += m_iniName;
            m_localIniPath = CRuntime._makepath(m_drive, m_dir, local_name, null);
        }
        else
        {
            m_iniPath = m_iniName;
            m_localIniPath = LOCAL_INI_PREFIX;
            m_localIniPath += m_iniName;
        }

        m_startup.iniPath = m_iniPath;
        return true;
    }

    public bool SetRemoteClientDll(string? dll_name)
    {
        if (dll_name!.Length == 0 || dll_name.Length > 260)
        {
            return false;
        }

        m_startup.clientDll = dll_name;
        return true;
    }

    public void SetBandwidthLog(string? file_name)
    {
        m_bandwidthLog = Text.Fit(file_name, 260 - 1);
    }

    public bool AddLogKind(int kind)
    {
        m_logKinds.push_back(kind);
        return true;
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

    public bool SetMaxPlayers(int count)
    {
        if (count == 0)
        {
            return false;
        }

        m_startup.maxPlayers = count;
        return true;
    }

    public bool SetPort(int port)
    {
        m_startup.port = port;
        return true;
    }

    public bool SetAllowNewPlayers(bool allow)
    {
        m_startup.allowNewPlayers = allow;
        return allow;
    }

    public bool SetAllowPvp(bool allow)
    {
        m_startup.allowPvp = allow;
        return allow;
    }
}

internal static partial class ServerSettings_cpp
{
    internal const string LOCAL_INI_PREFIX = "SrvLocal-";
}
