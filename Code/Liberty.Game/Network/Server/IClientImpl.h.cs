
namespace Liberty.Game.Network;

public abstract partial class IClientImpl : IClient, IChatClient
{
    public IClientImpl()
    {
        factory = null;
    }

    public CDAPacketFactory? factory;
}

public static partial class Globals
{
    public static IServer? g_pServer;
    public static IChatServer? g_pChatServer;
}
