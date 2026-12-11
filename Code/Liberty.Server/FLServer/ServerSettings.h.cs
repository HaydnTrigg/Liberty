
namespace Liberty.Server;

public partial class ServerSettings
{
    public void SetMultipleCharacters(bool allow)
    {
        m_startup.multipleCharacters = allow;
    }

    public bool GetAllowNewPlayers()
    {
        return m_startup.allowNewPlayers;
    }

    public bool GetAllowPvp()
    {
        return m_startup.allowPvp;
    }

    public string m_iniName = "";
    public string m_bandwidthLog = "";
    public string m_iniPath = "";
    public string m_localIniPath = "";
    public string m_serverName = "";
    public string m_description = "";
    public string m_password = "";
    public global::System.Collections.Generic.List<int> m_logKinds = new();
    public int m_logLevel;
    public SStartupInfo m_startup = new();
}
