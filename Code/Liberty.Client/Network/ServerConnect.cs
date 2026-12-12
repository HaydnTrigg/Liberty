namespace Liberty.Client.Network;

public static class ServerConnect
{
    public static void Connect(string? dll)
    {
        if (Controllers.IsModule(dll, "RPCLocal"))
        {
            RpcLocal.RpcLocalModule.Load();
            s_server = RpcLocal.RpcLocalModule.Current._serverStub;
            s_chatServer = RpcLocal.RpcLocalModule.Current._serverStub;
            s_unloadModule = RpcLocal.RpcLocalModule.Unload;
        }
        else if (Controllers.IsModule(dll, "RemoteServer"))
        {
            RemoteServer.RemoteServerModule.Load(GameClient.Instance, ListServer.HandleConnectError);
            s_server = RemoteServer.RemoteServerModule.Current._server;
            s_chatServer = RemoteServer.RemoteServerModule.Current._server;
            s_unloadModule = RemoteServer.RemoteServerModule.Unload;
        }
        else if (Controllers.IsModule(dll, "Server"))
        {
            ServerModule module = ServerModule.Load();
            s_server = module.Server;
            s_chatServer = module.Server;
            s_unloadModule = module.Free;
        }
        else
        {
            GameLog.Error($"ServerConnect.Connect: unknown server module ({dll})");
        }
    }

    public static IServer? GetServer()
    {
        return s_server;
    }

    public static IChatServer? GetChatServer()
    {
        return s_chatServer;
    }

    public static void Disconnect()
    {
        if (s_unloadModule != null)
        {
            s_unloadModule();
            s_unloadModule = null;
            s_chatServer = null;
            s_server = null;
        }
    }

    internal static global::System.Action? s_unloadModule;
    internal static IServer? s_server;
    internal static IChatServer? s_chatServer;
}
