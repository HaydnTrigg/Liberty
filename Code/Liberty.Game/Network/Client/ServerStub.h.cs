
namespace Liberty.Game.Network.Client;

public abstract partial class IServerImpl : IServer, IChatServer
{
    public IServerImpl()
    {
        factory = null;
    }

    public abstract void PushToServer(CDAPacket? packet);

    public CDAPacketFactory? factory;
}

public static partial class Globals
{
    public static IClient? g_pClient;
    public static IChatClient? g_pChatClient;
}
