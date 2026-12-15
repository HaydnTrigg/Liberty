using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Network;
using Liberty.Client.Screens;

namespace Liberty.Client;

public static class ClientMain
{
    public static int WinMain(nint instance, string commandLineText)
    {
        int result = 1;
        result = Run(instance, commandLineText);
        return result;
    }

    public static bool InIntro()
    {
        return CurrentEnvironment != null && CurrentEnvironment.GetKind() == GameEnvironmentKind.Intro;
    }

    public static bool PumpMessages(ref int exitCode)
    {
        return global::Liberty.Platform.MessagePump.Pump(out exitCode);
    }

    public static void RequestReturnToIntro()
    {
        ReturnToIntro = true;
    }

    public static bool IsReturningToIntro()
    {
        return ReturnToIntro;
    }

    public static void SetCharacter(in CharacterId id, bool skipAutosave)
    {
        if (id.IsValid())
        {
            s_pendingState = GameState.Character;
            s_characterId = id;
            if (skipAutosave)
            {
                Server.CharacterSkipAutosave(Player.ClientId);
            }
        }
    }

    internal static GameState GetInitialState()
    {
        bool named = LoginManager.Instance.GetAccountName().Length != 0 && LoginManager.Instance.CharacterName.Length != 0;
        if (!named || !(GameMode.IsSinglePlayer() || LoginManager.IsServerValid(LoginManager.Instance.Server)))
        {
            return GameState.Intro;
        }

        if (ListServer.JoinAndLogin(ClientConfig.Current.IniFile) && LoginManager.Instance.RequestCharacters() != WaitResult.None &&
            LoginManager.Instance.SelectNamedCharacter())
        {
            return Player.IsDocked() ? GameState.Base : GameState.Space;
        }

        GameLog.Error(Product.EnvironmentError);
        return GameState.Quit;
    }

    internal static void Shutdown()
    {
        LoadingScreen.Destroy();
        if (CurrentEnvironment != null)
        {
            CurrentEnvironment.Leave();
            CurrentEnvironment = null;
        }
        ListServer.Disconnect();
        LoginManager.Instance.Reset();
        Intro.Get().Shutdown();
        Gameflow.Get().Shutdown();
        Space.GetEnvironment().Shutdown();
        MissionBriefing.Get().Shutdown();
        CharacterScripts.ShutdownInstance();
        if (ToolTip.Window != null)
        {
            ToolTip.Window.OnClose();
            ToolTip.Window.Delete();
        }
        Rollover.Destroy();
        Chat.Shutdown();
        NeuroNet.Destroy();
        ButtonIcons.Unload();
        if (s_rootWindow != null)
        {
            WindowManager.Destroy(s_rootWindow);
        }

        WindowManager.Shutdown();
        InterfaceSound.Shutdown();
        Sound.Shutdown();
        DataConfig.Shutdown();
        GraphLibrary.Shutdown();
        EffectSystem.Shutdown();
        EffectSystem.ClearShapeFiles();
        UIScroll.FreeShapes();
        Font.Shutdown();
        Game.Common.RichTextLayout.Shutdown();
        DebrisType.Shutdown();
        EffectArchetype.Shutdown();
        VoiceProfile.Shutdown();
        ArchetypeClient.IniSound.Shutdown();
        DisplayManager.Shutdown(false);
        PerformanceOptions.Shutdown();
        if (Reputation.Vibe.Count() != 0)
        {
            GameLog.Warning($"{Reputation.Vibe.Count()} reputation entries left at shutdown");
        }
        ModelLibraryRegister.ReleaseAll();
        AlchemyLibraries.Shutdown();
        global::Liberty.Files.FileSystems.DataFolder.Close();
        DALibrary.Shutdown();
        LoginManager.Instance.Cleanup();
        IdMaker.Shutdown();
        StringCache.Shutdown();
    }

