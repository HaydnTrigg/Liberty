
namespace Liberty.Game.Network.Client;

public abstract partial class IServerImpl : IServer, IChatServer
{
    public IServerImpl()
    {
        factory = null;
    }

    public abstract void PushToServer(CDAPacket? packet);

    public CDAPacketFactory? factory;

    public IClient? gameClient;
    public IChatClient? gameChatClient;
}
