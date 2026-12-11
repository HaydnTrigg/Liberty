namespace Liberty.Server;

public static class DedicatedServer
{
    public static int Run(string[] args)
    {
        global::Liberty.Game.Server.ServerModule server = global::Liberty.Game.Server.ServerModule.Load();
        Globals.Client.gameServer = server.Server;
        Globals.Client.gameChatServer = server.Server;

        return Globals.LibertyServer_Main(args);
    }

    public static void Stop() => Globals.LibertyServer_Stop();
}
