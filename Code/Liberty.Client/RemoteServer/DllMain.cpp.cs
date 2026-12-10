
namespace Liberty.Client.RemoteServer;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RemoteServer.Globals;
using static Liberty.Client.RemoteServer.DllMain_cpp;

public static partial class Globals
{
    public static void DllMain(uint fdwReason)
    {
        switch (fdwReason)
        {
            case 1:
                Modules.Register("RemoteServer.dll", new ModuleExports()
                    .Export("GetServerInterface", (GetServerInterfaceProc)Globals.GetServerInterface)
                    .Export("GetChatServerInterface", (GetChatServerInterfaceProc)Globals.GetChatServerInterface));
                break;
        }
    }
}

internal static partial class DllMain_cpp
{
}
