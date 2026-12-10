
namespace Liberty.Server;
using static Liberty.Server.RemoteClient_cpp;
using static Liberty.Game.Network.DAPacket_h;

public partial class CRemoteClientProxy : DPClientProxy
{
    public uint id = 0;
}

public partial class CRemoteServer : DPServer
{
}

public sealed partial class RemoteClientImpl : IClientImpl
{
    public CRemoteServer? server = null;
    public DPClientProxy?[] clients = new DPClientProxy?[MAX_CLIENTS];
    public int numClients = 0;
}

public partial class CRemoteClientProxy
{
    protected override void Destruct()
    {
        if (Globals.Client.GetClient(id) == this)
        {
            Globals.Client.RemoveClient(id);
        }
        base.Destruct();
    }

    public override void OnReceive(byte[]? data, uint size)
    {
        if (data == null)
        {
            return;
        }

        int offset = 0;
        int left = (int)size;

        while (left > 0)
        {
            if (left < 2)
            {
                Disconnect();
                return;
            }

            ushort header = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(data, offset));
            offset += sizeof(ushort);
            left -= sizeof(ushort);

            CDAPacket? packet = null;
            uint read = 0;

            Globals.Client.factory!.CreatePacket((uint)(header >> 8), (uint)(header & 0xFF), ref packet);

            if (packet == null || packet.UnSerialize(global::System.MemoryExtensions.AsMemory(data, offset), (uint)left, ref read) != PACKET_OK)
            {
                if (packet != null)
                {
                    packet.Release();
                }
                Disconnect();
                return;
            }

            Globals.Client.HandlePacket(id, packet);
            offset += (int)read;
            left -= (int)read;
        }
    }

    public override void OnConnect(int arg0)
    {
        if (id == 0)
        {
            id = Globals.Client.AddClient(this);
        }

        Globals.Client.OnConnect(id);
    }

    public override void OnDisconnect()
    {
        if (Globals.Client.GetClient(id) == this)
        {
            Globals.Client.CDPClientProxy__Disconnect(id);
        }
    }
}

public partial class CRemoteServer
{
    public override DPClientProxy CreateClientProxy()
    {
        return new CRemoteClientProxy();
    }
}

public partial class RemoteClientImpl
{
    public DPClientProxy? GetClient(uint client)
    {
        if (client > 0 && client <= MAX_CLIENTS)
        {
            return clients[client - 1];
        }

        return null;
    }

    public uint AddClient(DPClientProxy? proxy)
    {
        for (uint i = 0; i < MAX_CLIENTS; i++)
        {
            if (clients[i] == null)
            {
                clients[i] = proxy;
                return i + 1;
            }
        }

        return 0;
    }

    public void RemoveClient(uint client)
    {
        if (client > 0 && client <= MAX_CLIENTS)
        {
            clients[client - 1] = null;
        }
    }

    public void DisconnectClient(uint client)
    {
        if (GetClient(client) is DPClientProxy proxy)
        {
            proxy.Disconnect();
        }
    }

    public void OnConnect(uint client)
    {
        numClients++;

        if (NewPacket<CDAPConnectResponse>(factory, FLPACKET_SERVER_CONNECTRESPONSE) is CDAPConnectResponse packet)
        {
            packet.unknown20 = client;
            SendPacket(client, packet);
        }

        g_pServer!.OnConnect(client);
    }

    public int GetClientStats(global::Liberty.Network.ConnectionStats[] stats, ref int count)
    {
        int n = 0;

        foreach (DPClientProxy? proxy in clients)
        {
            if (n >= stats.Length)
            {
                break;
            }
            if (proxy != null && proxy.GetConnectionStats(out global::Liberty.Network.ConnectionStats connection))
            {
                stats[n] = connection;
                n++;
            }
        }

        count = n;
        return n;
    }

    [global::System.ThreadStatic]
    private static byte[]? s_sendBuffer;

    public override void SendPacket(uint client, CDAPacket? packet)
    {
        if (GetClient(client) is DPClientProxy proxy)
        {
            if (packet == null)
            {
                proxy.Disconnect();
                return;
            }

            byte[] buffer = s_sendBuffer ??= new byte[SEND_BUFFER_SIZE];
            global::System.Array.Clear(buffer);
            uint size = 0;

            if (packet.Serialize(buffer, (uint)buffer.Length, ref size) == PACKET_OK)
            {
                proxy.Send(global::System.MemoryExtensions.AsSpan(buffer, 0, (int)size));
            }
            else
            {
                byte[] large = new byte[LARGE_SEND_BUFFER_SIZE];

                if (packet.Serialize(large, LARGE_SEND_BUFFER_SIZE, ref size) == PACKET_OK)
                {
                    proxy.Send(global::System.MemoryExtensions.AsSpan(large, 0, (int)size));
                }
            }
        }

        if (packet != null)
        {
            packet.Release();
        }
    }