    internal static bool WindowMessage(nint window, uint message, long wordParameter, long longParameter, ref long result)
    {
        switch (message)
        {
            case WindowMessages.ImeCharacter:
                KeyMap.KeyMessage(WindowMessages.Character, wordParameter, longParameter);
                result = 0;
                return true;

            case WindowMessages.EraseBackground:
                if (DisplayManager.IsDeviceReady())
                {
                    result = 1;
                    return true;
                }
                break;

            case WindowMessages.ActivateApp:
                s_applicationActive = wordParameter == 1;
                s_applicationRunning = !GameMode.IsSinglePlayer() || (ClientConfig.Current.RunInactive && !ClientConfig.Current.Display.Fullscreen) || s_applicationActive;
                DisplayManager.Activate(s_applicationActive);
                if (!s_applicationActive && ClientConfig.Current.Display.Fullscreen)
                {
                    RenderHost.Pipeline.DestroyBuffers();
                }
                break;

            case WindowMessages.SystemKeyUp:
                result = 0;
                return true;

            case WindowMessages.NonClientHitTest:
                if (ClientConfig.Current.Display.Fullscreen)
                {
                    result = HitTestClient;
                    return true;
                }
                break;

            case WindowMessages.SystemCommand:
                switch (wordParameter)
                {
                    case ScreenSaveCommand:
                        result = 0;
                        return true;

                    case CloseCommand:
                        if (DisplayManager.IsInScene())
                        {
                            if (GeneralDialogs.GetError() == null && !GeneralDialogs.IsNetworkOperationOpen())
                            {
                                if (s_mainLoopRunning)
                                {
                                    NeuroNetExit.Open();
                                }
                                else
                                {
                                    s_quitRequested = true;
                                }
                            }
                            result = 0;
                            return true;
                        }
                        break;
                }
                break;
        }
        return false;
    }

    internal static GameEnvironment? SwitchEnvironment(GameState state, GameEnvironment? current)
    {
        GameEnvironment? environment = current;
        LoadingProgress.Refresh();
        switch (state)
        {
            case GameState.Character:
                LoadingScreen.SetClear(true);
                LoadingScreen.Show();
                if (environment != null)
                {
                    environment.Leave();
                }
                ListServer.Disconnect();
                if (ListServer.JoinAndLogin(ClientConfig.Current.IniFile) && LoginManager.Instance.RequestCharacters() != WaitResult.None)
                {
                    if (!LoginManager.Instance.SelectCharacter(s_characterId))
                    {
                        GameLog.Warning($"Selection of character id {s_characterId.FileName} failed");
                        ReturnToIntro = true;
                    }
                    else if (Player.IsDocked())
                    {
                        environment = Gameflow.Get();
                        if (!environment.Enter(true))
                        {
                            environment = null;
                        }
                    }
                    else
                    {
                        environment = Space.GetEnvironment();
                        if (!environment.Enter(false))
                        {
                            environment = null;
                        }
                    }
                }
                break;

            case GameState.Briefing:
                LoadingScreen.SetClear(true);
                LoadingScreen.Show();
                if (environment != null)
                {
                    environment.Leave();
                }
                environment = MissionBriefing.Get();
                if (!environment.Enter(false))
                {
                    environment = null;
                }
                break;

            case GameState.Space:
                LoadingScreen.SetClear(true);
                LoadingScreen.Show();
                if (environment != null)
                {
                    environment.Leave();
                }
                environment = Space.GetEnvironment();
                if (!environment.Enter(false))
                {
                    environment = null;
                }
                break;

            case GameState.Base:
            {
                LoadingScreen.SetClear(true);
                LoadingScreen.Show();
                bool fromIntro = true;
                if (WindowManager.Find("NN_Preferences") == null)
                {
                    WindowManager.NeuroNetDialogOpen = false;
                }
                if (environment != null)
                {
                    if (environment.GetKind() != GameEnvironmentKind.Intro)
                    {
                        fromIntro = false;
                    }
                    environment.Leave();
                }
                environment = Gameflow.Get();
                if (!environment.Enter(fromIntro))
                {
                    environment = null;
                }
                break;
            }

            case GameState.Intro:
                if (environment != null)
                {
                    environment.Leave();
                }
                environment = Intro.Get();
                environment.Enter(false);
                break;

            case GameState.RefreshBase:
                break;

            case GameState.Quit:
                if (environment != null)
                {
                    environment.Leave();
                }
                environment = null;
                global::Liberty.Platform.Interop.User32.PostQuitMessage(0);
                break;
        }
        LoadingProgress.Refresh();
        return environment;
    }

