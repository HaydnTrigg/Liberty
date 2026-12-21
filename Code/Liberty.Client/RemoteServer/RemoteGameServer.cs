using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Liberty.Files.Ini;
using Liberty.Network;

namespace Liberty.Client.RemoteServer;

public class RemoteGameServer : ServerStub, IClientHandler
{
    private readonly ClientSession _session = new(NetworkApplication.ApplicationId);
    private IClient? _client;

    internal const string AddressPrefix = "tcpip, ";
    internal const char HostSeparator = '|';
    internal const uint MaxPacketSize = 0x2800;

    public static ushort SourcePort { get; set; }

    public uint PingDelay => _session.PingDelay;

    public override bool Startup(ServerStartupInfo info)
    {
        _client = info.Client;
        if (_client == null)
        {
            return false;
        }

        bool started = _client.Startup((uint)info.MaxPlayers, (uint)info.Port);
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

        _session.Dispose();

        if (Factory != null)
        {
            Factory.Release(ref RemoteServerModule.Current._packetFactory);
            Factory = null;
        }
    }

    public override void Update()
    {
        RunPermission.GiveServer();
        _session.Poll(this);
        RunPermission.WaitForClient();
    }

    public override void ElapseTime(float seconds)
    {
    }

    public override void Connect(string address, string? password)
    {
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
            ports.Add((ushort)Numbers.ParseClampedInt(text.AsSpan(first)));
            end = first - 1;
        }

        _session.Connect(host.Split(HostSeparator), ports.ToArray(), password ?? "", SourcePort);
    }

    public override void Disconnect(ClientId client) => Disconnected();

    public override void OnConnect(ClientId client)
    {
    }

    public void Connected(ConnectResult result)
    {
        if (result != ConnectResult.Ok)
        {
            RemoteServerModule.Current._handleConnectError(result);
        }
    }

    public void Disconnected() => _client?.DropClient(ClientId.None);

    public override void PushToServer(Packet packet)
    {
        byte[] buffer = new byte[MaxPacketSize];
        uint written = 0;
        if (packet.Serialize(buffer, (uint)buffer.Length, ref written) == PacketResult.Ok)
        {
            _session.Send(buffer[..(int)written]);
        }
    }

    public void Received(Memory<byte> message)
    {
        int position = 0;
        uint left = (uint)message.Length;
        while (left >= 2)
        {
            ushort header = BinaryPrimitives.ReadUInt16LittleEndian(message.Span[position..]);
            position += 2;
            left -= 2;

            if (Factory?.CreatePacket((PacketDirection)(header >> 8), (uint)(header & 0xFF)) is not { } packet)
            {
                continue;
            }

            uint read = 0;
            if (packet.Deserialize(message[position..], left, ref read) != PacketResult.Ok)
            {
                continue;
            }
            position += (int)read;
            left -= read;
            HandlePacket(packet);
        }
    }
}
