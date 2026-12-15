using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Liberty.Platform;

namespace Liberty.Network;

internal sealed class DiscoveryResponder : IDisposable
{
    private const int ReceiveBufferSize = 1024;

    private readonly HostSession _session;
    private readonly byte[] _applicationId;
    private readonly Socket _gamePort;
    private readonly Socket? _sharedPort;

    private DiscoveryResponder(HostSession session, byte[] application, Socket gamePort, Socket? sharedPort)
    {
        _session = session;
        _applicationId = application;
        _gamePort = gamePort;
        _sharedPort = sharedPort;
        _ = ReceiveLoopAsync(gamePort);
        if (sharedPort != null)
        {
            _ = ReceiveLoopAsync(sharedPort);
        }
    }

    public static DiscoveryResponder? Start(HostSession session, byte[] application, ushort port)
    {
        Socket gamePort = Discovery.CreateUdpSocket();
        try
        {
            gamePort.ExclusiveAddressUse = true;
            gamePort.Bind(new IPEndPoint(IPAddress.Any, port));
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
            sharedPort.Bind(new IPEndPoint(IPAddress.Any, Discovery.DiscoveryPort));
        }
        catch (SocketException exception)
        {
            sharedPort.Dispose();
            sharedPort = null;
            Log.Warning($"Cannot answer the local network's enumerations on UDP port {Discovery.DiscoveryPort}: {exception.Message}");
        }
        return new DiscoveryResponder(session, application, gamePort, sharedPort);
    }

    public void Dispose()
    {
        _gamePort.Dispose();
        _sharedPort?.Dispose();
    }

    private async Task ReceiveLoopAsync(Socket socket)
    {
        byte[] buffer = new byte[ReceiveBufferSize];
        EndPoint anywhere = new IPEndPoint(IPAddress.Any, 0);
        while (true)
        {
            SocketReceiveFromResult received;
            try
            {
                received = await socket.ReceiveFromAsync(buffer, SocketFlags.None, anywhere).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException exception) when (exception.SocketErrorCode != SocketError.OperationAborted &&
                exception.SocketErrorCode != SocketError.NotSocket)
            {
                continue;
            }
            catch (SocketException)
            {
                return;
            }

            if (!Discovery.TryReadQuery(buffer.AsSpan(0, received.ReceivedBytes), _applicationId, out uint nonce, out uint sent))
            {
                continue;
            }
            byte[] answer = Discovery.Answer(_applicationId, nonce, sent, _session.Port, _session.Password.Length != 0,
                _session.Players, _session.MaxPlayers, _session.Name, _session.EnumerationResponse);
            try
            {
                await _gamePort.SendToAsync(answer, SocketFlags.None, received.RemoteEndPoint).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
            {
            }
        }
    }
}
