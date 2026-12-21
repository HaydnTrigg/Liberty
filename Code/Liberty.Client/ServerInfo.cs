using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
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
    public string FallbackAddress = "";
    public IPAddress IpAddress = IPAddress.None;
    public Guid Guid = Guid.Empty;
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

    public void SetAddress(string address)
    {
        if (address.Length == 0)
        {
            return;
        }
        IPAddress ip = LoginManager.AddressToIP(address);
        if (!IpAddress.Equals(IPAddress.None) && !ip.Equals(IPAddress.None) && ip.AddressFamily != IpAddress.AddressFamily)
        {
            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                FallbackAddress = address;
                return;
            }
            FallbackAddress = Address;
        }
        Address = address;
        IpAddress = ip;
    }

    public string[] Hosts => FallbackAddress.Length != 0 ? [Address, FallbackAddress] : [Address];

    public ServerInfo Clone()
    {
        ServerInfo copy = new ServerInfo();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ServerInfo other)
    {
        Address = other.Address;
        FallbackAddress = other.FallbackAddress;
        IpAddress = other.IpAddress;
        Guid = other.Guid;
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
