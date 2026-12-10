
namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RPCLocal.Globals;
using static Liberty.Client.RPCLocal.DllMain_cpp;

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
                Modules.Register(RPCLOCAL_MODULE, new ModuleExports()
                    .Export("GetServerInterface", (GetServerInterfaceProc)Globals.GetServerInterface)
                    .Export("GetChatServerInterface", (GetChatServerInterfaceProc)Globals.GetChatServerInterface)
                    .Export("GetClientInterface", (GetClientInterfaceProc)Globals.GetClientInterface)
                    .Export("GetChatClientInterface", (GetChatClientInterfaceProc)Globals.GetChatClientInterface));
                break;
        }

        return true;
    }
}

internal static partial class DllMain_cpp
{
}
