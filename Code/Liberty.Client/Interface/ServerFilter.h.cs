
namespace Liberty.Client;

public abstract partial class IServerFilter
{
    public abstract bool matches(ServerInfo? server);
}

public partial class ServerFilter : IServerFilter, IClone<ServerFilter>
{
    public bool filterPing;
    public bool filterLogin;
    public bool filterVersion;
    public bool filterNewPlayers;
    public bool filterPassword;
    public bool filterLan;
    public uint minPing;
    public uint maxPing;
    public bool hasLogin;
    public uint minVersion;
    public uint maxVersion;
    public bool allowNewPlayers;
    public bool password;
    public bool lan;

    public ServerFilter Clone()
    {
        return (ServerFilter)MemberwiseClone();
    }

    public void CopyFrom(ServerFilter other)
    {
        filterPing = other.filterPing;
        filterLogin = other.filterLogin;
        filterVersion = other.filterVersion;
        filterNewPlayers = other.filterNewPlayers;
        filterPassword = other.filterPassword;
        filterLan = other.filterLan;
        minPing = other.minPing;
        maxPing = other.maxPing;
        hasLogin = other.hasLogin;
        minVersion = other.minVersion;
        maxVersion = other.maxVersion;
        allowNewPlayers = other.allowNewPlayers;
        password = other.password;
        lan = other.lan;
    }
}
