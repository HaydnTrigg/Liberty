namespace Liberty.Server;

public static class DedicatedServer
{
    public static int Run(string[] args)
    {
        global::Liberty.Game.Server.ServerModule server = global::Liberty.Game.Server.ServerModule.Load();
        RemoteClient.Instance.GameServer = server.Server;
        RemoteClient.Instance.GameChatServer = server.Server;

        return ServerMain(args);
    }

    public static void Stop() => ServerApplication.RequestStop();

    public static int ServerMain(string[] args)
    {
        return RunServerDumpingCrashes(args);
    }

    internal static int RunServer(string[] args)
    {
        string[] commandLine = [global::System.Environment.ProcessPath ?? "", .. args];
        int argumentCount = commandLine.Length;

        ServerApplication application = new();
        int result = application.Run(argumentCount, commandLine);

        application.Delete();
        return result;
    }

    internal static int RunServerDumpingCrashes(string[] args)
    {
        return RunServer(args);
    }
}
