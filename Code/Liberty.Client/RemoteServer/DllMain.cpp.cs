
namespace Liberty.Client.RemoteServer;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RemoteServer.Globals;
using static Liberty.Client.RemoteServer.DllMain_cpp;

public static partial class Globals
{
    public static void Liberty()
    {
    }

    public static bool DllMain(object? hinstDLL, uint fdwReason, object? lpvReserved)
    {
        switch (fdwReason)
        {
            case 1:
                Modules.Register("RemoteServer.dll", new ModuleExports()
                    .Export("GetServerInterface", (GetServerInterfaceProc)Globals.GetServerInterface)
                    .Export("GetChatServerInterface", (GetChatServerInterfaceProc)Globals.GetChatServerInterface));
                break;
        }

        return true;
    }
}

internal static partial class DllMain_cpp
{
}
