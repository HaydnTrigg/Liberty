using System.Collections.Generic;
using System.Threading;

namespace Liberty.Client;

public class ServerInfo
{
    public const uint PingNoAnswer = 0xFFFFFFFF;
    public const uint InvalidId = 0xFFFFFFFF;
    public const uint PingNotAsked = 0xFFFFFFFE;
    private static long s_createdCount;
    public readonly long CreationOrder = Interlocked.Increment(ref s_createdCount);
    public string Address = "";
    public uint IpAddress = LoginManager.NoIPv4Address;
    public uint Port;
    public readonly List<uint> Ports = new();
    public bool Valid;
    public uint Ping = PingNotAsked;
    public long EnumerationTime;
    public uint EnumerationsSent;
    public bool Enumerating;
    public bool Lan;
    public string Name = "";
    public string Description = "";
    public string Key = "";
    public uint Players;
    public uint MaxPlayers;
    public uint Version;
    public uint Id;
    public bool RequiresPassword;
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
