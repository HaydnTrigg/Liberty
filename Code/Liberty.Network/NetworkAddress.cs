using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Liberty.Network;

public static class NetworkAddress
{
    public static IPAddress Normalize(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    public static string Join(string host, int port) => host.Contains(':') ? $"[{host}]:{port}" : $"{host}:{port}";

    public static bool TrySplit(string text, out string host, out int port)
    {
        host = text.Trim();
        port = 0;
        string portText = "";
        if (host.StartsWith('['))
        {
            int close = host.IndexOf(']');
            if (close == -1 || (close + 1 < host.Length && host[close + 1] != ':'))
            {
                return false;
            }
            portText = close + 1 < host.Length ? host[(close + 2)..] : "";
            host = host[1..close];
        }
        else if (host.IndexOf(':') is var colon and not -1 && colon == host.LastIndexOf(':'))
        {
            portText = host[(colon + 1)..];
            host = host[..colon];
        }
        if (portText.Length != 0 &&
            (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out port) || port is 0 or > ushort.MaxValue))
        {
            return false;
        }
        return host.Length != 0;
    }

    internal static Socket CreateSocket(SocketType type, ProtocolType protocol) => Socket.OSSupportsIPv6
        ? new Socket(AddressFamily.InterNetworkV6, type, protocol) { DualMode = true }
        : new Socket(AddressFamily.InterNetwork, type, protocol);

    internal static IPAddress Any(Socket socket) => socket.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any;

    internal static IPAddress For(Socket socket, IPAddress address) =>
        socket.AddressFamily == AddressFamily.InterNetworkV6 ? address.MapToIPv6() : address;

    internal static IEnumerable<IPAddress> DiscoveryGroups(Socket socket)
    {
        if (socket.AddressFamily != AddressFamily.InterNetworkV6)
        {
            yield break;
        }
        byte[] group = IPAddress.Parse(Protocol.DiscoveryGroup).GetAddressBytes();
        foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus == OperationalStatus.Up && adapter.SupportsMulticast &&
                adapter.Supports(NetworkInterfaceComponent.IPv6) && adapter.GetIPProperties().GetIPv6Properties() is { } properties)
            {
                yield return new IPAddress(group, properties.Index);
            }
        }
    }
}
