
namespace Liberty.Client;

public abstract partial class IServerFilter
{
    public abstract bool matches(ServerInfo? server);
}

public partial class ServerFilter : IServerFilter
{
    public bool filterPing;
    public bool filterLogin;
    public bool filterVersion;
    public bool filterPassword;
    public bool filterLan;
    public uint maxPing;

    public void CopyFrom(ServerFilter other)
    {
        filterPing = other.filterPing;
        filterLogin = other.filterLogin;
        filterVersion = other.filterVersion;
        filterPassword = other.filterPassword;
        filterLan = other.filterLan;
        maxPing = other.maxPing;
    }
}
