
namespace Liberty.Client.RPCLocal;
using Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.Globals;
using static Liberty.Client.RPCLocal.Globals;
using static Liberty.Client.RPCLocal.RPCServer_cpp;

public partial class IServerImpl
{
    public override bool Startup(SStartupInfo info)
    {
        Client.clientDll = Text.Fit(info.clientDll, 259);

        server = null;

        serverDll = Modules.Load("server.dll");
        if (serverDll == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "RPCLocal/RPCServer.cpp", 74,
                CFormat.Sprintf("Connect - failed to LoadLibrary(%s)\n", "server.dll"));
            return false;
        }

        GetServerInterfaceProc? getServer = Modules.GetProcAddress<GetServerInterfaceProc>(serverDll, "GetServerInterface");
        GetChatServerInterfaceProc? getChatServer = Modules.GetProcAddress<GetChatServerInterfaceProc>(serverDll, "GetChatServerInterface");

        server = getServer != null ? getServer() : null;
        IChatServer? chatServer = getChatServer != null ? getChatServer() : null;

        if (server == null)
        {
            return false;
        }

        SStartupInfo local = info.Clone();
        object? module = ThisModule();
        local.clientDll = Text.Fit(module != null ? global::System.IO.Path.Combine(global::System.AppContext.BaseDirectory, RPCLOCAL_MODULE)
            : global::System.Environment.ProcessPath ?? "", 259);

        if (!server.Startup(local))
        {
            return false;
        }

        global::Liberty.Game.Network.Globals.g_pServer = server;
        global::Liberty.Game.Network.Globals.g_pChatServer = chatServer;

        factory = GetPacketFactory();
        RegisterClientPackets(factory);
        RegisterCommonPackets(factory);
        return true;
    }

    public override void Shutdown()
    {
        if (queue == null)
        {
            return;
        }

        if (server != null)
        {
            server.Shutdown();
            server = null;
        }

        global::Liberty.Game.Network.Globals.g_pServer = null;
        global::Liberty.Game.Network.Globals.g_pChatServer = null;

        if (serverDll != null)
        {
            Modules.Free(serverDll);
            serverDll = null;
        }

        queue.Delete();
        queue = null;

        if (factory != null)
        {
            factory.Release();
            factory = null;
        }

        Client.CloseConnection();
    }

    public override int Update()
    {
        GiveServerRunPermission();

        while (queue != null)
        {
            CDAPacket? packet = queue.PopForClient();
            if (packet == null)
            {
                break;
            }
            HandlePacket(packet);
        }

        WaitForClientRunPermission();

        Client.DispatchMsgs();
        return 1;
    }

    public override void ElapseTime(float seconds)
    {
        if (server != null)
        {
            server.ElapseTime(seconds);
        }
    }

    public override void SetActiveConnection(EFLConnection arg0)
    {
    }

    public override bool SwapConnections(EFLConnection arg0, EFLConnection arg1)
    {
        return true;
    }

    public override void Connect(string? address, ref string password)
    {
        if (queue == null)
        {
            queue = new CPacketQueue();
            Client.connected = true;
        }

        if (server != null)
        {
            server.Connect(address, ref password);
        }
    }

    public override void DisConnect(uint client, EFLConnection connection)
    {
        if (server != null)
        {
            server.DisConnect(client, connection);
        }

        Client.connected = false;
    }

    public override void OnConnect(uint arg0)
    {
    }

    public override void PushToServer(CDAPacket? packet)
    {
        if (packet == null)
        {
            return;
        }

        if (queue != null)
        {
            queue.PushToServer(packet);
        }
        else
        {
            packet.Release();
        }
    }

    public override void DumpPacketStats(string? file_name)
    {
        GetPacketFactory()!.DumpStats(file_name);
    }
}

public static partial class Globals
{
    public static CPacketQueue? GetConnection()
    {
        return queue;
    }

    public static IServer? GetServerInterface()
    {
        return Server;
    }

    public static IChatServer? GetChatServerInterface()
    {
        return Server;
    }
}

internal static partial class RPCServer_cpp
{
    internal static object? serverDll;
    internal static IServer? server;
    internal static CPacketQueue? queue;

    internal static object? ThisModule()
    {
        return Modules.Find(RPCLOCAL_MODULE);
    }
}
