
namespace Liberty.Client.RemoteServer;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RemoteServer.Globals;
using static Liberty.Client.RemoteServer.RemoteServer_cpp;

public partial class IServerImpl : global::Liberty.Game.Network.Client.IServerImpl
{
}

public partial class CRemoteServer : IServerImpl
{
    private global::Liberty.Client.DPClient? connection;
    private IClient? client;
    private int activeConnection = 0;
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
            Server.Receive(data, size);
        }
    }

    public override void OnConnect(int result)
    {
        if (result != 0)
        {
            HandleConnectError(result);
        }
    }

    public override void OnDisconnect()
    {
        Server.Disconnected();
    }
}

public partial class CRemoteServer
{
    public override bool Startup(SStartupInfo info)
    {
        client = LoadClientDll(info.clientDll);
        if (client == null)
        {
            return false;
        }

        bool started = client.Startup((uint)info.maxPlayers, (uint)info.port);
        connection?.Delete();
        connection = new CRemoteConnection();
        if (started)
        {
            factory = GetPacketFactory();
            if (factory != null)
            {
                RegisterClientPackets(factory);
                RegisterCommonPackets(factory);
                RegisterServerPackets(factory);
            }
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
            factory.Release();
            factory = null;
        }

        FreeClientDll();
    }

    public override int Update()
    {
        GiveServerRunPermission();
        if (connection != null)
        {
            connection.DispatchMsgs();
        }
        WaitForClientRunPermission();
        return 1;
    }

    public override void ElapseTime(float arg0)
    {
    }

    public override void SetActiveConnection(EFLConnection active)
    {
        if ((int)active < 2)
        {
            activeConnection = (int)active;
        }
    }

    public override bool SwapConnections(EFLConnection arg0, EFLConnection arg1)
    {
        return false;
    }

    public override void Connect(string? address, ref string password)
    {
        if (connection == null)
        {
            return;
        }

        global::System.Guid guid = DALib.ApplicationGuid;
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

        StdVector<ushort> ports = new();
        for (int next = text.Length; next > colon;)
        {
            int comma = text.LastIndexOf(',', next - 1);
            int first = comma == -1 || comma < colon ? colon + 1 : comma + 1;
            ports.push_back((ushort)CRuntime.atoi(text.Substring(first)));
            next = first - 1;
        }

        string? passwordText = global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref password) ? null : password;
        connection.Connect(host, ports.data().ToArray(), ports.size(), passwordText);
    }

    public override void DisConnect(uint arg0, EFLConnection arg1)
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
        packet!.Release();
    }

    public void Receive(byte[] data, uint size)
    {
        int pos = 0;
        uint left = size;
        while (left >= 2)
        {
            ushort header = global::System.Runtime.InteropServices.MemoryMarshal.Read<ushort>(global::System.MemoryExtensions.AsSpan(data, pos));
            pos += 2;
            left -= 2;

            CDAPacket? packet = null;
            if (factory == null || factory.CreatePacket((uint)(header >> 8), (uint)(header & 0xFF), ref packet) != PACKET_OK)
            {
                continue;
            }

            uint read = 0;
            if (packet!.UnSerialize(global::System.MemoryExtensions.AsMemory(data, pos), left, ref read) != PACKET_OK)
            {
                packet.Release();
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
    public override bool Startup(SStartupInfo arg0)
    {
        return false;
    }

    public override void Shutdown()
    {
    }

    public override int Update()
    {
        return 1;
    }

    public override void ElapseTime(float arg0)
    {
    }

    public override void SetActiveConnection(EFLConnection arg0)
    {
    }

    public override bool SwapConnections(EFLConnection arg0, EFLConnection arg1)
    {
        return true;
    }

    public override void Connect(string? arg0, ref string arg1)
    {
    }

    public override void DisConnect(uint arg0, EFLConnection arg1)
    {
    }

    public override void OnConnect(uint arg0)
    {
    }

    public override void PushToServer(CDAPacket? arg0)
    {
    }

    public override void DumpPacketStats(string? file_name)
    {
        GetPacketFactory()!.DumpStats(file_name);
    }
}

public static partial class Globals
{
    public static CRemoteServer Server = new();

    public static IServer? GetServerInterface()
    {
        return Server;
    }

    public static IChatServer? GetChatServerInterface()
    {
        return Server;
    }
}

internal static partial class RemoteServer_cpp
{
    internal const string ADDRESS_PREFIX = "tcpip, ";
    internal const uint MAX_PACKET_SIZE = 0x2800;
    internal static IClient? exeClient;

    internal static void HandleConnectError(int result)
    {
        global::System.Action<int>? handle = Modules.GetProcAddress<global::System.Action<int>>(Modules.Find(GAME_CLIENT_MODULE), "HandleConnectError");
        if (handle != null)
        {
            handle(result);
        }
    }
}
