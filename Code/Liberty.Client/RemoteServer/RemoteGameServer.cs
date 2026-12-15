using System.Collections.Generic;

namespace Liberty.Client.RemoteServer;

public class RemoteGameServer : RemoteServerStub
{
    private global::Liberty.Client.Network.SessionClient? _connection;
    private IClient? _client;

    internal const string AddressPrefix = "tcpip, ";
    internal const uint MaxPacketSize = 0x2800;

    public override bool Startup(ServerStartupInfo info)
    {
        _client = info.Client;
        if (_client == null)
        {
            return false;
        }

        bool started = _client.Startup((uint)info.MaxPlayers, (uint)info.Port);
        _connection?.Delete();
        _connection = new RemoteConnection();
        if (started)
        {
            Factory = PacketFactory.GetOrCreate(ref RemoteServerModule.Current._packetFactory);
            PacketFactory.RegisterClientPackets(Factory);
            PacketFactory.RegisterCommonPackets(Factory);
            PacketFactory.RegisterServerPackets(Factory);
        }
        return started;
    }

    public override void Shutdown()
    {
        if (_client != null)
        {
            _client.Shutdown();
            _client = null;
        }

        if (_connection != null)
        {
            _connection.Delete();
        }
        _connection = null;

        if (Factory != null)
        {
            Factory.Release(ref RemoteServerModule.Current._packetFactory);
            Factory = null;
        }
    }

    public override void Update()
    {
        RunPermission.GiveServer();
        if (_connection != null)
        {
            _connection.DispatchMessages();
        }
        RunPermission.WaitForClient();
    }

    public override void ElapseTime(float seconds)
    {
    }

    public override void Connect(string address, string? password)
    {
        if (_connection == null)
        {
            return;
        }

        global::System.Guid guid = global::Liberty.Network.NetworkApplication.ApplicationId;
        _connection.SetGuid(guid);

        string text = address;
        int colon = text.LastIndexOf(':');
        if (colon == -1)
        {
            return;
        }
        int hostStart = colon < AddressPrefix.Length ? colon : AddressPrefix.Length;
        string hostText = text.Substring(hostStart, colon - hostStart);
        string host = hostText;

        List<ushort> ports = new();
        for (int end = text.Length; end > colon;)
        {
            int comma = text.LastIndexOf(',', end - 1);
            int first = comma == -1 || comma < colon ? colon + 1 : comma + 1;
            ports.Add((ushort)LeadingNumber.Integer(text.Substring(first)));
            end = first - 1;
        }

        _connection.Connect(host, ports.ToArray(), password);
    }

    public override void Disconnect(ClientId client)
    {
        Disconnected();
    }

    public void Disconnected()
    {
        if (_client != null)
        {
            _client.DropClient(ClientId.None);
        }
    }

    public override void PushToServer(Packet packet)
    {
        byte[] buffer = new byte[MaxPacketSize];
        uint written = 0;
        if (_connection != null && packet.Serialize(buffer, (uint)buffer.Length, ref written) == PacketResult.Ok)
        {
            _connection.Send(new global::System.ReadOnlySpan<byte>(buffer, 0, (int)written));
        }
    }

    public void Receive(byte[] message, uint size)
    {
        int position = 0;
        uint left = size;
        while (left >= 2)
        {
            ushort header = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(message, position));
            position += 2;
            left -= 2;

            Packet? packet = Factory?.CreatePacket((PacketDirection)(header >> 8), (uint)(header & 0xFF));
            if (packet == null)
            {
                continue;
            }

            uint read = 0;
            if (packet.Deserialize(global::System.MemoryExtensions.AsMemory(message, position), left, ref read) != PacketResult.Ok)
            {
                continue;
            }
            position += (int)read;
            left -= read;
            HandlePacket(packet);
        }
    }
}
