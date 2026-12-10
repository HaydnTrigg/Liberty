
namespace Liberty.Server;
using static Liberty.Server.WinMain_cpp;

public static partial class Globals
{
    public static void Liberty()
    {
    }

    public static int LibertyServer_Main(string[] args)
    {
        return RunServerDumpingCrashes(args);
    }
}

internal static partial class WinMain_cpp
{
    internal static int RunServer(string[] args)
    {
        string[] argv = [global::System.Environment.ProcessPath ?? "", .. args];
        int argc = argv.Length;

        FLServerApp app = new();
        int result = app.Run(argc, argv);

        app.Delete();
        return result;
    }

    internal static int RunServerDumpingCrashes(string[] args)
    {
        return RunServer(args);
    }
}
