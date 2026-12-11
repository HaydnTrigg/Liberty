using System.Collections.Generic;

namespace Liberty.Client.RemoteServer;
using Liberty.Game.Network.Client;
using static Liberty.Client.RemoteServer.RemoteServer_cpp;

public partial class IServerImpl : global::Liberty.Game.Network.Client.IServerImpl
{
}

public partial class CRemoteServer : IServerImpl
{
    private global::Liberty.Client.DPClient? connection;
    private IClient? client;
}

public sealed partial class RemoteServerModule
{
    internal CDAPacketFactory? packetFactory;
}

public partial class CRemoteConnection : global::Liberty.Client.DPClient
{
}

public partial class CRemoteConnection
{
    public override void OnReceive(byte[]? data, uint size)
    {
        if (data != null)
        {
            RemoteServerModule.Current.Server.Receive(data, size);
        }
    }

    public override void OnConnect(int result)
    {
        if (result != 0)
        {
            RemoteServerModule.Current.handleConnectError(result);
        }
    }

    public override void OnDisconnect()
    {
        RemoteServerModule.Current.Server.Disconnected();
    }
}

public partial class CRemoteServer
{
    public override bool Startup(SStartupInfo info)
    {
        client = info.client;
        if (client == null)
        {
            return false;
        }

        bool started = client.Startup((uint)info.maxPlayers, (uint)info.port);
        connection?.Delete();
        connection = new CRemoteConnection();
        if (started)
        {
            factory = GetPacketFactory(ref RemoteServerModule.Current.packetFactory);
            RegisterClientPackets(factory);
            RegisterCommonPackets(factory);
            RegisterServerPackets(factory);
        }
        return started;
    }

    public override void Shutdown()
    {
        if (client != null)
        {
            client.Shutdown();
            client = null;
        }

        if (connection != null)
        {
            connection.Delete();
        }
        connection = null;

        if (factory != null)
        {
            factory.Release(ref RemoteServerModule.Current.packetFactory);
            factory = null;
        }
    }

    public override void Update()
    {
        GiveServerRunPermission();
        if (connection != null)
        {
            connection.DispatchMsgs();
        }
        WaitForClientRunPermission();
    }

    public override void ElapseTime(float seconds)
    {
    }

    public override void Connect(string? address, string? password)
    {
        if (connection == null)
        {
            return;
        }

        global::System.Guid guid = global::Liberty.Network.NetworkApplication.Guid;
        connection.SetGUID(guid);

        string text = address!;
        int colon = text.LastIndexOf(':');
        if (colon == -1)
        {
            return;
        }
        int hostStart = colon < ADDRESS_PREFIX.Length ? colon : ADDRESS_PREFIX.Length;
        string hostText = text.Substring(hostStart, colon - hostStart);
        string host = hostText;

        List<ushort> ports = new();
        for (int next = text.Length; next > colon;)
        {
            int comma = text.LastIndexOf(',', next - 1);
            int first = comma == -1 || comma < colon ? colon + 1 : comma + 1;
            ports.Add((ushort)LeadingNumber.Integer(text.Substring(first)));
            next = first - 1;
        }

        connection.Connect(host, ports.ToArray(), password);
    }

    public override void DisConnect(uint client)
    {
        Disconnected();
    }

    public void Disconnected()
    {
        if (client != null)
        {
            client.CDPClientProxy__Disconnect(0);
        }
    }

    public override void PushToServer(CDAPacket? packet)
    {
        byte[] buffer = new byte[MAX_PACKET_SIZE];
        uint written = 0;
        if (connection != null && packet!.Serialize(buffer, (uint)buffer.Length, ref written) == PACKET_OK)
        {
            connection.Send(new global::System.ReadOnlySpan<byte>(buffer, 0, (int)written));
        }
    }

    public void Receive(byte[] data, uint size)
    {
        int pos = 0;
        uint left = size;
        while (left >= 2)
        {
            ushort header = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(data, pos));
            pos += 2;
            left -= 2;

            CDAPacket? packet = factory?.CreatePacket((uint)(header >> 8), (uint)(header & 0xFF));
            if (packet == null)
            {
                continue;
            }

            uint read = 0;
            if (packet!.UnSerialize(global::System.MemoryExtensions.AsMemory(data, pos), left, ref read) != PACKET_OK)
            {
                continue;
            }
            pos += (int)read;
            left -= read;
            HandlePacket(packet);
        }
    }
}

public partial class IServerImpl
{
    public override bool Startup(SStartupInfo info)
    {
        return false;
    }

    public override void Shutdown()
    {
    }

    public override void Update()
    {
    }

    public override void ElapseTime(float seconds)
    {
    }

    public override void Connect(string? address, string? password)
    {
    }

    public override void DisConnect(uint client)
    {
    }

    public override void OnConnect(uint client)
    {
    }

    public override void PushToServer(CDAPacket? packet)
    {
    }
}

public sealed partial class RemoteServerModule
{
    internal readonly CRemoteServer Server = new();
}

internal static partial class RemoteServer_cpp
{
    internal const string ADDRESS_PREFIX = "tcpip, ";
    internal const uint MAX_PACKET_SIZE = 0x2800;
}