    internal static void Update(double elapsed)
    {
        GameState state = GameState.None;
        if (!FrameTiming.IsGameSuspended())
        {
            Timing.UpdateGlobalTime(elapsed);
        }

        bool serverChanged = false;
        if (s_lastServer != s_server)
        {
            serverChanged = true;
            s_lastServer = s_server;
        }

        if (!ReturnToIntro && !GameMode.IsSinglePlayer() && ServerConnectionLost)
        {
            if (ServerConnected)
            {
                GeneralDialogs.ShowError(ConnectionLostTextId, false);
            }
            ServerConnectionLost = false;
            ServerConnected = false;
            ListServer.Disconnect();
            if (!Intro.InServerSelect())
            {
                Intro.SetReturnMode(IntroReturnMode.ServerList);
                ReturnToIntro = true;
            }
        }

        WindowManager.Update(elapsed);
        if (HasServer && !FrameTiming.IsGameSuspended())
        {
            Server.Update();
            Server.ElapseTime((float)elapsed);
        }

        if (serverChanged && !HasServer && CurrentEnvironment != Intro.Get())
        {
            if (!GameMode.IsSinglePlayer())
            {
                Intro.SetReturnMode(IntroReturnMode.ServerList);
            }
            ReturnToIntro = true;
        }
        else if (CurrentEnvironment != null && !ReturnToIntro)
        {
            state = CurrentEnvironment.Update((float)elapsed);
        }

        if (ReturnToIntro)
        {
            state = GameState.Intro;
            ReturnToIntro = false;
        }
        if (s_pendingState != GameState.None)
        {
            state = s_pendingState;
            s_pendingState = GameState.None;
        }
        if (state != GameState.None)
        {
            CurrentEnvironment = SwitchEnvironment(state, CurrentEnvironment);
        }
        if (CurrentEnvironment == null)
        {
            global::Liberty.Platform.Interop.User32.PostQuitMessage(0);
        }
    }

    internal static void ParseOptions(CommandLine commandLine)
    {
        for (uint wordIndex = 0; wordIndex < commandLine.Count; wordIndex++)
        {
            string word = commandLine.Words[wordIndex];
            if (!word.StartsWith('+') && !word.StartsWith('-'))
            {
                continue;
            }

            if (string.Equals(word, "--no-sound", StringComparison.OrdinalIgnoreCase))
            {
                global::Liberty.Audio.SoundManager.Muted = true;
                continue;
            }

            string value = word.Length >= 2 ? word.Substring(2) : "";
            switch (word.Length >= 2 ? word[1] : '\0')
            {
                case 'G':
                case 'g':
                    ZeroDifficultyScale = true;
                    break;
                case 'P':
                case 'p':
                {
                    int port = LeadingNumber.Integer(value);
                    if (port != 0)
                    {
                        SessionClient.SetSourcePort((uint)port);
                    }
                    break;
                }
                case 'S':
                case 's':
                    LoginManager.Instance.AddServerAddress(value);
                    break;
            }
        }
    }

    internal static uint MakeVersion(uint major, uint minor, uint build)
    {
        return (((major << 8) | (minor & 0xFF)) << 16) | (build & 0xFFFF);
    }

    private static string FolderOf(string path) =>
        Path.GetDirectoryName(path) ?? throw new InvalidOperationException($"The path {path} names no folder.");

