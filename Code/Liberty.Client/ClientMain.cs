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
using Liberty.Client.Test;
using Liberty.Files;
using Liberty.Files.Ini;
using Liberty.Platform.Interop;
using Liberty.Video;

namespace Liberty.Client;

public static class ClientMain
{
    public static int WinMain(nint instance, string commandLineText)
    {
        int result = 1;
        result = Run(instance, commandLineText);
        return result;
    }

    public static bool InIntro() => CurrentEnvironment != null && CurrentEnvironment.GetKind() == GameEnvironmentKind.Intro;

    public static bool PumpMessages() => Platform.GameWindow.Pump();

    public static void RequestReturnToIntro() => ReturnToIntro = true;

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
        if (TestDriver.BootIntoSave() is GameState testState)
        {
            return testState;
        }

        bool named = LoginManager.Instance.AccountName.Length != 0 && LoginManager.Instance.CharacterName.Length != 0;
        if (!named || !(GameMode.IsSinglePlayer() || LoginManager.IsServerValid(LoginManager.Instance.Server)))
        {
            return GameState.Intro;
        }

        if (ListServer.JoinAndLogin(ClientConfig.Current.IniFile) && LoginManager.Instance.RequestCharacters() != WaitResult.None &&
            LoginManager.Instance.SelectNamedCharacter())
        {
            return Player.IsDocked() ? GameState.Base : GameState.Space;
        }

