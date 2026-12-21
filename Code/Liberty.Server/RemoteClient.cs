using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Liberty.Network;
using Liberty.Platform;
using static System.FormattableString;

namespace Liberty.Server;

public sealed class RemoteClient : ClientStub
{
    private const int SendBufferSize = 10240;

    private const int LargeSendBufferSize = 102400;

    private readonly ServerConfig _config;

    private readonly HostSession _session;

    private readonly Dictionary<ClientId, Connection> _connections = [];

    private readonly byte[] _sendBuffer = new byte[SendBufferSize];

    private uint _nextSlot;

    private ListedServer _listing = new(Guid.Empty, "", "", 0, "", "", 0, 0, false, false, false, 0, 0, "");

    public RemoteClient(ServerConfig config)
    {
        _config = config;
        _session = new HostSession(NetworkApplication.ApplicationId, Accept);
    }

    public IReadOnlyDictionary<ClientId, Connection> Connections => _connections;

    public ListedServer Listing => _listing with { Players = _session.Players };

    public override bool Startup(uint maxPlayers, uint port)
    {
        _session.Name = _config.Name;
        _session.Password = _config.Password;
        _session.MaxPlayers = maxPlayers;
        Factory = new PacketFactory();

        if (!_session.Host((ushort)port))
        {
            Log.Write(LogSeverity.Trace1, "RemoteClient.Startup: could not host the session");
            Log.Write(LogSeverity.Trace1, "RemoteClient.Startup: Could not initialize server sockets.");
            return false;
        }

        PacketFactory.RegisterCommonPackets(Factory);
        PacketFactory.RegisterServerPackets(Factory);
        PacketFactory.RegisterClientPackets(Factory);
        Announce();
        return true;
    }

    public override void Shutdown()
    {
        Log.Write(LogSeverity.Trace1, "RemoteClient.Shutdown: shut down the transmit layer");
        Factory = null;
        _session.Dispose();
    }

    public override void DispatchMessages() => _session.Poll();

    public override void SendPacket(ClientId client, Packet? packet)
    {
        if (!_connections.TryGetValue(client, out Connection? connection))
        {
            return;
        }
        if (packet == null)
        {
            connection.Disconnect();
            return;
        }

        Array.Clear(_sendBuffer);
        uint size = 0;
        if (packet.Serialize(_sendBuffer, SendBufferSize, ref size) == PacketResult.Ok)
        {
            connection.Send(_sendBuffer[..(int)size]);
            return;
        }

        byte[] large = new byte[LargeSendBufferSize];
        if (packet.Serialize(large, LargeSendBufferSize, ref size) == PacketResult.Ok)
        {
            connection.Send(large[..(int)size]);
        }
    }

    public override void DropClient(ClientId client)
    {
        if (_connections.TryGetValue(client, out Connection? connection))
        {
            connection.Disconnect();
        }
        GameServer.Disconnect(client);
        _connections.Remove(client);
    }

    public override double GetLinkSaturation(ClientId client) =>
        _connections.TryGetValue(client, out Connection? connection) ? connection.LinkSaturation : 0.0;

    private IConnectionHandler Accept(Connection connection)
    {
        ClientId client = ClientId.None;
        for (uint tried = 0; tried < _session.MaxPlayers && client == ClientId.None; tried++)
        {
            ClientId next = ClientId.FromSlot((_nextSlot + tried) % _session.MaxPlayers);
            if (!_connections.ContainsKey(next))
            {
                client = next;
            }
        }
        if (client == ClientId.None)
        {
            connection.Disconnect();
            return IConnectionHandler.None;
        }

        _nextSlot = client.Slot + 1;
        _connections[client] = connection;
        if (PacketFactory.NewPacket<ServerConnectResponsePacket>(Factory, PacketType.ConnectResponse) is ServerConnectResponsePacket packet)
        {
            packet.Value = client.Value;
            SendPacket(client, packet);
        }
        GameServer.OnConnect(client);
        return new Handler(this, connection, client);
    }

    private bool Holds(ClientId client, Connection connection) => _connections.TryGetValue(client, out Connection? current) && current == connection;

    private void Disconnected(Connection connection, ClientId client)
    {
        if (Holds(client, connection))
        {
            DropClient(client);
        }
    }

    private void Receive(Connection connection, ClientId client, Memory<byte> data)
    {
        for (int offset = 0; offset < data.Length && Holds(client, connection);)
        {
            if (data.Length - offset < sizeof(ushort))
            {
                connection.Disconnect();
                return;
            }

            ushort type = BinaryPrimitives.ReadUInt16LittleEndian(data.Span[offset..]);
            offset += sizeof(ushort);

            uint read = 0;
            Packet? packet = Factory?.CreatePacket((PacketDirection)(type >> 8), (uint)(type & 0xFF));
            if (packet == null || packet.Deserialize(data[offset..], (uint)(data.Length - offset), ref read) != PacketResult.Ok)
            {
                connection.Disconnect();
                return;
            }

            HandlePacket(client, packet);
            offset += (int)read;
        }
    }

    private void Announce()
    {
        byte[] head = System.Text.Encoding.Latin1.GetBytes(Invariant(
            $"{(_config.AllowPvp ? 1 : 0)}:{(_config.AllowNewPlayers ? 1 : 0)}:{ServerVersion.Packed}:{(int)GameServer.GetServerId()}:{GameServer.GetServerSignature()}:"));
        int length = Math.Min(head.Length, Protocol.MaxEnumerationResponse - sizeof(char));
        int characters = Math.Min(_config.Description.Length, (Protocol.MaxEnumerationResponse - length) / sizeof(char) - 1);
        _session.EnumerationResponse = [.. head.AsSpan(0, length), .. Text.ToUtf16(_config.Description[..characters] + "\0")];
        _listing = new ListedServer(Guid.Empty, "", "", _session.Port, _config.Name, _config.Description, 0, (int)_session.MaxPlayers,
            _config.Password.Length != 0, _config.AllowPvp, _config.AllowNewPlayers, (uint)ServerVersion.Packed, GameServer.GetServerId(),
            GameServer.GetServerSignature() ?? "");
    }

    private sealed class Handler(RemoteClient owner, Connection connection, ClientId client) : IConnectionHandler
    {
        public void Received(Memory<byte> message) => owner.Receive(connection, client, message);

        public void Disconnected() => owner.Disconnected(connection, client);
    }
}
