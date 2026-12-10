
namespace Liberty.Client;

public static partial class Registrations
{
    public static void RunRemoteServer()
    {
        RemoteServer_RemoteServer_63();
        RemoteServer_RemoteServer_64();
    }

    private static void RemoteServer_RemoteServer_63()
    {
        global::Liberty.Game.Server.GetClientInterfaceProc? exported =
            Modules.GetProcAddress<global::Liberty.Game.Server.GetClientInterfaceProc>(Modules.Find(GAME_CLIENT_MODULE), "Client");
        global::Liberty.Client.RemoteServer.RemoteServer_cpp.exeClient = exported != null ? exported() : null;

        global::Liberty.Game.Network.Client.Globals.g_pClient = global::Liberty.Client.RemoteServer.RemoteServer_cpp.exeClient;
    }

    private static void RemoteServer_RemoteServer_64()
    {
        global::Liberty.Game.Network.Client.Globals.g_pChatClient =
            global::Liberty.Client.RemoteServer.RemoteServer_cpp.exeClient as global::Liberty.Game.Server.IChatClient;
    }
}
