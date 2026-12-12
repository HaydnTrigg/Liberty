using System;
using System.Collections.Generic;
using Liberty.Network;

namespace Liberty.Server;

public class SessionHost : IDisposable
{
    public static byte[] ApplicationId => NetworkApplication.ApplicationId.ToByteArray();

    private readonly HostSession _session = new(ApplicationId);
    private readonly Dictionary<uint, ClientConnection> _connections = [];
    private bool _hosting;

    public SessionHost()
    {
        SetSessionName("DPServer Generic");
        SetMaxPlayers(16);
    }

    public virtual ClientConnection CreateClientConnection() => new();

    public void DispatchMessages()
    {
        while (_hosting && _session.Poll() is NetworkEvent networkEvent)
        {
            if (networkEvent.Type == NetworkEventType.Connected)
            {
                ClientConnection proxy = CreateClientConnection();
                proxy.Server = this;
                proxy.Connection = networkEvent.Connection;
                _connections[networkEvent.Connection] = proxy;
                proxy.OnConnect();
                continue;
            }

            if (!_connections.TryGetValue(networkEvent.Connection, out ClientConnection? found))
            {
                continue;
            }

            if (networkEvent.Type == NetworkEventType.Receive)
            {
                found.OnReceive(networkEvent.Data, (uint)(networkEvent.Data?.Length ?? 0));
            }
            else if (networkEvent.Type == NetworkEventType.Disconnected)
            {
                found.OnDisconnect();
                _connections.Remove(networkEvent.Connection);
                found.Delete();
            }
        }
    }

    public void SetSessionName(string? name) => _session.Name = name ?? "";

    public void SetMaxPlayers(int maxPlayers) => _session.MaxPlayers = (uint)maxPlayers;

    public void SetPassword(string? password) => _session.Password = password ?? "";

    public void SetEnumerationResponse(ReadOnlySpan<byte> data) => _session.SetEnumerationResponse(data.ToArray());

    public bool BeginHosting(uint port)
    {
        _hosting = _session.Host((ushort)port);
        return _hosting;
    }

    public bool SendTo(ClientConnection proxy, ReadOnlySpan<byte> data) => _session.Send(proxy.Connection, data.ToArray());

    public void DisconnectClient(ClientConnection proxy) => _session.Disconnect(proxy.Connection);

    public bool GetConnectionStatistics(ClientConnection proxy, out ConnectionStatistics statistics) => _session.TryGetStatistics(proxy.Connection, out statistics);

    public double GetLinkSaturation(ClientConnection proxy) => _session.LinkSaturation(proxy.Connection);

    public void Dispose()
    {
        _session.Dispose();
    }
}
