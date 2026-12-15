using System.Collections.Generic;

namespace Liberty.Client;

public class ServerInfo
{
    public const uint PingNoAnswer = 0xFFFFFFFF;
    public const uint InvalidId = 0xFFFFFFFF;
    public const uint PingNotAsked = 0xFFFFFFFE;
    private static long s_createdCount;
    public readonly long CreationOrder = global::System.Threading.Interlocked.Increment(ref s_createdCount);
    public string Address = "";
    public uint IpAddress = LoginManager.NoIPv4Address;
    public uint Port = 0;
    public List<uint> Ports = new();
    public bool Valid = false;
    public uint Ping = PingNotAsked;
    public long EnumerationTime = 0;
    public uint EnumerationsSent = 0;
    public bool Enumerating = false;
    public bool Lan = false;
    public string Name = "";
    public string Description = "";
    public string Key = "";
    public uint Players = 0;
    public uint MaxPlayers = 0;
    public uint Version = 0;
    public uint Id = 0;
    public bool RequiresPassword = false;
    public bool AllowNewPlayers = true;
    public bool AllowPvp = true;

    public ServerInfo Clone()
    {
        ServerInfo copy = new ServerInfo();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ServerInfo other)
    {
        Address = other.Address;
        IpAddress = other.IpAddress;
        Port = other.Port;
        Ports.Clear();
        Ports.AddRange(other.Ports);
        Valid = other.Valid;
        Ping = other.Ping;
        EnumerationTime = other.EnumerationTime;
        EnumerationsSent = other.EnumerationsSent;
        Enumerating = other.Enumerating;
        Lan = other.Lan;
        Name = other.Name;
        Description = other.Description;
        Key = other.Key;
        Players = other.Players;
        MaxPlayers = other.MaxPlayers;
        Version = other.Version;
        Id = other.Id;
        RequiresPassword = other.RequiresPassword;
        AllowNewPlayers = other.AllowNewPlayers;
        AllowPvp = other.AllowPvp;
    }
}