    internal static int Run(nint instance, string commandLineText)
    {
        int result = 1;
        string exePath = Require(Environment.ProcessPath);
        Directory.SetCurrentDirectory(FolderOf(exePath));

        if (!Path.Exists("..\\DATA\\CHARACTERS\\ANIMATIONS\\FACIALMALE.ANM"))
        {
            try
            {
                Process.Start(new ProcessStartInfo("FLServer.exe") { UseShellExecute = false })?.Dispose();
            }
            catch (Win32Exception)
            {
            }
            return 1;
        }

        ExeModule = instance;
        RichText.AddTextModule("Text\\Resources.txt");

        FileVersionInfo version = FileVersionInfo.GetVersionInfo(exePath);
        bool versioned = version.FileVersion != null || version.ProductVersion != null || version.ProductMajorPart != 0 ||
            version.ProductMinorPart != 0 || version.ProductBuildPart != 0 || version.ProductPrivatePart != 0;
        ClientVersion = versioned
            ? MakeVersion((uint)version.ProductMajorPart, (uint)version.ProductMinorPart, (uint)version.ProductPrivatePart)
            : MakeVersion(1, 0, 11);

        CommandLine commandLine = new();
        commandLine.Parse(commandLineText);
        ParseOptions(commandLine);
        ClientConfig.Current.Load(commandLine);
        ListServer.LoadSettings(ClientConfig.Current.IniFile);

        MainWindow = global::Liberty.Platform.GameWindow.Create(global::Liberty.Platform.Interop.User32.LoadIconW(ExeModule, GameIconId),
            ClientConfig.Current.Display.Fullscreen, (int)ClientConfig.Current.Display.Width, (int)ClientConfig.Current.Display.Height,
            s_windowHandlers).Handle;
        global::Liberty.Platform.Cursor.Show(false);

        if (Startup(commandLine))
        {
            s_mainLoopRunning = true;
            if (s_quitRequested)
            {
                NeuroNetExit.Open();
            }
            CurrentEnvironment = SwitchEnvironment(GetInitialState(), null);
            KeyMap.ActivateMap("IDR_ALWAYS_PRESENT");
            for (;;)
            {
                FrameTiming.Update();
                double elapsed = FrameTiming.GetDelta();
                if (!PumpMessages(ref result))
                {
                    break;
                }
                if (s_applicationRunning)
                {
                    Update(elapsed);
                }
            }
        }
        Shutdown();
        return result;
    }

    internal static bool KeyMessage(nint window, uint message, long wordParameter, long longParameter)
    {
        return KeyMap.KeyMessage(message, wordParameter, longParameter);
    }

    internal static void BeforePump()
    {
        Mouse.HandleEvents();
    }

