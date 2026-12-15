namespace Liberty.Server;

public sealed class RemoteClient : ClientStub
{
    public RemoteSessionHost? Server = null;

    public ClientConnection?[] Clients = new ClientConnection?[MaxClients];

    public int ClientCount = 0;

    public const uint MaxClients = 128;

    public const uint SendBufferSize = 10240;

    public const uint LargeSendBufferSize = 102400;

    public static RemoteClient Instance = new();

    public static void SetServerLogFunction(GameLog.Handler? log)
    {
        if (log != null)
        {
            s_serverLog = log;
        }
    }

    public static int GetClientCount()
    {
        return Instance.ClientCount;
    }

    public static void SetSessionName(string name)
    {
        if (Instance.Server != null)
        {
            Instance.Server.SetSessionName(name);
        }
    }

    public static void SetPassword(string password)
    {
        if (Instance.Server != null)
        {
            Instance.Server.SetPassword(password);
        }
    }

    public static void SetEnumerationResponse(bool allowPvp, bool allowNewPlayers, int version, string description, uint serverId, string? serverSignature)
    {
        if (Instance.Server == null)
        {
            return;
        }

        byte[] buffer = new byte[MaxEnumerationResponse];
        byte[] text = global::System.Text.Encoding.Latin1.GetBytes(global::System.FormattableString.Invariant($"{(allowPvp ? 1 : 0)}:{(allowNewPlayers ? 1 : 0)}:{version}:{(int)serverId}:{serverSignature}:"));
        int written = text.Length;
        int length = global::System.Math.Min(written > 0 ? written : 0, MaxEnumerationResponse - sizeof(ushort));
        int room = (MaxEnumerationResponse - length) / sizeof(ushort) - 1;
        int characters = global::System.Math.Min(description.Length, room);
        const ushort Terminator = 0;

        global::System.MemoryExtensions.AsSpan(text, 0, global::System.Math.Min(text.Length, MaxEnumerationResponse - 1)).CopyTo(buffer);
        global::System.MemoryExtensions.CopyTo(global::Liberty.Game.Text.ToUtf16(description.Substring(0, characters)), global::System.MemoryExtensions.AsSpan(buffer, length));
        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(buffer, length + characters * sizeof(ushort)), Terminator);

        Instance.Server.SetEnumerationResponse(global::System.MemoryExtensions.AsSpan(buffer, 0, length + (characters + 1) * sizeof(ushort)));
    }

    internal const int MaxEnumerationResponse = global::Liberty.Network.HostSession.MaxEnumerationResponse;

    internal static void DefaultServerLog(global::Liberty.Platform.LogSeverity severity, string message)
    {
        string text = message.EndsWith('\n') ? message : message + "\n";
        global::System.Diagnostics.Debug.Write(text);
    }

    internal static GameLog.Handler s_serverLog = DefaultServerLog;

    internal static PacketFactory? s_packetFactory;

    public ClientConnection? GetClient(ClientId client)
    {
        if (client != ClientId.None && client.Slot < MaxClients)
        {
            return Clients[client.Slot];
        }

        return null;
    }

    public ClientId AddClient(ClientConnection proxy)
    {
        for (uint slot = 0; slot < MaxClients; slot++)
        {
            if (Clients[slot] == null)
            {
                Clients[slot] = proxy;
                return ClientId.FromSlot(slot);
            }
        }

        return ClientId.None;
    }

    public void RemoveClient(ClientId client)
    {
        if (client != ClientId.None && client.Slot < MaxClients)
        {
            Clients[client.Slot] = null;
        }
    }

    public void DisconnectClient(ClientId client)
    {
        if (GetClient(client) is ClientConnection proxy)
        {
            proxy.Disconnect();
        }
    }

    public void OnConnect(ClientId client)
    {
        ClientCount++;

        if (PacketFactory.NewPacket<ServerConnectResponsePacket>(Factory, PacketType.ConnectResponse) is ServerConnectResponsePacket packet)
        {
            packet.Value = client.Value;
            SendPacket(client, packet);
        }

        GameServer.OnConnect(client);
    }

    public void GetClientStatistics(global::Liberty.Network.ConnectionStatistics[] statistics, ref int count)
    {
        int written = 0;

        foreach (ClientConnection? proxy in Clients)
        {
            if (written >= statistics.Length)
            {
                break;
            }
            if (proxy != null && proxy.GetConnectionStatistics(out global::Liberty.Network.ConnectionStatistics connectionStatistics))
            {
                statistics[written] = connectionStatistics;
                written++;
            }
        }

        count = written;
    }

    [global::System.ThreadStatic]
    private static byte[]? s_sendBuffer;

    public override void SendPacket(ClientId client, Packet? packet)
    {
        if (GetClient(client) is ClientConnection proxy)
        {
            if (packet == null)
            {
                proxy.Disconnect();
                return;
            }

            byte[] buffer = s_sendBuffer ??= new byte[SendBufferSize];
            global::System.Array.Clear(buffer);
            uint size = 0;

            if (packet.Serialize(buffer, (uint)buffer.Length, ref size) == PacketResult.Ok)
            {
                proxy.Send(global::System.MemoryExtensions.AsSpan(buffer, 0, (int)size));
            }
            else
            {
                byte[] large = new byte[LargeSendBufferSize];

                if (packet.Serialize(large, LargeSendBufferSize, ref size) == PacketResult.Ok)
                {
                    proxy.Send(global::System.MemoryExtensions.AsSpan(large, 0, (int)size));
                }
            }
        }
    }

    public override bool Startup(uint maxPlayers, uint port)
    {
        ClientCount = 0;

        Server = new RemoteSessionHost();
        bool hosting = Server.BeginHosting(port);
        Server.SetSessionName("Freelancer Default Session Name");
        Server.SetPassword("");
        Server.SetMaxPlayers((int)maxPlayers);

        Factory = PacketFactory.GetOrCreate(ref s_packetFactory);

        if (!hosting)
        {
            s_serverLog(global::Liberty.Platform.LogSeverity.Trace1, "RemoteClient.Startup: could not host the session");
            s_serverLog(global::Liberty.Platform.LogSeverity.Trace1, "RemoteClient.Startup: Could not initialize server sockets.");
            return false;
        }

        PacketFactory.RegisterCommonPackets(Factory);
        PacketFactory.RegisterServerPackets(Factory);
        PacketFactory.RegisterClientPackets(Factory);
        return true;
    }

    public override void Shutdown()
    {
        s_serverLog(global::Liberty.Platform.LogSeverity.Trace1, "RemoteClient.Shutdown: shut down the transmit layer");

        if (Factory != null)
        {
            Factory.Release(ref s_packetFactory);
            Factory = null;
        }

        Server?.Dispose();
        Server = null;
    }

    public override void DispatchMessages()
    {
        Server?.DispatchMessages();
    }

    public override void DropClient(ClientId client)
    {
        ClientCount--;

        DisconnectClient(client);
        GameServer.Disconnect(client);
        RemoveClient(client);
    }

    public override double GetLinkSaturation(ClientId client)
    {
        ClientConnection? proxy = GetClient(client);
        return proxy != null ? proxy.GetLinkSaturation() : 0.0;
    }
}
