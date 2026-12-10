
namespace Liberty.Client;
using static Liberty.Client.ListServer_cpp;

public partial class IClientImpl
{
    public override void nullsub(uint client)
    {
        serverConnected = true;
        loginMgr.OnConnected(client);
    }

    public override void Send_FLPACKET_SERVER_LOGINRESPONSE(uint client, FLPACKET_LOGINRESPONSE info)
    {
        loginMgr.OnLoginResponse(client, info);
    }

    public override void Send_FLPACKET_SERVER_CHARACTERINFO(uint client, FLPACKET_CHARACTERINFO info)
    {
        loginMgr.OnCharacterInfo(info);
    }

    public override void Send_FLPACKET_SERVER_CHARSELECTVERIFIED(uint client, FLPACKET_CHARSELECTVERIFIED info)
    {
        loginMgr.OnCharacterSelectVerified(info);
    }
}

public static partial class Globals
{
    public static void LoginMgr_Create()
    {
        loginMgr = new CLoginMgr();
    }

    public static void LoginMgr_Destroy()
    {
        loginMgr.Delete();
    }

    public static bool ListServer_Connect(string? iniFile)
    {
        RefreshLoadingProgress();
        ListServer_Disconnect();
        RefreshLoadingProgress();
        if (SinglePlayer())
        {
            ServerConnect.Connect(localServerDll);
            SetMultiPlayer(false);
        }
        else
        {
            ServerConnect.Connect("RemoteServer.dll");
            SetMultiPlayer(true);
        }
        RefreshLoadingProgress();
        Globals.g_pServer = ServerConnect.GetServer();
        Globals.g_pChatServer = ServerConnect.GetChatServer();
        if (Globals.g_pServer == null)
        {
            return false;
        }

        SStartupInfo info = new SStartupInfo();
        info.clientDll = global::System.Environment.ProcessPath!;
        info.maxPlayers = STARTUP_MAX_PLAYERS;
        info.allowNewPlayers = true;
        info.allowPvp = true;
        info.multipleCharacters = true;
        info.iniPath = iniFile!;
        info.port = STARTUP_PORT;
        return Globals.g_pServer.Startup(info);
    }

    public static void ListServer_Disconnect()
    {
        if (!Intro_IsReturnPending())
        {
            Chat_Reset();
            if (Globals.g_pServer != null)
            {
                loginMgr.Logout();
                Globals.g_pServer.Shutdown();
                ServerConnect.Disconnect(Globals.g_pServer);
                Globals.g_pServer = null;
                Globals.g_pChatServer = null;
            }
            clientID = 0;
        }
        Player_ResetLists();
        CleanUpDatabases();
    }

    public static void ListServer_LoadSettings(CommandLine commandLine, string? file)
    {
        global::System.Guid guid = default;
        bool hasGuid = false;
        using INI_Reader ini = new INI_Reader();
        ini.open(file, false);
        while (ini.read_header())
        {
            if (ini.is_header(PRODUCT_NAME))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("local_server"))
                    {
                        string dll = localServerDll;
                        TStringCopy(ref dll, 32, ini.get_value_string());
                        localServerDll = dll;
                    }
                    else if (ini.is_value("AppGUID"))
                    {
                        ParseGUID(ini.get_value_string(), ref guid);
                        hasGuid = true;
                    }
                }
            }
            else if (ini.is_header("Login"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("name"))
                    {
                        loginMgr.accountName = ini.get_value_wstring()!;
                    }
                    else if (ini.is_value("pwd"))
                    {
                        loginMgr.password = ini.get_value_wstring()!;
                    }
                    else if (ini.is_value("char"))
                    {
                        loginMgr.SetCharacterName(ini.get_value_wstring());
                    }
                }
            }
        }
        if (hasGuid)
        {
            loginMgr.SetApplicationGUID(ref guid);
        }
    }

    public static void HandleConnectError(int error)
    {
        connectErrorCode = error;
    }

    public static bool ListServer_Join(string? iniFile)
    {
        RefreshLoadingProgress();
        Player_Reset();
        if (ListServer_Connect(iniFile))
        {
            switch (loginMgr.JoinServer(true))
            {
                case ANSWER_RECEIVED:
                    return true;
                case ANSWER_SESSION_FULL:
                    NN_GeneralDialogs_ShowError(0x73E, true, null);
                    break;
                case ANSWER_INVALID_PASSWORD:
                    NN_GeneralDialogs_ShowError(0x73F, true, null);
                    break;
                default:
                    if (!serverConnectionLost)
                    {
                        NN_GeneralDialogs_ShowError(0x73D, true, null);
                    }
                    break;
            }
        }
        ListServer_Disconnect();
        return false;
    }

    public static bool ListServer_Login()
    {
        if (Globals.g_pServer == null)
        {
            return false;
        }

        int result;
        if (SinglePlayer())
        {
            loginMgr.newPlayer = false;
            result = loginMgr.Login();
            if (result != ANSWER_RECEIVED && loginMgr.loginResponse == LoginMgr_h.LOGIN_NO_PLAYER)
            {
                loginMgr.newPlayer = true;
                result = loginMgr.Login();
            }
        }
        else
        {
            result = loginMgr.Login();
        }

        if (result == ANSWER_RECEIVED)
        {
            Chat_Reset();
            return true;
        }

        if (result != ANSWER_CANCELLED)
        {
            switch (loginMgr.loginResponse)
            {
                case LoginMgr_h.LOGIN_BANNED:
                    NN_GeneralDialogs_ShowError(0x742, true, null);
                    break;
                case LoginMgr_h.LOGIN_IN_USE:
                    NN_GeneralDialogs_ShowError(0x753, true, null);
                    break;
                case LoginMgr_h.LOGIN_LOCKED:
                    NN_GeneralDialogs_ShowError(0x743, true, null);
                    break;
                default:
                    if (!serverConnectionLost)
                    {
                        NN_GeneralDialogs_ShowError(0x739, true, null);
                    }
                    break;
            }
        }
        ListServer_Disconnect();
        return false;
    }

    public static bool ListServer_JoinAndLogin(string? iniFile)
    {
        if (ListServer_Join(iniFile))
        {
            return ListServer_Login();
        }
        return false;
    }
}

internal static partial class ListServer_cpp
{
    internal static string localServerDll { get; set => field = Text.Fit(value, 31); } = "Server.dll";
    internal const int STARTUP_MAX_PLAYERS = 1;
    internal const int STARTUP_PORT = 14041;
}
