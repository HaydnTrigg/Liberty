namespace Liberty.Client.RpcLocal;

public class LocalServerStub : global::Liberty.Game.Network.ServerStub
{
    public override bool Startup(ServerStartupInfo info)
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        dll._client.GameStartupClient = info.Client;
        dll._client.GameStartupChatClient = info.ChatClient;

        dll._serverModule = ServerModule.Load();
        dll._server = dll._serverModule.Server;
        IChatServer chatServer = dll._serverModule.Server;

        ServerStartupInfo local = info.Clone();
        local.Client = dll._client;
        local.ChatClient = dll._client;

        if (!dll._server.Startup(local))
        {
            return false;
        }

        dll._client.GameServer = dll._server;
        dll._client.GameChatServer = chatServer;

        Factory = PacketFactory.GetOrCreate(ref dll._packetFactory);
        PacketFactory.RegisterClientPackets(Factory);
        PacketFactory.RegisterCommonPackets(Factory);
        return true;
    }

    public override void Shutdown()
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll._queue == null)
        {
            return;
        }

        if (dll._server != null)
        {
            dll._server.Shutdown();
            dll._server = null;
        }

        dll._client.GameServer = null;
        dll._client.GameChatServer = null;

        if (dll._serverModule != null)
        {
            dll._serverModule.Free();
            dll._serverModule = null;
        }

        dll._queue = null;

        if (Factory != null)
        {
            Factory.Release(ref dll._packetFactory);
            Factory = null;
        }

        dll._client.CloseConnection();
    }

    public override void Update()
    {
        RunPermission.GiveServer();
        RpcLocalModule dll = RpcLocalModule.Current;

        while (dll._queue != null)
        {
            Packet? packet = dll._queue.PopForClient();
            if (packet == null)
            {
                break;
            }
            HandlePacket(packet);
        }

        RunPermission.WaitForClient();

        dll._client.DispatchMessages();
    }

    public override void ElapseTime(float seconds)
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll._server != null)
        {
            dll._server.ElapseTime(seconds);
        }
    }

    public override void Connect(string? address, string? password)
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll._queue == null)
        {
            dll._queue = new PacketQueue();
            dll._client.Connected = true;
        }

        if (dll._server != null)
        {
            dll._server.Connect(address, password);
        }
    }

    public override void Disconnect(uint client)
    {
        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll._server != null)
        {
            dll._server.Disconnect(client);
        }

        dll._client.Connected = false;
    }

    public override void OnConnect(uint client)
    {
    }

    public override void PushToServer(Packet? packet)
    {
        if (packet == null)
        {
            return;
        }

        RpcLocalModule dll = RpcLocalModule.Current;
        if (dll._queue != null)
        {
            dll._queue.PushToServer(packet);
        }
    }
}
