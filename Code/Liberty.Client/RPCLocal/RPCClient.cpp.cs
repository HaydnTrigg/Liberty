
namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Client.RPCLocal.Globals;
using static Liberty.Client.RPCLocal.RPCClient_cpp;

public partial class LocalClient
{
    public override bool Startup(uint max_players, uint port)
    {
        client = gameStartupClient;
        IChatClient? chatClient = gameStartupChatClient;

        if (client == null)
        {
            return false;
        }

        RpcLocalModule.Current.Server.gameClient = client;
        RpcLocalModule.Current.Server.gameChatClient = chatClient;

        if (!client.Startup(max_players, port))
        {
            return false;
        }

        factory = GetPacketFactory(ref RpcLocalModule.Current.packetFactory);
        RegisterServerPackets(factory);
        RegisterCommonPackets(factory);
        return true;
    }

    public override void Shutdown()
    {
        if (client != null)
        {
            client.Shutdown();
            client = null;
        }
    }

    public override void DispatchMsgs()
    {
        if (!started)
        {
            if (!connected)
            {
                return;
            }

            queue = GetConnection();
            started = true;

            if (factory != null)
            {
                if (NewPacket<CDAPConnectResponse>(factory, FLPACKET_SERVER_CONNECTRESPONSE) is CDAPConnectResponse packet)
                {
                    packet.value = 1;
                    SendPacket(1, packet);
                }
            }
        }

        if (connected)
        {
            while (queue != null)
            {
                CDAPacket? packet = queue.PopForServer();
                if (packet == null)
                {
                    break;
                }
                HandlePacket(1, packet);
            }
        }

    }

    public override void SendPacket(uint client, CDAPacket? packet)
    {
        if (packet == null)
        {
            return;
        }

        if (queue != null)
        {
            queue.PushToClient(packet);
        }
    }

    public override void CDPClientProxy__Disconnect(uint client)
    {
        started = false;
        connected = false;
    }

    public override double CDPClientProxy__GetLinkSaturation(uint client)
    {
        return 0.0;
    }

    public void CloseConnection()
    {
        queue = null;
        factory = null;
        started = false;
        connected = false;
    }
}

internal static partial class RPCClient_cpp
{
}