    public override bool Startup(uint max_players, uint port)
    {
        numClients = 0;

        server = new CRemoteServer();
        bool hosting = server.BeginHosting(port);
        server.SetSessionName("Freelancer Default Session Name");
        server.SetPassword("");
        server.SetMaxPlayers((int)max_players);

        factory = GetPacketFactory();

        string? failure = null;

        if (!hosting)
        {
            failure = "CStartup: could not host the session";
        }
        else if (RegisterCommonPackets(factory) != PACKET_OK)
        {
            failure = "CStartup: failed to register common packets";
        }
        else if (RegisterServerPackets(factory) != PACKET_OK)
        {
            failure = "CStartup: failed to register server packets";
        }
        else if (RegisterClientPackets(factory) != PACKET_OK)
        {
            failure = "CStartup: failed to register client packets";
        }
        else
        {
            return true;
        }

        ServerLog(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_TRACE_1), "%s", failure);
        ServerLog(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_TRACE_1), "CStartup: Could not initialize server sockets.");
        return false;
    }

    public override void Shutdown()
    {
        ServerLog(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_TRACE_1), "CShutdown: shutdown remoteclient transmit layer");

        if (factory != null)
        {
            factory.Release();
            factory = null;
        }

        server?.Dispose();
        server = null;
    }

    public override int DispatchMsgs()
    {
        server!.DispatchMsgs();
        return 1;
    }

    public override bool CDPClientProxy__Disconnect(uint client)
    {
        numClients--;

        DisconnectClient(client);
        g_pServer!.DisConnect(client, (EFLConnection)0);
        RemoveClient(client);

        return true;
    }

    public override uint CDPClientProxy__GetSendQSize(uint client)
    {
        DPClientProxy? proxy = GetClient(client);
        return proxy != null ? proxy.GetSendQSize() : 0;
    }

    public override uint CDPClientProxy__GetSendQBytes(uint client)
    {
        DPClientProxy? proxy = GetClient(client);
        return proxy != null ? proxy.GetSendQBytes() : 0;
    }

    public override double CDPClientProxy__GetLinkSaturation(uint client)
    {
        DPClientProxy? proxy = GetClient(client);
        return proxy != null ? proxy.GetLinkSaturation() : 0.0;
    }
}

public static partial class Globals
{
    public const uint MAX_CLIENTS = 128;
    public const uint SEND_BUFFER_SIZE = 10240;
    public const uint LARGE_SEND_BUFFER_SIZE = 102400;
    public static RemoteClientImpl Client = new();

    public static void SetServerLogFunction(Fdump.Handler? log)
    {
        if (log != null)
        {
            ServerLog = log;
        }
    }

    public static IClient? GetClientInterface()
    {
        return Client;
    }

    public static IChatClient? GetChatClientInterface()
    {
        return Client;
    }

    public static int GetNumClients()
    {
        return Client.numClients;
    }

    public static int GetClientStats(global::Liberty.Network.ConnectionStats[] stats, ref int count)
    {
        return Client.GetClientStats(stats, ref count);
    }

    public static void ForceClientLogout(uint client)
    {
        Client.DisconnectClient(client);
    }

    public static void SetRemoteClientSessionName(string? name)
    {
        if (Client.server != null)
        {
            Client.server.SetSessionName(name);
        }
    }

    public static void SetRemoteClientPassword(string? password)
    {
        if (Client.server != null)
        {
            Client.server.SetPassword(password);
        }
    }

    public static void SetRemoteClientResponseData(bool allow_pvp, bool allow_new_players, int version, string? description, uint server_id, string? server_sig)
    {
        if (Client.server == null)
        {
            return;
        }

        byte[] buffer = new byte[NETWORK_MAX_ENUM_RESPONSE];
        byte[] text = CRuntime.Ansi(CFormat.Sprintf("%d:%d:%d:%d:%s:", allow_pvp ? 1 : 0, allow_new_players ? 1 : 0, version, (int)server_id, server_sig));
        int written = text.Length;
        int length = global::System.Math.Min(written > 0 ? written : 0, NETWORK_MAX_ENUM_RESPONSE - sizeof(ushort));
        int room = (NETWORK_MAX_ENUM_RESPONSE - length) / sizeof(ushort) - 1;
        int characters = global::System.Math.Min(description!.Length, room);
        const ushort terminator = 0;

        global::System.MemoryExtensions.AsSpan(text, 0, global::System.Math.Min(text.Length, NETWORK_MAX_ENUM_RESPONSE - 1)).CopyTo(buffer);
        global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(description, 0, characters)).CopyTo(global::System.MemoryExtensions.AsSpan(buffer, length));
        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(global::System.MemoryExtensions.AsSpan(buffer, length + characters * sizeof(ushort)), terminator);

        Client.server.SetEnumResponse(global::System.MemoryExtensions.AsSpan(buffer, 0, length + (characters + 1) * sizeof(ushort)));
    }
}

internal static partial class RemoteClient_cpp
{
    internal const int NETWORK_MAX_ENUM_RESPONSE = global::Liberty.Network.HostSession.MaxEnumResponse;

    internal static int DefaultServerLog(uint arg0, string? format, params object?[] args)
    {
        string text = Text.Fit(CFormat.Sprintf(format!, args), 512 - 1);

        int length = text.Length;

        if ((length == 0 || text[length - 1] != '\n') && length < 512 - 1)
        {
            text += "\n";
        }

        global::System.Diagnostics.Debug.Write(text);
        return 0;
    }

    internal static Fdump.Handler ServerLog = DefaultServerLog;
}
