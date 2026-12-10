
namespace Liberty.Client.RemoteServer;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RemoteServer.Globals;
using static Liberty.Client.RemoteServer.ClientDll_cpp;

public static partial class Globals
{
    public static IClient? LoadClientDll(string? name)
    {
        clientDll = Modules.Load(name);
        if (clientDll == null)
        {
            return null;
        }

        GetClientInterfaceProc? getClient = Modules.GetProcAddress<GetClientInterfaceProc>(clientDll, "GetClientInterface");
        return getClient != null ? getClient() : null;
    }

    public static void FreeClientDll()
    {
        if (clientDll != null)
        {
            Modules.Free(clientDll);
            clientDll = null;
        }
    }
}

internal static partial class ClientDll_cpp
{
    internal static object? clientDll;
}
