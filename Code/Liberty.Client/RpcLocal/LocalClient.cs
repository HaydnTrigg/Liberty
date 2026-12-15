namespace Liberty.Client.RpcLocal;

public class LocalClient : global::Liberty.Game.Network.ClientStub
{
    public IClient? GameStartupClient;
    public IChatClient? GameStartupChatClient;
    public bool Connected = false;
    private IClient? _gameClient;
    private bool _connectionAnswered = false;
    private PacketQueue? _queue;

    public override bool Startup(uint maxPlayers, uint port)
    {
        _gameClient = GameStartupClient;
        IChatClient? chatClient = GameStartupChatClient;

        if (_gameClient == null)
        {
            return false;
        }

        RpcLocalModule.Current._serverStub.GameClient = _gameClient;
        RpcLocalModule.Current._serverStub.GameChatClient = chatClient;

        if (!_gameClient.Startup(maxPlayers, port))
        {
            return false;
        }

        Factory = PacketFactory.GetOrCreate(ref RpcLocalModule.Current._packetFactory);
        PacketFactory.RegisterServerPackets(Factory);
        PacketFactory.RegisterCommonPackets(Factory);
        return true;
    }

    public override void Shutdown()
    {
        if (_gameClient != null)
        {
            _gameClient.Shutdown();
            _gameClient = null;
        }
    }

    public override void DispatchMessages()
    {
        if (!_connectionAnswered)
        {
            if (!Connected)
            {
                return;
            }

            _queue = RpcLocalModule.GetConnection();
            _connectionAnswered = true;

            if (Factory != null)
            {
                if (PacketFactory.NewPacket<ServerConnectResponsePacket>(Factory, PacketType.ConnectResponse) is ServerConnectResponsePacket packet)
                {
                    packet.Value = ClientId.SinglePlayer.Value;
                    SendPacket(ClientId.SinglePlayer, packet);
                }
            }
        }

        if (Connected)
        {
            while (_queue != null)
            {
                Packet? packet = _queue.PopForServer();
                if (packet == null)
                {
                    break;
                }
                HandlePacket(ClientId.SinglePlayer, packet);
            }
        }
    }

    public override void SendPacket(ClientId client, Packet? packet)
    {
        if (packet == null)
        {
            return;
        }

        if (_queue != null)
        {
            _queue.PushToClient(packet);
        }
    }

    public override void DropClient(ClientId client)
    {
        _connectionAnswered = false;
        Connected = false;
    }

    public override double GetLinkSaturation(ClientId client)
    {
        return 0.0;
    }

    public void CloseConnection()
    {
        _queue = null;
        Factory = null;
        _connectionAnswered = false;
        Connected = false;
    }
}
