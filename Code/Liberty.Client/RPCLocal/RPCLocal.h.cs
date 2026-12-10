
namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RPCLocal.Globals;

public partial class IServerImpl : global::Liberty.Game.Network.Client.IServerImpl
{
}

public partial class LocalClient : global::Liberty.Game.Network.IClientImpl
{
    public string clientDll { get; set => field = Text.Fit(value, 259); } = "";
    public bool connected = false;
    private object? module;
    private IClient? client;
    private bool started = false;
    private CPacketQueue? queue;
}

public static partial class Globals
{
    public static LocalClient Client = new();
    public static IServerImpl Server = new();

    public const string RPCLOCAL_MODULE = "RPCLocal.dll";
}
