
namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Client.RPCLocal.Globals;

public partial class IServerImpl
{
    public override bool Startup(SStartupInfo info)
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        dll.Client.gameStartupClient = info.client;
        dll.Client.gameStartupChatClient = info.chatClient;

        dll.serverModule = ServerModule.Load();
        dll.server = dll.serverModule.Server;
        IChatServer chatServer = dll.serverModule.Server;

        SStartupInfo local = info.Clone();
        local.client = dll.Client;
        local.chatClient = dll.Client;

        if (!dll.server.Startup(local))
        {
            return false;
        }

        dll.Client.gameServer = dll.server;
        dll.Client.gameChatServer = chatServer;

        factory = GetPacketFactory(ref dll.packetFactory);
        RegisterClientPackets(factory);
        RegisterCommonPackets(factory);
        return true;
    }

    public override void Shutdown()
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll.queue == null)
        {
            return;
        }

        if (dll.server != null)
        {
            dll.server.Shutdown();
            dll.server = null;
        }

        dll.Client.gameServer = null;
        dll.Client.gameChatServer = null;

        if (dll.serverModule != null)
        {
            dll.serverModule.Free();
            dll.serverModule = null;
        }

        dll.queue = null;

        if (factory != null)
        {
            factory.Release(ref dll.packetFactory);
            factory = null;
        }

        dll.Client.CloseConnection();
    }

    public override void Update()
    {
        GiveServerRunPermission();
        RpcLocalModule dll = RpcLocalModule.Current;

        while (dll.queue != null)
        {
            CDAPacket? packet = dll.queue.PopForClient();
            if (packet == null)
            {
                break;
            }
            HandlePacket(packet);
        }

        WaitForClientRunPermission();

        dll.Client.DispatchMsgs();
    }

    public override void ElapseTime(float seconds)
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll.server != null)
        {
            dll.server.ElapseTime(seconds);
        }
    }

    public override void Connect(string? address, string? password)
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll.queue == null)
        {
            dll.queue = new CPacketQueue();
            dll.Client.connected = true;
        }

        if (dll.server != null)
        {
            dll.server.Connect(address, password);
        }
    }

    public override void DisConnect(uint client)
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll.server != null)
        {
            dll.server.DisConnect(client);
        }

        dll.Client.connected = false;
    }

    public override void OnConnect(uint client)
    {
    }

    public override void PushToServer(CDAPacket? packet)
    {
        if (packet == null)
        {
            return;
        }

        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll.queue != null)
        {
            dll.queue.PushToServer(packet);
        }
    }
}

public static partial class Globals
{
    public static CPacketQueue? GetConnection()
    {
        return RpcLocalModule.Current.queue;
    }
}

public sealed partial class RpcLocalModule
{
    internal ServerModule? serverModule;
    internal IServer? server;
    internal CPacketQueue? queue;
}
