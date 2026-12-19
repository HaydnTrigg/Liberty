using System;

namespace Liberty.Client.Network;

public static class ServerConnect
{
    public static void Connect(string? dll)
    {
        if (Controllers.IsModule(dll, "RPCLocal"))
        {
            RpcLocal.RpcLocalModule.Load();
            Server = RpcLocal.RpcLocalModule.Current._serverStub;
            ChatServer = RpcLocal.RpcLocalModule.Current._serverStub;
            s_unloadModule = RpcLocal.RpcLocalModule.Unload;
        }
        else if (Controllers.IsModule(dll, "RemoteServer"))
        {
            RemoteServer.RemoteServerModule.Load(GameClient.Instance, ListServer.HandleConnectError);
            Server = RemoteServer.RemoteServerModule.Current._server;
            ChatServer = RemoteServer.RemoteServerModule.Current._server;
            s_unloadModule = RemoteServer.RemoteServerModule.Unload;
        }
        else if (Controllers.IsModule(dll, "Server"))
        {
            ServerModule module = ServerModule.Load();
            Server = module.Server;
            ChatServer = module.Server;
            s_unloadModule = module.Free;
        }
        else
        {
            Log.Error($"ServerConnect.Connect: unknown server module ({dll})");
        }
    }

    public static void Disconnect()
    {
        if (s_unloadModule != null)
        {
            s_unloadModule();
            s_unloadModule = null;
            ChatServer = null;
            Server = null;
        }
    }

    internal static Action? s_unloadModule;
    public static IServer? Server { get; internal set; }
    public static IChatServer? ChatServer { get; internal set; }
}
