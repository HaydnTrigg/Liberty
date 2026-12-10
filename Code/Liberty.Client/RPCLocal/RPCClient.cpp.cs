
namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RPCLocal.Globals;
using static Liberty.Client.RPCLocal.RPCClient_cpp;

public partial class LocalClient
{
    public override bool Startup(uint max_players, uint port)
    {
        client = null;
        IChatClient? chatClient = null;

        module = Modules.Load(clientDll);
        if (module != null)
        {
            GetClientInterfaceProc? getClient = Modules.GetProcAddress<GetClientInterfaceProc>(module, "GetClientInterface");
            GetChatClientInterfaceProc? getChatClient = Modules.GetProcAddress<GetChatClientInterfaceProc>(module, "GetChatClientInterface");

            client = getClient != null ? getClient() : null;
            chatClient = getChatClient != null ? getChatClient() : null;
        }

        if (client == null)
        {
            return false;
        }

        g_pClient = client;
        g_pChatClient = chatClient;

        if (!client.Startup(max_players, port))
        {
            return false;
        }

        factory = GetPacketFactory();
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

        if (module != null)
        {
            Modules.Free(module);
            module = null;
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

public static partial class Globals
{

    public static IClient? GetClientInterface()
    {
        return Client;
    }

    public static IChatClient? GetChatClientInterface()
    {
        return Client;
    }
}

internal static partial class RPCClient_cpp
{
}
