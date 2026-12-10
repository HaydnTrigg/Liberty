namespace Liberty.Server;

public static class DedicatedServer
{
    private const uint DLL_PROCESS_ATTACH = 1;

    public static int Run(string[] args)
    {
        Registrations.RunCommon();
        global::Liberty.Game.Server.Globals.DllMain(DLL_PROCESS_ATTACH);
        Globals.DllMain(DLL_PROCESS_ATTACH);
        Modules.RegisterLoader("Content.dll", () =>
        {
            Registrations.RunContent();
            global::Liberty.Game.Content.Globals.DllMain();
        });

        return Globals.LibertyServer_Main(args);
    }

    public static void Stop() => Globals.LibertyServer_Stop();
}
