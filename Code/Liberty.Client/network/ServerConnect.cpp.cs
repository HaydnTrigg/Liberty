
namespace Liberty.Client;
using static Liberty.Client.ServerConnect_cpp;

public static partial class ServerConnect
{
    public static void Connect(string? dll)
    {
        if (IsModule(dll, "RPCLocal"))
        {
            RPCLocal.RpcLocalModule.Load();
            server = RPCLocal.RpcLocalModule.Current.Server;
            chatServer = RPCLocal.RpcLocalModule.Current.Server;
            unload = RPCLocal.RpcLocalModule.Unload;
        }
        else if (IsModule(dll, "RemoteServer"))
        {
            RemoteServer.RemoteServerModule.Load(Globals.Client, Globals.HandleConnectError);
            server = RemoteServer.RemoteServerModule.Current.Server;
            chatServer = RemoteServer.RemoteServerModule.Current.Server;
            unload = RemoteServer.RemoteServerModule.Unload;
        }
        else if (IsModule(dll, "Server"))
        {
            ServerModule module = ServerModule.Load();
            server = module.Server;
            chatServer = module.Server;
            unload = module.Free;
        }
        else
        {
            GameLog.Error($"Lancer/network/ServerConnect.cpp(37) : *** ERROR: Connect - failed to LoadLibrary({dll})\n");
        }
    }

    public static IServer? GetServer()
    {
        return server;
    }

    public static IChatServer? GetChatServer()
    {
        return chatServer;
    }

    public static void Disconnect()
    {
        if (unload != null)
        {
            unload();
            unload = null;
            chatServer = null;
            server = null;
        }
    }
}

internal static partial class ServerConnect_cpp
{
    internal static global::System.Action? unload;
    internal static IServer? server;
    internal static IChatServer? chatServer;
}
