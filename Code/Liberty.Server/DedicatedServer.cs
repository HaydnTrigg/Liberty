namespace Liberty.Server;

public static class DedicatedServer
{
    private const uint DLL_PROCESS_ATTACH = 1;

    public static int Run(string[] args)
    {
        Registrations.RunCommon();
        global::Liberty.Game.Common.Globals.DllMain(0, DLL_PROCESS_ATTACH, null);
        global::Liberty.Game.Server.Globals.DllMain(null, DLL_PROCESS_ATTACH, null);
        Globals.DllMain(null, DLL_PROCESS_ATTACH, null);
        Modules.RegisterLoader("Content.dll", () =>
        {
            Registrations.RunContent();
            global::Liberty.Game.Content.Globals.DllMain("Content.dll", DLL_PROCESS_ATTACH, null);
        });

        return Globals.LibertyServer_Main(args);
    }

    public static void Stop() => Globals.LibertyServer_Stop();
}
