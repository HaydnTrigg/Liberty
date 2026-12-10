
namespace Liberty.Client;
using static Liberty.Client.ServerConnect_cpp;

public static partial class ServerConnect
{
    public static IServer? Connect(string? dll)
    {
        serverDll = Modules.Load(dll);
        if (serverDll != null)
        {
            server = Modules.GetProcAddress<GetServerInterfaceFn>(serverDll, "GetServerInterface")!();
            chatServer = Modules.GetProcAddress<GetChatServerInterfaceFn>(serverDll, "GetChatServerInterface")!();
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Connect - failed to LoadLibrary(%s)\n",
                "Lancer/network/ServerConnect.cpp", 37, dll);
        }

        return server;
    }

    public static IServer? GetServer()
    {
        return server;
    }

    public static IChatServer? GetChatServer()
    {
        return chatServer;
    }

    public static void Disconnect(IServer? arg0)
    {
        if (serverDll != null)
        {
            Modules.Free(serverDll);
            serverDll = null;
            chatServer = null;
            server = null;
        }
    }
}

internal static partial class ServerConnect_cpp
{
    internal static object? serverDll;
    internal static IServer? server;
    internal static IChatServer? chatServer;

    public delegate IServer? GetServerInterfaceFn();

    public delegate IChatServer? GetChatServerInterfaceFn();
}
