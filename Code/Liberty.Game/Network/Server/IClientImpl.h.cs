
namespace Liberty.Game.Network;

public abstract partial class IClientImpl : IClient, IChatClient
{
    public IClientImpl()
    {
        factory = null;
    }

    public CDAPacketFactory? factory;

    public IServer? gameServer;
    public IChatServer? gameChatServer;
}
