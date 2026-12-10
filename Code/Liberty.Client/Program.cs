namespace Liberty.Client;

public static class Program
{
    private const uint DLL_PROCESS_ATTACH = 1;
    private const uint DLL_PROCESS_DETACH = 0;

    public static int Run()
    {
        global::Liberty.Game.Runtime.Registrations.RunCommon();
        global::Liberty.Game.Common.Globals.DllMain(0, DLL_PROCESS_ATTACH, null);
        Registrations.RunLancer();

        ModuleExports lancer = new ModuleExports()
            .Export("GetClientInterface", (GetClientInterfaceProc)Globals.GetClientInterface)
            .Export("GetChatClientInterface", (GetChatClientInterfaceProc)Globals.GetChatClientInterface)
            .Export("Client", (GetClientInterfaceProc)(() => Globals.Client))
            .Export("HandleConnectError", (global::System.Action<int>)Globals.HandleConnectError);
        Modules.Register(GAME_CLIENT_MODULE, lancer);
        Modules.Register(global::System.Environment.ProcessPath!, lancer);

        Modules.RegisterLoader("RPCLocal.dll", () => RPCLocal.Globals.DllMain(null, DLL_PROCESS_ATTACH, null), () =>
        {
            RPCLocal.Globals.DllMain(null, DLL_PROCESS_DETACH, null);
            ModuleStatics.ResetRPCLocal();
            global::Liberty.Game.Runtime.ModuleStatics.ResetNetwork();
        });
        Modules.RegisterLoader("RemoteServer.dll", () =>
        {
            Registrations.RunRemoteServer();
            RemoteServer.Globals.DllMain(null, DLL_PROCESS_ATTACH, null);
        }, () =>
        {
            RemoteServer.Globals.DllMain(null, DLL_PROCESS_DETACH, null);
            ModuleStatics.ResetRemoteServer();
            global::Liberty.Game.Runtime.ModuleStatics.ResetNetwork();
        });
        Modules.RegisterLoader("Server.dll", () => global::Liberty.Game.Server.Globals.DllMain(null, DLL_PROCESS_ATTACH, null), () =>
        {
            global::Liberty.Game.Server.Globals.DllMain(null, DLL_PROCESS_DETACH, null);
            global::Liberty.Game.Runtime.ModuleStatics.ResetServer();
        });
        Modules.RegisterLoader("Content.dll", () =>
        {
            global::Liberty.Game.Runtime.Registrations.RunContent();
            global::Liberty.Game.Content.Globals.DllMain("Content.dll", DLL_PROCESS_ATTACH, null);
        }, () =>
        {
            global::Liberty.Game.Content.Globals.DllMain("Content.dll", DLL_PROCESS_DETACH, null);
            global::Liberty.Game.Runtime.ModuleStatics.ResetContent();
        });

        return Globals.Lancer_Main();
    }
}
