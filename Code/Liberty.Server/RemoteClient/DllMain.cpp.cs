
namespace Liberty.Server;
using static Liberty.Server.DllMain_cpp;

public static partial class Globals
{
    public static void DllMain(uint fdwReason)
    {
        switch (fdwReason)
        {
            case 1:
                g_pServer = global::Liberty.Game.Server.Globals.Server;
                g_pChatServer = global::Liberty.Game.Server.Globals.Server;

                Modules.Register("RemoteClient.dll", new ModuleExports()
                    .Export("GetClientInterface", (GetClientInterfaceProc)GetClientInterface)
                    .Export("GetChatClientInterface", (GetChatClientInterfaceProc)GetChatClientInterface));
                break;
        }

    }
}

internal static partial class DllMain_cpp
{
}
