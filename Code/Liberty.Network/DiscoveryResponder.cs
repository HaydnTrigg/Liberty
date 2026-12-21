using System;
using System.Net;
using System.Net.Sockets;
using Liberty.Platform;

namespace Liberty.Network;

internal sealed class DiscoveryResponder : IDisposable
{
    private const int ReceiveBufferSize = 1024;

    private readonly HostSession _session;
    private readonly Guid _applicationId;
    private readonly Socket _gamePort;
    private readonly Socket? _sharedPort;

    private DiscoveryResponder(HostSession session, Guid application, Socket gamePort, Socket? sharedPort)
    {
        _session = session;
        _applicationId = application;
        _gamePort = gamePort;
        _sharedPort = sharedPort;
        _ = Discovery.ReceiveAsync(gamePort, ReceiveBufferSize, Queried);
        if (sharedPort != null)
        {
            _ = Discovery.ReceiveAsync(sharedPort, ReceiveBufferSize, Queried);
        }
    }

    public static DiscoveryResponder? Start(HostSession session, Guid application, ushort port)
    {
        Socket gamePort = Discovery.CreateUdpSocket();
        try
        {
            gamePort.ExclusiveAddressUse = true;
            gamePort.Bind(new IPEndPoint(NetworkAddress.Any(gamePort), port));
        }
        catch (SocketException exception)
        {
            gamePort.Dispose();
            Log.Warning($"Cannot answer enumerations on UDP port {port}: {exception.Message}");
            return null;
        }

        Socket? sharedPort = Discovery.CreateUdpSocket();
        try
        {
            sharedPort.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            sharedPort.Bind(new IPEndPoint(NetworkAddress.Any(sharedPort), Protocol.DiscoveryPort));
            foreach (IPAddress group in NetworkAddress.DiscoveryGroups(sharedPort))
            {
                try
                {
                    sharedPort.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.AddMembership, new IPv6MulticastOption(group, group.ScopeId));
                }
                catch (SocketException exception)
                {
                    Log.Warning($"Cannot answer IPv6 enumerations on interface {group.ScopeId}: {exception.Message}");
                }
            }
        }
        catch (SocketException exception)
        {
            sharedPort.Dispose();
            sharedPort = null;
            Log.Warning($"Cannot answer the local network's enumerations on UDP port {Protocol.DiscoveryPort}: {exception.Message}");
        }
        return new DiscoveryResponder(session, application, gamePort, sharedPort);
    }

    public void Dispose()
    {
        _gamePort.Dispose();
        _sharedPort?.Dispose();
    }

    private void Queried(ReadOnlySpan<byte> datagram, EndPoint sender)
    {
        Query query = Discovery.ReadQuery(datagram, _applicationId);
        if (query != Query.None)
        {
            _ = Discovery.SendAsync(_gamePort, Discovery.WriteAnswer(_applicationId, query, new HostAnswer("", _session.Port, 0,
                (uint)_session.Players, _session.MaxPlayers, _session.Password.Length != 0, false, _session.Name, _session.EnumerationResponse)), sender);
        }
    }
}
