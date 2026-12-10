using System;
using System.Collections.Generic;
using Liberty.Network;

namespace Liberty.Server;

public class DPServer : IDisposable
{
    public static byte[] ApplicationId => DALib.ApplicationGuid.ToByteArray();

    private readonly HostSession session = new(ApplicationId);
    private readonly Dictionary<uint, DPClientProxy> connections = [];
    private bool hosting;

    public DPServer()
    {
        SetSessionName("DPServer Generic");
        SetMaxPlayers(16);
    }

    public virtual DPClientProxy CreateClientProxy() => new();

    public void DispatchMsgs()
    {
        while (hosting && session.Poll() is NetworkEvent networkEvent)
        {
            if (networkEvent.Type == NetworkEventType.Connected)
            {
                DPClientProxy proxy = CreateClientProxy();
                proxy.Server = this;
                proxy.Connection = networkEvent.Connection;
                connections[networkEvent.Connection] = proxy;
                proxy.OnConnect((int)ConnectResult.Ok);
                continue;
            }

            if (!connections.TryGetValue(networkEvent.Connection, out DPClientProxy? found))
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
                connections.Remove(networkEvent.Connection);
                found.Delete();
            }
        }
    }

    public void SetSessionName(string? name) => session.Name = name ?? "";

    public void SetMaxPlayers(int maxPlayers) => session.MaxPlayers = (uint)maxPlayers;

    public void SetPassword(string? password) => session.Password = password ?? "";

    public bool SetEnumResponse(ReadOnlySpan<byte> data) => session.SetEnumResponse(data.ToArray());

    public bool BeginHosting(uint port)
    {
        hosting = session.Host((ushort)port);
        return hosting;
    }

    public bool SendTo(DPClientProxy proxy, ReadOnlySpan<byte> data) => session.Send(proxy.Connection, data.ToArray());

    public void DisconnectClient(DPClientProxy proxy) => session.Disconnect(proxy.Connection);

    public bool GetConnectionStats(DPClientProxy proxy, out ConnectionStats stats) => session.TryGetStats(proxy.Connection, out stats);

    public double GetLinkSaturation(DPClientProxy proxy) => session.LinkSaturation(proxy.Connection);

    public void Dispose()
    {
        session.Dispose();
    }
}
