
namespace Liberty.Game.Server;
using static Liberty.Game.Server.DllMain_cpp;

public static partial class Globals
{
    public static void Liberty()
    {
    }

    public static bool DllMain(uint fdwReason)
    {
        switch (fdwReason)
        {
            case 1:
                Modules.Register("Server.dll", new ModuleExports()
                    .Export("GetServerInterface", (GetServerInterfaceProc)GetServerInterface)
                    .Export("GetChatServerInterface", (GetChatServerInterfaceProc)GetChatServerInterface));
                break;
        }

        return true;
    }
}

internal static partial class DllMain_cpp
{
}
