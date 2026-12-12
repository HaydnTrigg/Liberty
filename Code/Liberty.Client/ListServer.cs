using Liberty.Client.Interface;
using Liberty.Client.Network;
using Liberty.Client.Screens;

namespace Liberty.Client;

public static class ListServer
{
    private const uint ErrorNoConnection = 0x73D;
    private const uint ErrorSessionFull = 0x73E;
    private const uint ErrorInvalidPassword = 0x73F;
    private const uint ErrorAccountNotValid = 0x739;
    private const uint ErrorBanned = 0x742;
    private const uint ErrorAccountLocked = 0x743;
    private const uint ErrorAccountInUse = 0x753;

    public static bool Connect(string? iniFile)
    {
        LoadingProgress.Refresh();
        Disconnect();
        LoadingProgress.Refresh();
        if (GameMode.IsSinglePlayer())
        {
            ServerConnect.Connect(s_localServerDll);
            GameMode.SetMultiplayer(false);
        }
        else
        {
            ServerConnect.Connect("RemoteServer.dll");
            GameMode.SetMultiplayer(true);
        }
        LoadingProgress.Refresh();
        ClientMain.Server = ServerConnect.GetServer();
        ClientMain.ChatServer = ServerConnect.GetChatServer();
        if (ClientMain.Server == null)
        {
            return false;
        }

        ServerStartupInfo startup = new ServerStartupInfo();
        startup.Client = GameClient.Instance;
        startup.ChatClient = GameClient.Instance;
        startup.MaxPlayers = StartupMaxPlayers;
        startup.AllowNewPlayers = true;
        startup.AllowPvp = true;
        startup.MultipleCharacters = true;
        startup.IniPath = iniFile!;
        startup.Port = StartupPort;
        return ClientMain.Server.Startup(startup);
    }

    public static void Disconnect()
    {
        if (!Intro.IsReturnPending())
        {
            Chat.Reset();
            if (ClientMain.Server != null)
            {
                LoginManager.Instance.Logout();
                ClientMain.Server.Shutdown();
                ServerConnect.Disconnect();
                ClientMain.Server = null;
                ClientMain.ChatServer = null;
            }
            Player.ClientId = 0;
        }
        Player.ResetLists();
        Reputation.FreeDynamicVibes();
    }

    public static bool Join(string? iniFile)
    {
        LoadingProgress.Refresh();
        Player.Reset();
        if (Connect(iniFile))
        {
            switch (LoginManager.Instance.JoinServer(true))
            {
                case WaitResult.Received:
                    return true;
                case WaitResult.SessionFull:
                    GeneralDialogs.ShowError(ErrorSessionFull, true);
                    break;
                case WaitResult.InvalidPassword:
                    GeneralDialogs.ShowError(ErrorInvalidPassword, true);
                    break;
                default:
                    if (!ClientMain.ServerConnectionLost)
                    {
                        GeneralDialogs.ShowError(ErrorNoConnection, true);
                    }
                    break;
            }
        }
        Disconnect();
        return false;
    }

    public static bool JoinAndLogin(string? iniFile)
    {
        if (Join(iniFile))
        {
            return Login();
        }
        return false;
    }

    public static void LoadSettings(string? file)
    {
        global::System.Guid guid = default;
        bool hasGuid = false;
        IniFileReader ini = new IniFileReader();
        ini.Open(file);
        while (ini.ReadHeader())
        {
            if (ini.IsHeader(Product.Name))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("local_server"))
                    {
                        string dll = s_localServerDll;
                        TextConversions.CopyTruncated(ref dll, LocalServerDllSize, ini.GetValueString());
                        s_localServerDll = dll;
                    }
                    else if (ini.IsValue("AppGUID"))
                    {
                        IniText.ParseGuid(ini.GetValueString(), ref guid);
                        hasGuid = true;
                    }
                }
            }
            else if (ini.IsHeader("Login"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("name"))
                    {
                        LoginManager.Instance.AccountName = ini.GetValueWstring()!;
                    }
                    else if (ini.IsValue("char"))
                    {
                        LoginManager.Instance.SetCharacterName(ini.GetValueWstring());
                    }
                }
            }
        }
        if (hasGuid)
        {
            LoginManager.Instance.SetApplicationGuid(ref guid);
        }
    }

    public static bool Login()
    {
        if (ClientMain.Server == null)
        {
            return false;
        }

        int result;
        if (GameMode.IsSinglePlayer())
        {
            LoginManager.Instance.NewPlayer = false;
            result = LoginManager.Instance.Login();
            if (result != WaitResult.Received && LoginManager.Instance.LoginResponse == LoginResponseCode.NoPlayer)
            {
                LoginManager.Instance.NewPlayer = true;
                result = LoginManager.Instance.Login();
            }
        }
        else
        {
            result = LoginManager.Instance.Login();
        }

        if (result == WaitResult.Received)
        {
            Chat.Reset();
            return true;
        }

        if (result != WaitResult.Cancelled)
        {
            switch (LoginManager.Instance.LoginResponse)
            {
                case LoginResponseCode.Banned:
                    GeneralDialogs.ShowError(ErrorBanned, true);
                    break;
                case LoginResponseCode.InUse:
                    GeneralDialogs.ShowError(ErrorAccountInUse, true);
                    break;
                case LoginResponseCode.Locked:
                    GeneralDialogs.ShowError(ErrorAccountLocked, true);
                    break;
                default:
                    if (!ClientMain.ServerConnectionLost)
                    {
                        GeneralDialogs.ShowError(ErrorAccountNotValid, true);
                    }
                    break;
            }
        }
        Disconnect();
        return false;
    }

    public static void HandleConnectError(int error)
    {
        LoginManager.ConnectErrorCode = error;
    }

    internal const int StartupMaxPlayers = 1;
    internal const int StartupPort = 14041;
    private const uint LocalServerDllSize = 32;
    internal static string s_localServerDll = "Server.dll";
}
