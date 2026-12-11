
namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Client.RPCLocal.Globals;

public partial class IServerImpl : global::Liberty.Game.Network.Client.IServerImpl
{
}

public partial class LocalClient : global::Liberty.Game.Network.IClientImpl
{
    public IClient? gameStartupClient;
    public IChatClient? gameStartupChatClient;
    public bool connected = false;
    private IClient? client;
    private bool started = false;
    private CPacketQueue? queue;
}

public sealed partial class RpcLocalModule
{
    internal readonly LocalClient Client = new();
    internal readonly IServerImpl Server = new();

    internal CDAPacketFactory? packetFactory;
}
