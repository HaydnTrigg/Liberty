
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

    public string m_iniName { get; set => field = Text.Fit(value, 259); } = "";
    public string m_bandwidthLog { get; set => field = Text.Fit(value, 259); } = "";
    public string m_dir { get; set => field = Text.Fit(value, 255); } = "";
    public string m_drive { get; set => field = Text.Fit(value, 2); } = "";
    public string m_iniPath { get; set => field = Text.Fit(value, 259); } = "";
    public string m_localIniPath { get; set => field = Text.Fit(value, 259); } = "";
    public string m_serverName = "";
    public string m_description = "";
    public string m_password = "";
    public StdVector<int> m_logKinds = new();
    public int m_logLevel;
    public SStartupInfo m_startup = new();
}