        Log.Error(Product.EnvironmentError);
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
            Log.Warning($"{Reputation.Vibe.Count()} reputation entries left at shutdown");
        }
        ModelLibraryRegister.ReleaseAll();
        AlchemyLibraries.Shutdown();
        DataFolder.Close();
        DALibrary.Shutdown();
        LoginManager.Instance.Cleanup();
        IdMaker.Shutdown();
        StringCache.Shutdown();
    }

    internal static bool WindowMessage(Platform.WindowMessage message, nuint wParam, nint lParam, out nint result)
    {
        result = 0;
        switch (message)
        {
            case Platform.WindowMessage.EraseBackground:
                if (DisplayManager.IsDeviceReady)
                {
                    result = 1;
                    return true;
                }
                break;

            case Platform.WindowMessage.ActivateApp:
                s_applicationActive = wParam == 1;
                s_applicationRunning = !GameMode.IsSinglePlayer() || (ClientConfig.Current.RunInactive && !ClientConfig.Current.Display.Fullscreen) || s_applicationActive;
                DisplayManager.Activate(s_applicationActive);
                break;

            case Platform.WindowMessage.SystemKeyUp:
                return true;

            case Platform.WindowMessage.NonClientHitTest:
                if (ClientConfig.Current.Display.Fullscreen)
                {
                    result = HitTestClient;
                    return true;
                }
                break;

            case Platform.WindowMessage.SystemCommand:
                switch ((Platform.SystemCommand)wParam)
                {
                    case Platform.SystemCommand.ScreenSave:
                        return true;

                    case Platform.SystemCommand.Close:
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
                environment?.Leave();
                ListServer.Disconnect();
                if (ListServer.JoinAndLogin(ClientConfig.Current.IniFile) && LoginManager.Instance.RequestCharacters() != WaitResult.None)
                {
                    if (!LoginManager.Instance.SelectCharacter(s_characterId))
                    {
                        Log.Warning($"Selection of character id {s_characterId.FileName} failed");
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
                environment?.Leave();
                environment = MissionBriefing.Get();
                if (!environment.Enter(false))
                {
                    environment = null;
                }
                break;

            case GameState.Space:
                LoadingScreen.SetClear(true);
                LoadingScreen.Show();
                environment?.Leave();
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
                environment?.Leave();
                environment = Intro.Get();
                environment.Enter(false);
                break;

            case GameState.RefreshBase:
                break;

            case GameState.Quit:
                environment?.Leave();
                environment = null;
                User32.PostQuitMessage(0);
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
        Letterbox.Tick((float)FrameTiming.GetDelta());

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
            if (!Intro.InServerSelect)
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

        TestDriver.Update();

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
            User32.PostQuitMessage(0);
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
                Muted = true;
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
                    int port = Numbers.ParseClampedInt(value);
                    if (port != 0)
                    {
                        RemoteServer.RemoteGameServer.SourcePort = (ushort)port;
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

    internal static uint MakeVersion(uint major, uint minor, uint build) => (((major << 8) | (minor & 0xFF)) << 16) | (build & 0xFFFF);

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
        ClientVersion = MakeVersion((uint)version.ProductMajorPart, (uint)version.ProductMinorPart, (uint)version.ProductPrivatePart);

        CommandLine commandLine = new();
        commandLine.Parse(commandLineText);
        ParseOptions(commandLine);
        ClientConfig.Current.Load();
        ListServer.LoadSettings(ClientConfig.Current.IniFile);

        MainWindow = Platform.GameWindow.Create(User32.LoadIconW(ExeModule, GameIconId),
            ClientConfig.Current.Display.Fullscreen, (int)ClientConfig.Current.Display.Width, (int)ClientConfig.Current.Display.Height,
            WindowMessage, KeyMap.OnKey, BeforePump).Handle;
        Platform.Cursor.Show(false);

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
                if (!PumpMessages())
                {
                    result = Platform.GameWindow.ExitCode;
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

    internal static void BeforePump() => Mouse.HandleEvents();

    internal static void FatalError(StringId id, string? text)
    {
        string message = "";
        string caption = ResourceStrings.Load(FatalCaptionTextId, 256);
        if (caption.Length == 0)
        {
            caption = Product.FatalCaption;
        }
        FormatError(ref message, 4096, id, Product.FatalMessage, text);
        DisplayManager.Shutdown(true);
        Platform.Cursor.Show(true);
        Platform.MessageBox.Show(MainWindow, message, caption,
            Platform.MessageBoxStyle.SetForeground | Platform.MessageBoxStyle.IconExclamation);
        Environment.Exit(1);
    }

    internal static bool CriticalWarning(StringId id, string? text)
    {
        string message = "";
        string caption = ResourceStrings.Load(WarningCaptionTextId, 256);
        if (caption.Length == 0)
        {
            caption = Product.WarningCaption;
        }
        FormatError(ref message, 4096, id, Product.WarningMessage, text);

        Platform.Cursor.Show(true);
        if (Platform.MessageBox.Show(MainWindow, message, caption,
            Platform.MessageBoxStyle.SetForeground | Platform.MessageBoxStyle.IconQuestion | Platform.MessageBoxStyle.YesNo) != Platform.DialogResult.Yes)
        {
            DisplayManager.Shutdown(true);
            Environment.Exit(1);
        }
        Platform.Cursor.Show(false);
        return true;
    }

    internal static void LoadData(string file)
    {
        IniReader ini = new();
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
                        Font.ReadFile(ini.Value);
                    }
                    else if (ini.IsValue("rich_fonts"))
                    {
                        RichText.LoadFonts(ini.Value);
                    }
                    else if (ini.IsValue("sounds"))
                    {
                        path = DataFolder.Path(ini.Value);
                        ArchetypeClient.IniSound.LoadFile(path, false);
                    }
                    else if (ini.IsValue("voices"))
                    {
                        path = DataFolder.Path(ini.Value);
                        VoiceProfile.LoadFile(path);
                    }
                    else if (ini.IsValue("effects"))
                    {
                        path = DataFolder.Path(ini.Value);
                        EffectArchetype.Load(path, false);
                    }
                    else if (ini.IsValue("effect_shapes"))
                    {
                        path = DataFolder.Path(ini.Value);
                        EffectSystem.AddShapeFile(path);
                    }
                    else if (ini.IsValue("debris"))
                    {
                        path = DataFolder.Path(ini.Value);
                        DebrisType.Load(path, false);
                    }
                    else if (ini.IsValue("intro"))
                    {
                        string intro = DataFolder.Path(ini.Value);
                        Intro.LoadIni(intro);
                    }
                    else if (ini.IsValue("HUD"))
                    {
                        path = DataFolder.Path(ini.Value);
                        Hud.SetFile(path);
                    }
                    else if (ini.IsValue("igraph"))
                    {
                        path = DataFolder.Path(ini.Value);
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
                        RichText.AddTextModule(ini.Value);
                    }
                }
            }
        }
        path = DataFolder.Path("audio\\SoundCFG.ini");
        Sound.ReadConfig(path);
    }

    internal static bool Startup(CommandLine commandLine)
    {
        TestDriver.Start();
        if (!DALibrary.Startup())
        {
            return false;
        }
        DataFolder.Open(ClientConfig.Current.DataPath);
        if (!PumpMessages())
        {
            return false;
        }

        if (DataFolder.Root.Length == 0)
        {
            Log.Error($"could not find DATA directory ({ClientConfig.Current.DataPath})");
            return false;
        }
        if (!RenderHost.Started)
        {
            return MissingComponent("RenderHost.Pipeline");
        }
        if (!PumpMessages())
        {
            return false;
        }

        Timing.Initialize();

        DisplayMode mode = new();
        mode.Fullscreen = true;
        bool loaded = PerformanceOptions.Load("PerfOptions.ini", mode);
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
        foreach (string movie in ClientConfig.Current.MovieFiles)
        {
            if (movie.Length == 0 || s_quitRequested || TestDriver.SkipsMovies())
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
        if (!PumpMessages())
        {
            return false;
        }

        LoadingProgress.Refresh();
        GameRandom.Seed(Environment.TickCount);
        if (NicknameId.Create(Product.Name) == 0)
        {
            Log.Error("Failed to make the client's nickname id: there is no IdMaker instance.");
            return false;
        }
        LoadingProgress.Refresh();

        DataConfigPump pump = new();
        if (!DataConfig.Startup(ClientConfig.Current.IniFile, ArchetypeClient.Factory.Instance, pump))
        {
            return false;
        }
        LoadingProgress.Refresh();
        if (!PumpMessages())
        {
            return false;
        }

        Chat.RegisterStyles();
        LoadData(ClientConfig.Current.IniFile);
        if (!PumpMessages())
        {
            return false;
        }

        LoadingProgress.Refresh();
        WindowManager.Initialize((int)ClientConfig.Current.Display.Width, (int)ClientConfig.Current.Display.Height);
        InterfaceSound.Startup();
        s_rootWindow = WindowManager.CreateWindow("WinDebug", "WinDebug", null, null);
        if (!PumpMessages())
        {
            return false;
        }
        Intro.Get().Init();
        if (!PumpMessages())
        {
            return false;
        }
        Space.GetEnvironment().Init();
        if (!PumpMessages())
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

    internal static void LoadText(StringId textId, ref string buffer, int maxLength)
    {
        buffer = ResourceStrings.Load(textId, maxLength);
        if (buffer.Length == 0)
        {
            buffer = "";
        }
    }

    internal static void FormatError(ref string message, int size, StringId id, string fallback, string? text)
    {
        message = ResourceStrings.Load(id, size);
        if (message.Length == 0)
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
        Log.Error($"missing component ({name})");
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
        using MoviePlayer movie = MoviePlayer.Open(path);
        void SkipOnKey(Platform.VirtualKey key)
        {
            if (key is Platform.VirtualKey.Escape or Platform.VirtualKey.Shift)
            {
                movie.Skip();
            }
        }
        MoviePicture picture = new();
        int shownFrameNumber = 0;
        bool running = true;
        Platform.GameWindow.Main?.KeyDown += SkipOnKey;
        try
        {
            while (!s_quitRequested && movie.Update())
            {
                if (movie.FramesShown != shownFrameNumber)
                {
                    shownFrameNumber = movie.FramesShown;
                    picture.Show(movie.Frame);
                }
                TestDriver.MovieUpdate(movie);
                if (!PumpMessages())
                {
                    running = false;
                    break;
                }
            }
        }
        finally
        {
            Platform.GameWindow.Main?.KeyDown -= SkipOnKey;
        }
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
        public override bool Progress() => PumpMessages();
    }

    private const int HitTestClient = 1;
    internal const StringId FatalCaptionTextId = (StringId)0xD1;
    internal const StringId WarningCaptionTextId = (StringId)0xD2;
    internal const StringId No3DCardTextId = (StringId)0xC9;
    internal const StringId NoDirectXTextId = (StringId)0xD7;
    internal const StringId ConnectionLostTextId = (StringId)0x737;
    internal const StringId FileOpenFailedTextId = (StringId)200;
    internal const int GameIconId = 32512;
    private static IServer? s_server;
    internal static IServer? s_lastServer;
    internal static Window3D? s_rootWindow;
    internal static GameState s_pendingState;
    internal static bool s_mainLoopRunning;
    internal static bool s_quitRequested;
    internal static CharacterId s_characterId = new();
    internal static bool s_applicationRunning = true;
    internal static bool s_applicationActive = true;
    public static nint MainWindow;
    public static nint ExeModule;
    public static GameEnvironment? CurrentEnvironment;
    public static uint ClientVersion;
    public static bool ZeroDifficultyScale;
    public static bool Muted;
    public static bool ServerConnected;
    public static bool ServerConnectionLost;
    public static bool ReturnToIntro;
    [AllowNull]
    public static IServer Server
    {
        get => s_server ?? throw new InvalidOperationException("The client has no server.");
        set => s_server = value;
    }

    public static bool HasServer => s_server != null;
    public static IChatServer? ChatServer;
}
