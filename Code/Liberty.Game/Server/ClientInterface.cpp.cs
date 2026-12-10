
namespace Liberty.Game.Server;
using static Liberty.Game.Server.ClientInterface_cpp;

public static partial class Globals
{
    public static IClient? LoadClient(string? dll)
    {
        clientModule = Modules.Load(dll);
        if (clientModule != null)
        {
            GetClientInterfaceProc? getClient = Modules.GetProcAddress<GetClientInterfaceProc>(clientModule, "GetClientInterface");
            GetChatClientInterfaceProc? getChatClient = Modules.GetProcAddress<GetChatClientInterfaceProc>(clientModule, "GetChatClientInterface");
            client = getClient != null ? getClient() : null;
            chatClient = getChatClient != null ? getChatClient() : null;
        }
        return client;
    }

    public static void FreeClient(IClient? arg0)
    {
        if (clientModule != null)
        {
            Modules.Free(clientModule);
            clientModule = null;
            client = null;
            chatClient = null;
        }
    }

    public static IChatClient? GetChatClient()
    {
        return chatClient;
    }

    public static IClient? GetClient()
    {
        return client;
    }
}

internal static partial class ClientInterface_cpp
{
    internal static object? clientModule;
    internal static IClient? client;
    internal static IChatClient? chatClient;
}