    internal static bool GetMachineWarnings(StringBuilder text)
    {
        global::Liberty.Platform.MemoryStatus status = global::Liberty.Platform.Platform.GetMemoryStatus();
        int physicalMegabytes = (int)(status.TotalPhysical >> 20);
        int availableVirtualMegabytes = (int)(status.AvailableVirtual >> 20);
        string buffer = "";
        if (physicalMegabytes < MinPhysicalMegabytes)
        {
            if (!ClientConfig.Current.SkipMachineWarnings)
            {
                LoadText(LowMemoryTextId, ref buffer, 256);
                text.Append(buffer);
                text.Append("\n\n");
            }
        }
        else if (availableVirtualMegabytes < MinVirtualMegabytes)
        {
            LoadText(LowVirtualMemoryTextId, ref buffer, 256);
            text.Append(buffer);
            text.Append("\n\n");
        }

        if (!ClientConfig.Current.SkipMachineWarnings)
        {
            uint level = 0;
            RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceSupportLevel, out level);
            if (level != 0)
            {
                StringId[] supportLevelTextIds = [StringId.None, (StringId)0xCD, (StringId)0xCE, (StringId)0xCF];
                LoadText(supportLevelTextIds[level], ref buffer, 256);
                text.Append(buffer);
                text.Append("\n\n");
            }
        }
        return text.Length != 0;
    }

    internal static bool MachineWarningDialog(nint dialog, uint message, nuint wordParameter, string warningText)
    {
        string text = "";
        switch (message)
        {
            case WindowMessages.Command:
            {
                nint @checked = global::Liberty.Platform.Interop.User32.SendMessageW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, ShowWarningsControlId), ButtonGetCheck, 0, 0);
                switch (wordParameter)
                {
                    case OkButtonId:
                    case YesButtonId:
                        ClientConfig.Current.SkipMachineWarnings = @checked == ButtonUnchecked;
                        global::Liberty.Platform.Interop.User32.EndDialog(dialog, OkButtonId);
                        return true;
                    case CancelButtonId:
                    case NoButtonId:
                        global::Liberty.Platform.Interop.User32.EndDialog(dialog, CancelButtonId);
                        return true;
                }
                break;
            }

            case WindowMessages.InitializeDialog:
            {
                LoadText(WarningCaptionTextId, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(dialog, text);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, WarningsTextControlId), warningText);

                nint item = global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, ShowWarningsControlId);
                LoadText(ShowWarningsTextId, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(item, text);
                global::Liberty.Platform.Interop.User32.SendMessageW(item, ButtonSetCheck,
                    (nuint)(!ClientConfig.Current.SkipMachineWarnings ? 1 : 0), 0);
                global::Liberty.Platform.Interop.User32.EnableWindow(item, !ClientConfig.Current.SkipMachineWarnings);

                LoadText(ShowWarningsNoteTextId, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, ShowWarningsNoteControlId), text);
                LoadText(ResourceStrings.IdsYes, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, YesButtonId), text);
                LoadText(ResourceStrings.IdsNo, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, NoButtonId), text);
                return true;
            }
        }
        return false;
    }

    internal static bool MachineWarnings(nint window)
    {
        StringBuilder warnings = new();
        if (!GetMachineWarnings(warnings))
        {
            return true;
        }

        global::Liberty.Platform.Cursor.Show(true);
        nint answer = global::Liberty.Platform.Dialog.Run(ExeModule, s_machineWarningsTemplate, window,
            (dialog, message, wordParameter) => MachineWarningDialog(dialog, message, wordParameter, warnings.ToString()));
        global::Liberty.Platform.Cursor.Show(false);
        return answer == 1;
    }

    internal static void FatalError(StringId id, string? text)
    {
        string caption = "";
        string message = "";
        if (ResourceStrings.Load(FatalCaptionTextId, ref caption, 256) == 0)
        {
            caption = Product.FatalCaption;
        }
        FormatError(ref message, 4096, id, Product.FatalMessage, text);
        DisplayManager.Shutdown(true);
        global::Liberty.Platform.Cursor.Show(true);
        global::Liberty.Platform.Interop.User32.MessageBoxW(MainWindow, message, caption,
            MessageBoxSetForeground | MessageBoxIconExclamation);
        global::System.Environment.Exit(1);
    }

    internal static bool CriticalWarning(StringId id, string? text)
    {
        string caption = "";
        string message = "";
        if (ResourceStrings.Load(WarningCaptionTextId, ref caption, 256) == 0)
        {
            caption = Product.WarningCaption;
        }
        FormatError(ref message, 4096, id, Product.WarningMessage, text);

        global::Liberty.Platform.Cursor.Show(true);
        if (global::Liberty.Platform.Interop.User32.MessageBoxW(MainWindow, message, caption,
            MessageBoxSetForeground | MessageBoxIconQuestion | MessageBoxYesNo) != YesButtonId)
        {
            DisplayManager.Shutdown(true);
            global::System.Environment.Exit(1);
        }
        global::Liberty.Platform.Cursor.Show(false);
        return true;
    }

    internal static void LoadData(string file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            return;
        }

        string path = "";
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Data"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("fonts"))
                    {
                        Font.ReadFile(ini.GetValueString(), global::Liberty.Files.FileSystems.DataFolder.Files);
                    }
                    else if (ini.IsValue("rich_fonts"))
                    {
                        RichText.LoadFonts(ini.GetValueString(), global::Liberty.Files.FileSystems.DataFolder.Files);
                    }
                    else if (ini.IsValue("sounds"))
                    {
                        GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                        ArchetypeClient.IniSound.LoadFile(path, false);
                    }
                    else if (ini.IsValue("voices"))
                    {
                        GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                        VoiceProfile.LoadFile(path);
                    }
                    else if (ini.IsValue("effects"))
                    {
                        GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                        EffectArchetype.Load(path, false);
                    }
                    else if (ini.IsValue("effect_shapes"))
                    {
                        GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                        EffectSystem.AddShapeFile(path);
                    }
                    else if (ini.IsValue("debris"))
                    {
                        GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                        DebrisType.Load(path, false);
                    }
                    else if (ini.IsValue("intro"))
                    {
                        string intro = "";
                        GamePaths.GetFileSystemPath(ref intro, ini.GetValueString(), global::Liberty.Files.FileSystems.DataFolder.Files);
                        Intro.LoadIni(intro);
                    }
                    else if (ini.IsValue("HUD"))
                    {
                        GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                        Hud.SetFile(path);
                    }
                    else if (ini.IsValue("igraph"))
                    {
                        GamePaths.GetFileSystemPath(ref path, ini.GetValueString(), null);
                        GraphLibrary.Load(path);
                    }
                }
            }
            else if (ini.IsHeader("Resources"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("Text"))
                    {
                        RichText.AddTextModule(ini.GetValueString());
                    }
                }
            }
        }
        GamePaths.GetFileSystemPath(ref path, "audio\\SoundCFG.ini", null);
        Sound.ReadConfig(path);
    }

    internal static bool Startup(CommandLine commandLine)
    {
        int exitCode = 0;
        if (!DALibrary.Startup())
        {
            return false;
        }
        global::Liberty.Files.FileSystems.DataFolder.Open(ClientConfig.Current.DataPath);
        if (!PumpMessages(ref exitCode))
        {
            return false;
        }

        if (global::Liberty.Files.FileSystems.DataFolder.Files == null)
        {
            GameLog.Error($"could not find DATA directory ({ClientConfig.Current.DataPath})");
            return false;
        }
        if (!EngineHost.HasHardpoint)
        {
            return MissingComponent("EngineHost.Hardpoint");
        }
        if (RenderHost.FindTextures() == null)
        {
            return MissingComponent("RenderHost.Textures");
        }
        if (!RenderHost.Started)
        {
            return MissingComponent("RenderHost.Pipeline");
        }
        if (RenderHost.Alchemy == null)
        {
            MissingComponent("RenderHost.Alchemy");
        }
        if (!PumpMessages(ref exitCode))
        {
            return false;
        }

        Timing.Initialize();
        if (!DisplayManager.Startup())
        {
            FatalError(NoDirectXTextId, null);
        }

        DisplayMode mode = new();
        mode.Fullscreen = true;
        bool loaded = PerformanceOptions.Load("PerfOptions.ini", mode);
        if (!MachineWarnings(MainWindow))
        {
            return false;
        }
        mode.Parse(commandLine);
        if (!DisplayManager.Initialize(MainWindow, mode, mode.Fullscreen))
        {
            FatalError(No3DCardTextId, null);
        }
        if (!loaded)
        {
            NeuroNetPreferences.ApplyDefaults();
            PerformanceOptions.ApplyAll();
        }
        PerformanceOptions.Save("PerfOptions.ini");
        if (RenderHost.Alchemy != null)
        {
            RenderHost.Alchemy.CreateVertexBuffer();
        }

        foreach (string movie in ClientConfig.Current.MovieFiles)
        {
            if (movie.Length == 0 || s_quitRequested)
            {
                continue;
            }
            if (!PlayMovie($"{ClientConfig.Current.DataPath}\\{movie}"))
            {
                return false;
            }
        }

        string file;
        if (ClientConfig.Current.Display.Width >= 1280)
        {
            file = ClientConfig.Current.Display.ColorBpp == 32 ? "../Data/Interface/Intro/images/startupscreen_1280.tga" :
                "../Data/Interface/Intro/images/startupscreen_1280_16.bmp";
        }
        else
        {
            file = ClientConfig.Current.Display.ColorBpp == 32 ? "../Data/Interface/Intro/images/startupscreen.tga" :
                "../Data/Interface/Intro/images/startupscreen_16.bmp";
        }
        LoadingScreen.Register();
        LoadingScreen.SetImage(file);
        LoadingScreen.Show();
        DrawStartupScreen(file);
        LoadingProgress.Refresh();
        if (!PumpMessages(ref exitCode))
        {
            return false;
        }

        LoadingProgress.Refresh();
        GameRandom.Seed(Environment.TickCount);
        if (NicknameId.Create(Product.Name) == 0)
        {
            GameLog.Error("Failed to make the client's nickname id: there is no IdMaker instance.");
            return false;
        }
        LoadingProgress.Refresh();

        DataConfigPump pump = new();
        if (!DataConfig.Startup(ClientConfig.Current.IniFile, ArchetypeClient.Factory.Instance, pump))
        {
            return false;
        }
        LoadingProgress.Refresh();
        if (!PumpMessages(ref exitCode))
        {
            return false;
        }

        Chat.RegisterStyles();
        LoadData(ClientConfig.Current.IniFile);
        if (!PumpMessages(ref exitCode))
        {
            return false;
        }

        LoadingProgress.Refresh();
        WindowManager.Initialize((int)ClientConfig.Current.Display.Width, (int)ClientConfig.Current.Display.Height);
        InterfaceSound.Startup();
        s_rootWindow = WindowManager.CreateWindow("WinDebug", "WinDebug", null, null);
        if (!PumpMessages(ref exitCode))
        {
            return false;
        }
        Intro.Get().Init();
        if (!PumpMessages(ref exitCode))
        {
            return false;
        }
        Space.GetEnvironment().Init();
        if (!PumpMessages(ref exitCode))
        {
            return false;
        }
        Gameflow.Get().Init();
        MissionBriefing.Get().Init();
        Game.Common.RichTextLayout.Initialize(DisplayManager.ScreenHeight);
        Game.Common.RichTextLayout.ReinitializeFonts();
        GdiTextContext.SetImageRoot(ClientConfig.Current.DataPath);
        Chat.Startup();
        WindowManager.CreateWindow("ToolTip", "ToolTip", null, null);
        WindowManager.CreateWindow("Rollover", "Rollover", null, null);
        LoadingProgress.Refresh();
        EffectSystem.LoadShapes();
        LoadingProgress.Refresh();
        FrameTiming.Update();
        LoadingScreen.Start();
        return true;
    }

    internal static readonly global::Liberty.Platform.WindowHandlers s_windowHandlers =
        new(WindowMessage, KeyMessage, BeforePump);

    internal static void LoadText(StringId textId, ref string buffer, int maxLength)
    {
        if (ResourceStrings.Load(textId, ref buffer, maxLength) == 0)
        {
            buffer = "";
        }
    }

    internal static void FormatError(ref string message, int size, StringId id, string fallback, string? text)
    {
        if (ResourceStrings.Load(id, ref message, size) == 0)
        {
            message = fallback;
        }
        if (text != null)
        {
            message += "\n\n";
            int length = message.Length;
            message += text[..Math.Clamp(size - length - 1, 0, text.Length)];
        }
    }

    internal static bool MissingComponent(string? name)
    {
        GameLog.Error($"missing component ({name})");
        return false;
    }

    internal static void DrawStartupScreen(string file)
    {
        Image image = new();
        OpenGl.SetViewportToCamera(null);
        OpenGl.ClearColor(0.0f, 0.0f, 0.0f, 1.0f);
        if (image.Load(file))
        {
            for (int bufferIndex = 0; bufferIndex < 2; bufferIndex++)
            {
                if (DisplayManager.BeginScene())
                {
                    OpenGl.Clear(color: true, depth: true);
                    image.Draw();
                    DisplayManager.EndScene();
                    DisplayManager.SwapBuffers();
                }
            }
        }
        image.Release();
        image.Delete();
    }

    internal static bool PlayMovie(string path)
    {
        global::Liberty.Video.MoviePlayer? movie = global::Liberty.Video.MoviePlayer.Open(path);
        MoviePicture picture = new();
        global::Liberty.Video.VideoFrame frame = default;
        int shownFrameNumber = 0;
        int exitCode = 0;
        bool running = true;
        while (movie != null && !s_quitRequested && movie.Update(ref frame))
        {
            if (frame.Number != shownFrameNumber)
            {
                shownFrameNumber = frame.Number;
                picture.Show(frame);
            }
            if (!PumpMessages(ref exitCode))
            {
                running = false;
                break;
            }
        }
        movie?.Dispose();
        picture.Delete();
        return running;
    }

    public class ApplicationHandler : Event.IHandler
    {
        public ApplicationHandler()
        {
            ((Event.IHandler)this).Add(UserCommand.ExitGame);
            ((Event.IHandler)this).Add(UserCommand.Pause);
            ((Event.IHandler)this).Add(UserCommand.Reset);
            ((Event.IHandler)this).Add(UserCommand.Fullscreen);
            ((Event.IHandler)this).Add(UserCommand.ScreenShot);
        }

        public virtual bool Handle(UserCommand @event)
        {
            switch (@event)
            {
                case UserCommand.ExitGame:
                    ReturnToIntro = true;
                    return true;
                case UserCommand.Pause:
                    NeuroNetPause.Open();
                    return true;
                case UserCommand.ScreenShot:
                    DisplayManager.SaveScreenShot();
                    return true;
                case UserCommand.Reset:
                    return true;
            }
            return false;
        }
    }

    public class DataConfigPump : DataConfig.ProgressCallback
    {
        public override bool Progress()
        {
            int exitCode = 0;
            return PumpMessages(ref exitCode);
        }
    }

    private const int HitTestClient = 1;
    private const int ScreenSaveCommand = 0xF140;
    private const int CloseCommand = 0xF060;
    private const int OkButtonId = 1;
    private const int CancelButtonId = 2;
    private const int YesButtonId = 6;
    private const int NoButtonId = 7;
    private const uint ButtonGetCheck = 0x00F0;
    private const uint ButtonSetCheck = 0x00F1;
    private const int ButtonUnchecked = 0;
    private const uint ButtonAutoCheckBox = 0x0003;
    private const uint ButtonLeft = 0x0100;
    private const uint WindowTabStop = 0x00010000;
    private const uint MessageBoxYesNo = 0x00000004;
    private const uint MessageBoxIconQuestion = 0x00000020;
    private const uint MessageBoxIconExclamation = 0x00000030;
    private const uint MessageBoxSetForeground = 0x00010000;
    internal const StringId LowMemoryTextId = (StringId)0xCB;
    internal const StringId LowVirtualMemoryTextId = (StringId)0xD6;
    internal const StringId FatalCaptionTextId = (StringId)0xD1;
    internal const StringId WarningCaptionTextId = (StringId)0xD2;
    internal const StringId No3DCardTextId = (StringId)0xC9;
    internal const StringId NoDirectXTextId = (StringId)0xD7;
    internal const StringId ShowWarningsTextId = (StringId)0x86;
    internal const StringId ShowWarningsNoteTextId = (StringId)0x87;
    internal const StringId ConnectionLostTextId = (StringId)0x737;
    internal const StringId FileOpenFailedTextId = (StringId)200;
    internal const int WarningsTextControlId = 0x83;
    internal const int ShowWarningsControlId = 0x84;
    internal const int ShowWarningsNoteControlId = 0x85;
    internal static readonly byte[] s_machineWarningsTemplate = new global::Liberty.Platform.DialogTemplate(
            global::Liberty.Platform.DialogTemplate.ModalStyle, 0, 0, 257, 159, "Dialog", 8, "MS Sans Serif")
        .DefaultPushButton("&Yes", YesButtonId, 67, 115, 50, 14)
        .PushButton("&No", NoButtonId, 140, 115, 50, 14)
        .Button("Perform this check every time the application runs?", ShowWarningsControlId,
            ButtonAutoCheckBox | ButtonLeft | WindowTabStop, 7, 136, 177, 17)
        .LeftText("Would you like to continue?", ShowWarningsNoteControlId, 84, 98, 89, 8)
        .LeftText("Static", WarningsTextControlId, 7, 8, 243, 83)
        .ToArray();
    internal const int GameIconId = 32512;
    internal const int MinPhysicalMegabytes = 120;
    internal const int MinVirtualMegabytes = 400;
    private static IServer? s_server;
    internal static IServer? s_lastServer;
    internal static Window3D? s_rootWindow;
    internal static GameState s_pendingState = GameState.None;
    internal static bool s_mainLoopRunning = false;
    internal static bool s_quitRequested = false;
    internal static CharacterId s_characterId = new();
    internal static bool s_applicationRunning = true;
    internal static bool s_applicationActive = true;
    public static nint MainWindow;
    public static nint ExeModule;
    public static GameEnvironment? CurrentEnvironment;
    public static uint ClientVersion = 0;
    public static bool ZeroDifficultyScale = false;
    public static bool ServerConnected = false;
    public static bool ServerConnectionLost = false;
    public static bool ReturnToIntro = false;
    [AllowNull]
    public static IServer Server
    {
        get => s_server ?? throw new InvalidOperationException("The client has no server.");
        set => s_server = value;
    }

    public static bool HasServer => s_server != null;
    public static IChatServer? ChatServer;
}
