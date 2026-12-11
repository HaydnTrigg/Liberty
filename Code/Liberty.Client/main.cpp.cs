using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using Liberty.Files.Ini;

namespace Liberty.Client;
using static Liberty.Client.main_cpp;

public partial class CommandLine
{
    public void parse(string? line)
    {
        count = 0;
        char[] text = new char[512];
        line!.AsSpan(0, Math.Min(line.Length, 511)).CopyTo(text);
        int p = 0;
        for (;;)
        {
            while (text[p] is ' ' or '\t')
            {
                p++;
            }
            int word = p;
            int length = 0;
            char c = text[p];
            while (c != '\0')
            {
                p++;
                if (" \t".IndexOf(c) >= 0)
                {
                    break;
                }
                if (c == '"')
                {
                    char q;
                    while ((q = text[p]) != '\0')
                    {
                        p++;
                        if (q == '"')
                        {
                            break;
                        }
                        text[word + length++] = q;
                    }
                    if (q == '\0')
                    {
                        break;
                    }
                }
                else
                {
                    text[word + length++] = c;
                }
                c = text[p];
            }
            text[word + length] = '\0';
            if (text[word] == '\0' || count == (uint)words.Length)
            {
                break;
            }
            words[count++] = new string(text, word, length);
        }
    }
}

public static partial class Globals
{
    public static int WinMain(nint instance, string cmdLine)
    {
        int result = 1;
        result = Main_Run(instance, cmdLine);
        return result;
    }

    public static bool Main_InIntro()
    {
        return currentEnvironment != null && currentEnvironment.get_type() == ENVIRONMENT_INTRO;
    }

    public static bool Main_PumpMessages(ref int exitCode)
    {
        return global::Liberty.Platform.MessagePump.Pump(out exitCode);
    }

    public static void Main_ReturnToIntro()
    {
        returnToIntro = true;
    }

    public static bool Main_IsReturningToIntro()
    {
        return returnToIntro;
    }

    public static void Main_SetCharacter(in CHARACTER_ID id, bool skipAutosave)
    {
        if (id.is_valid())
        {
            pendingState = STATE_CHARACTER;
            characterID = id;
            if (skipAutosave)
            {
                Globals.g_pServer.CharacterSkipAutosave(clientID);
            }
        }
    }
}

internal static partial class main_cpp
{
    internal const int ENVIRONMENT_INTRO = 2;
    internal const uint IDS_LOW_MEMORY = 0xCB;
    internal const uint IDS_LOW_VIRTUAL_MEMORY = 0xD6;
    internal const uint IDS_FATAL_CAPTION = 0xD1;
    internal const uint IDS_WARNING_CAPTION = 0xD2;
    internal const uint IDS_NO_3D_CARD = 0xC9;
    internal const uint IDS_NO_DIRECTX = 0xD7;
    internal const uint IDS_SHOW_WARNINGS = 0x86;
    internal const uint IDS_SHOW_WARNINGS_NOTE = 0x87;
    internal const uint IDS_CONNECTION_LOST = 0x737;
    internal const int IDC_WARNINGS_TEXT = 0x83;
    internal const int IDC_SHOW_WARNINGS = 0x84;
    internal const int IDC_SHOW_WARNINGS_NOTE = 0x85;
    internal static readonly byte[] machineWarningsTemplate = new global::Liberty.Platform.DialogTemplate(
            global::Liberty.Platform.DialogTemplate.ModalStyle, 0, 0, 257, 159, "Dialog", 8, "MS Sans Serif")
        .DefaultPushButton("&Yes", 6 , 67, 115, 50, 14)
        .PushButton("&No", 7 , 140, 115, 50, 14)
        .Button("Perform this check every time the application runs?", IDC_SHOW_WARNINGS,
            0x0003 | 0x0100 | 0x00010000 , 7, 136, 177, 17)
        .LeftText("Would you like to continue?", IDC_SHOW_WARNINGS_NOTE, 84, 98, 89, 8)
        .LeftText("Static", IDC_WARNINGS_TEXT, 7, 8, 243, 83)
        .ToArray();
    internal const int IDI_GAME = 32512;
    internal const int MIN_MEMORY = 120;
    internal const int MIN_VIRTUAL_MEMORY = 400;
    internal static IServer? lastServer;
    internal static Win3D? rootWindow;
    internal static int pendingState = STATE_NONE;
    internal static bool mainLoopRunning = false;
    internal static bool quitRequested = false;
    internal static CHARACTER_ID characterID = new();
    internal static bool appRunning = true;
    internal static bool appActive = true;

    public partial class AppHandler : Event.Handler
    {
        public AppHandler()
        {
            ((Event.Handler)this).add(USER_EXIT_GAME);
            ((Event.Handler)this).add(USER_PAUSE);
            ((Event.Handler)this).add(USER_RESET);
            ((Event.Handler)this).add(USER_FULLSCREEN);
            ((Event.Handler)this).add(USER_SCREEN_SHOT);
        }

        public virtual bool handle(int @event)
        {
            switch (@event)
            {
                case USER_EXIT_GAME:
                    returnToIntro = true;
                    return true;
                case USER_PAUSE:
                    Pause_Open();
                    return true;
                case USER_SCREEN_SHOT:
                    RenderMgr_ScreenShot();
                    return true;
                case USER_RESET:
                    return true;
            }
            return false;
        }
    }

    internal static void LoadText(uint ids, ref string buffer, int count)
    {
        if (LoadResourceString(ids, ref buffer, count) == 0)
        {
            buffer = "";
        }
    }

    internal static bool Main_KeyMessage(nint window, uint message, long wParam, long lParam)
    {
        return KeyMap_KeyMessage(message, wParam, lParam);
    }

    internal static void Main_BeforePump()
    {
        Mouse_HandleEvents();
    }

    internal static bool Main_GetMachineWarnings(WString text)
    {
        global::Liberty.Platform.MemoryStatus status = global::Liberty.Platform.Platform.GetMemoryStatus();
        int memory = (int)(status.TotalPhysical >> 20);
        int available = (int)(status.AvailableVirtual >> 20);
        string buffer = "";
        if (memory < MIN_MEMORY)
        {
            if (!clientConfig.skipMachineWarnings)
            {
                LoadText(IDS_LOW_MEMORY, ref buffer, 256);
                text.AddAssign(buffer);
                text.AddAssign("\n\n");
            }
        }
        else if (available < MIN_VIRTUAL_MEMORY)
        {
            LoadText(IDS_LOW_VIRTUAL_MEMORY, ref buffer, 256);
            text.AddAssign(buffer);
            text.AddAssign("\n\n");
        }

        if (!clientConfig.skipMachineWarnings)
        {
            uint level = 0;
            RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceSupportLevel, out level);
            if (level != 0)
            {
                uint[] ids = [0, 0xCD, 0xCE, 0xCF];
                LoadText(ids[level], ref buffer, 256);
                text.AddAssign(buffer);
                text.AddAssign("\n\n");
            }
        }
        return text.length() != 0;
    }

    internal static bool Main_MachineWarningDialog(nint dialog, uint message, nuint wParam, object? lParam)
    {
        string text = "";
        switch (message)
        {
            case WM_COMMAND:
            {
                nint @checked = global::Liberty.Platform.Interop.User32.SendMessageW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, IDC_SHOW_WARNINGS), 0x00F0 , 0, 0);
                switch (wParam)
                {
                    case 1:
                    case 6:
                        clientConfig.skipMachineWarnings = @checked == 0 ;
                        global::Liberty.Platform.Interop.User32.EndDialog(dialog, 1);
                        return true;
                    case 2:
                    case 7:
                        global::Liberty.Platform.Interop.User32.EndDialog(dialog, 2);
                        return true;
                }
                break;
            }

            case WM_INITDIALOG:
            {
                LoadText(IDS_WARNING_CAPTION, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(dialog, text);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, IDC_WARNINGS_TEXT), ((WString)lParam!).str);

                nint item = global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, IDC_SHOW_WARNINGS);
                LoadText(IDS_SHOW_WARNINGS, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(item, text);
                global::Liberty.Platform.Interop.User32.SendMessageW(item, 0x00F1 ,
                    (nuint)(!clientConfig.skipMachineWarnings ? 1 : 0), 0);
                global::Liberty.Platform.Interop.User32.EnableWindow(item, !clientConfig.skipMachineWarnings);

                LoadText(IDS_SHOW_WARNINGS_NOTE, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, IDC_SHOW_WARNINGS_NOTE), text);
                LoadText(IDS_YES, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, 6 ), text);
                LoadText(IDS_NO, ref text, 256);
                global::Liberty.Platform.Interop.User32.SetWindowTextW(
                    global::Liberty.Platform.Interop.User32.GetDlgItem(dialog, 7 ), text);
                return true;
            }
        }
        return false;
    }

    internal static bool Main_MachineWarnings(nint window)
    {
        WString warnings = new();
        if (!Main_GetMachineWarnings(warnings))
        {
            return true;
        }

        global::Liberty.Platform.Cursor.Show(true);
        nint answer = global::Liberty.Platform.Dialog.Run(exeModule, machineWarningsTemplate, window,
            Main_MachineWarningDialog, warnings);
        global::Liberty.Platform.Cursor.Show(false);
        return answer == 1;
    }

    internal static void FormatError(ref string message, int size, uint id, string? fallback, string? text)
    {
        if (LoadResourceString(id, ref message, size) == 0)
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

    internal static void Main_FatalError(uint id, string? text)
    {
        string caption = "";
        string message = "";
        if (LoadResourceString(IDS_FATAL_CAPTION, ref caption, 256) == 0)
        {
            caption = PRODUCT_FATAL_CAPTION;
        }
        FormatError(ref message, 4096, id, PRODUCT_FATAL_MESSAGE, text);
        RenderMgr_Shutdown(true);
        global::Liberty.Platform.Cursor.Show(true);
        global::Liberty.Platform.Interop.User32.MessageBoxW(mainWindow, message, caption,
            0x00010000  | 0x00000030 );
        global::System.Environment.Exit(1);
    }

    internal static bool Main_CriticalWarning(uint id, string? text)
    {
        string caption = "";
        string message = "";
        if (LoadResourceString(IDS_WARNING_CAPTION, ref caption, 256) == 0)
        {
            caption = PRODUCT_WARNING_CAPTION;
        }
        FormatError(ref message, 4096, id, PRODUCT_WARNING_MESSAGE, text);

        global::Liberty.Platform.Cursor.Show(true);
        if (global::Liberty.Platform.Interop.User32.MessageBoxW(mainWindow, message, caption,
            0x00010000  | 0x00000020  | 0x00000004 ) != 6 )
        {
            RenderMgr_Shutdown(true);
            global::System.Environment.Exit(1);
        }
        global::Liberty.Platform.Cursor.Show(false);
        return true;
    }

    internal static void Main_LoadData(string? file)
    {
        INI_Reader ini = new();
        if (!ini.open(file))
        {
            return;
        }

        string path = "";
        while (ini.read_header())
        {
            if (ini.is_header("Data"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("fonts"))
                    {
                        Font_ReadFile(ini.get_value_string(), global::Liberty.Files.FileSystems.DataFolder.Files);
                    }
                    else if (ini.is_value("rich_fonts"))
                    {
                        RichDisplay_LoadFonts(ini.get_value_string(), global::Liberty.Files.FileSystems.DataFolder.Files);
                    }
                    else if (ini.is_value("sounds"))
                    {
                        GetFileSysPath(ref path, ini.get_value_string(), null);
                        SoundArch_Load(path, false);
                    }
                    else if (ini.is_value("voices"))
                    {
                        GetFileSysPath(ref path, ini.get_value_string(), null);
                        Voice_Load(path);
                    }
                    else if (ini.is_value("effects"))
                    {
                        GetFileSysPath(ref path, ini.get_value_string(), null);
                        EffectArch_Load(path, false);
                    }
                    else if (ini.is_value("effect_shapes"))
                    {
                        GetFileSysPath(ref path, ini.get_value_string(), null);
                        Effect_AddShapeFile(path);
                    }
                    else if (ini.is_value("debris"))
                    {
                        GetFileSysPath(ref path, ini.get_value_string(), null);
                        Debris_Load(path, false);
                    }
                    else if (ini.is_value("intro"))
                    {
                        string intro = "";
                        GetFileSysPath(ref intro, ini.get_value_string(), global::Liberty.Files.FileSystems.DataFolder.Files);
                        Intro_LoadIni(intro);
                    }
                    else if (ini.is_value("HUD"))
                    {
                        GetFileSysPath(ref path, ini.get_value_string(), null);
                        HUD_SetFile(path);
                    }
                    else if (ini.is_value("igraph"))
                    {
                        GetFileSysPath(ref path, ini.get_value_string(), null);
                        GraphLib_Load(path);
                    }
                }
            }
            else if (ini.is_header("Resources"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("Text"))
                    {
                        RichDisplay_AddTextModule(ini.get_value_string());
                    }
                }
            }
        }
        GetFileSysPath(ref path, "audio\\SoundCFG.ini", null);
        Sound_ReadConfig(path);
    }

    public partial class DataConfigPump : DataConfig.ProgressCB
    {
        public override int progress()
        {
            int exitCode = 0;
            return Main_PumpMessages(ref exitCode) ? 0 : 1;
        }
    }

    internal static bool MissingComponent(string? name)
    {
        GameLog.Error($"Lancer/main.cpp(506) : *** ERROR: missing DA component ({name})\n");
        return false;
    }

    internal static void DrawStartupScreen(string? file)
    {
        Image image = new();
        glViewportCamera(null);
        glClearColor(0.0f, 0.0f, 0.0f, 1.0f);
        if (image.load(file))
        {
            for (int i = 0; i < 2; i++)
            {
                if (RenderMgr_BeginScene())
                {
                    glClear(global::Liberty.Graphics.ClearFlags.Color | global::Liberty.Graphics.ClearFlags.Depth);
                    image.draw();
                    RenderMgr_EndScene();
                    RenderMgr_SwapBuffers();
                }
            }
        }
        image.release();
        image.Delete();
    }

    internal static bool PlayMovie(string? path)
    {
        global::Liberty.Video.MoviePlayer? movie = global::Liberty.Video.MoviePlayer.Open(path);
        MoviePicture picture = new();
        global::Liberty.Video.VideoFrame frame = default;
        int shown = 0;
        int exitCode = 0;
        bool running = true;
        while (movie != null && !quitRequested && movie.Update(ref frame))
        {
            if (frame.Number != shown)
            {
                shown = frame.Number;
                picture.show(frame);
            }
            if (!Main_PumpMessages(ref exitCode))
            {
                running = false;
                break;
            }
        }
        movie?.Dispose();
        picture.Delete();
        return running;
    }

    private const uint DALIB_WARNING_SOUND_INIT_FAILED = 211;

    private static bool DALib_SetConfiguration()
    {
        if (File.Exists("DACOM.INI"))
        {
            return global::Liberty.Files.Profile.ProfileFile.OpenDacom("DACOM.INI");
        }

        string path = Path.Combine(AppContext.BaseDirectory, "DACOM.INI");

        return global::Liberty.Files.Profile.ProfileFile.OpenDacom(path);
    }

    private static string DALib_ProfileLines(string name)
    {
        global::Liberty.Files.Profile.ProfileSection? section = global::Liberty.Files.Profile.ProfileFile.Dacom?.Section(name);
        return section != null ? string.Join("\n", section.Lines) : "";
    }

    private static bool DALib_StartSound()
    {
        bool started = true;

        if (ClientSoundManager.Current != null)
        {
            if (!ClientSoundManager.Current.Startup(ClientSoundManager.SM_USE_2D_HARDWARE | ClientSoundManager.SM_USE_3D_HARDWARE |
                ClientSoundManager.SM_USE_RIGHT_HANDED_SYSTEM | ClientSoundManager.SM_USE_3D_SOFTWARE_LIGHT))
            {
                started = false;
                ClientSoundManager.Current.Shutdown();
                ClientSoundManager.Current = null;
            }
        }

        ClientStreamer.Started = global::Liberty.Audio.Streamer.Init(0.0f);
        if (!ClientStreamer.Started)
        {
            started = false;
        }

        return started;
    }

    private static bool DALib_Startup()
    {
        if (!DALib_SetConfiguration())
        {
            Debug.Write("ERROR: creating DACOM with INI file\n");
            return false;
        }

        EngineHost.Start(server: false);

        bool result = true;

        RenderHost.Start(new global::Liberty.Graphics.RenderPipeline());
        _ = RenderHost.Meshes;
        ClientSoundManager.Current = new ClientSoundManager();
        RenderHost.Textures = new global::Liberty.Graphics.Textures.TextureLibrary(DALib_ProfileLines("TextureLibrary"), DALib_ProfileLines("TextureFormatMaps"), RenderHost.Pipeline);
        _ = RenderHost.Animations;
        _ = RenderHost.Batcher;
        RenderHost.Alchemy = AlchemyEntryPoints.Create(() => RenderHost.Textures);

        if (!DALib_StartSound())
        {
            result = Main_CriticalWarning(DALIB_WARNING_SOUND_INIT_FAILED, null);
        }

        global::Liberty.Engine.Scene.SceneEngine engine = new();
        EngineHost.Engine = engine;
        engine.AddComponent("Animation", new global::Liberty.Engine.Scene.Animation.AnimationComponent());
        engine.AddComponent("Hardpoint", new global::Liberty.Engine.Scene.Hardpoints());
        engine.AddComponent("Deformable", RenderHost.Deformables);
        engine.AddComponent("RenderManager", new global::Liberty.Rendering.RenderManagerComponent(RenderHost.Renderer));
        engine.AddComponent("FLAppearance", new global::Liberty.Rendering.FLAppearanceComponent(RenderHost.Appearance));
        engine.AddComponent("VMeshWire", new global::Liberty.Rendering.VMeshWireComponent(RenderHost.Wires));

        EngineHost.FindComponents();

        return result;
    }

    private static void DALib_Shutdown()
    {
        Debug.Write("DALib::Shutdown () ENTER\n");

        if (RenderHost.Alchemy?.Runtime.EffectLibrary != null)
        {
            RenderHost.Alchemy.Runtime.EffectLibrary.Shutdown();
        }

        EngineHost.Release();

        RenderHost.Textures = null;

        if (RenderHost.Alchemy != null)
        {
            RenderHost.Alchemy.Nodes.ClearNodes();
            RenderHost.Alchemy.ReleaseVertexBuffer();
            RenderHost.Alchemy = null;
        }

        if (RenderHost.Started)
        {
            RenderHost.Pipeline.CleanupVertexBuffers();
        }

        if (ClientStreamer.Started)
        {
            global::Liberty.Audio.Streamer.Shutdown();
            ClientStreamer.Started = false;
        }

        if (ClientSoundManager.Current != null)
        {
            ClientSoundManager.Current.Shutdown();
            ClientSoundManager.Current = null;
        }

        if (RenderHost.Started)
        {
            RenderHost.Pipeline.Shutdown();
            RenderHost.Stop();
        }

        EngineHost.Stop();

        Debug.Write("DALib::Shutdown () EXIT\n");
    }

    internal static bool Main_Startup(CommandLine commandLine)
    {
        int exitCode = 0;
        if (!DALib_Startup())
        {
            return false;
        }
        global::Liberty.Files.FileSystems.DataFolder.Open(clientConfig.data_path);
        if (!Main_PumpMessages(ref exitCode))
        {
            return false;
        }

        if (global::Liberty.Files.FileSystems.DataFolder.Files == null)
        {
            GameLog.Error($"Lancer/main.cpp(588) : *** ERROR: could not find DATA directory ({clientConfig.data_path})\n");
            return false;
        }
        if (EngineHost.Hardpoint == null)
        {
            return MissingComponent("IHardpoint");
        }
        if (RenderHost.Textures == null)
        {
            return MissingComponent("ITextureLibrary");
        }
        if (!RenderHost.Started)
        {
            return MissingComponent("IVertexBufferManager");
        }
        if (RenderHost.Alchemy == null)
        {
            MissingComponent("IAlchemy");
        }
        if (!Main_PumpMessages(ref exitCode))
        {
            return false;
        }

        Timing.init();
        if (!RenderMgr_Startup())
        {
            Main_FatalError(IDS_NO_DIRECTX, null);
        }

        DisplayMode mode = new();
        mode.fullscreen = true;
        bool loaded = PerfOptions.Load("PerfOptions.ini", mode);
        if (!Main_MachineWarnings(mainWindow))
        {
            return false;
        }
        mode.parse(commandLine);
        if (!RenderMgr_Init(mainWindow, mode, mode.fullscreen))
        {
            Main_FatalError(IDS_NO_3D_CARD, null);
        }
        if (!loaded)
        {
            NN_Preferences_ApplyDefaults();
            PerfOptions.ApplyAll();
        }
        PerfOptions.Save("PerfOptions.ini");
        if (RenderHost.Alchemy != null)
        {
            RenderHost.Alchemy.CreateVertexBuffer();
        }

        foreach (string movie in clientConfig.movie_files)
        {
            if (movie.Length == 0 || quitRequested)
            {
                continue;
            }
            if (!PlayMovie($"{clientConfig.data_path}\\{movie}"))
            {
                return false;
            }
        }

        string file;
        if (clientConfig.display.width >= 1280)
        {
            file = clientConfig.display.color_bpp == 32 ? "../Data/Interface/Intro/images/startupscreen_1280.tga" :
                "../Data/Interface/Intro/images/startupscreen_1280_16.bmp";
        }
        else
        {
            file = clientConfig.display.color_bpp == 32 ? "../Data/Interface/Intro/images/startupscreen.tga" :
                "../Data/Interface/Intro/images/startupscreen_16.bmp";
        }
        LoadingScreen_Register();
        LoadingScreen_SetImage(file);
        LoadingScreen_Show();
        DrawStartupScreen(file);
        RefreshLoadingProgress();
        if (!Main_PumpMessages(ref exitCode))
        {
            return false;
        }

        RefreshLoadingProgress();
        GameRandom.Seed(Environment.TickCount);
        if (CreateID(PRODUCT_NAME) == 0)
        {
            GameLog.Error("Lancer/main.cpp(691) : *** ERROR: Failed to initialize global ID maker instance.\n");
            return false;
        }
        RefreshLoadingProgress();

        DataConfigPump pump = new();
        int result = DataConfig.startup(clientConfig.ini_file, cliFactory, pump);
        if (result == 1)
        {
            return false;
        }
        if (result != 0)
        {
            GameLog.Error("Lancer/main.cpp(705) : *** ERROR: Config::startup() failed.\n");
            return false;
        }
        RefreshLoadingProgress();
        if (!Main_PumpMessages(ref exitCode))
        {
            return false;
        }

        Chat_RegisterStyles();
        Main_LoadData(clientConfig.ini_file);
        if (!Main_PumpMessages(ref exitCode))
        {
            return false;
        }

        RefreshLoadingProgress();
        Win3D_Init((int)clientConfig.display.width, (int)clientConfig.display.height);
        InterfaceSound_Startup();
        rootWindow = Win3D_CreateWindow("WinDebug", "WinDebug", null, null);
        if (!Main_PumpMessages(ref exitCode))
        {
            return false;
        }
        Intro_Get().init();
        if (!Main_PumpMessages(ref exitCode))
        {
            return false;
        }
        Space_Get().init();
        if (!Main_PumpMessages(ref exitCode))
        {
            return false;
        }
        Gameflow_Get().init();
        MissionBriefing_Get().init();
        InitializeRichText(screenHeight);
        ReinitializeRichTextFonts();
        DeviceTRC.set_image_root(clientConfig.data_path);
        Chat_Startup();
        Win3D_CreateWindow("ToolTip", "ToolTip", null, null);
        Win3D_CreateWindow("Rollover", "Rollover", null, null);
        RefreshLoadingProgress();
        Effect_LoadShapes();
        RefreshLoadingProgress();
        Timing_Update();
        LoadingScreen_Start();
        return true;
    }

    internal static int Main_GetInitialState()
    {
        bool named = loginMgr.GetAccountName().Length != 0 && loginMgr.characterName.Length != 0;
        if (!named || !(SinglePlayer() || IsServerValid(loginMgr.server)))
        {
            return STATE_INTRO;
        }

        if (ListServer_JoinAndLogin(clientConfig.ini_file) && loginMgr.RequestCharacters() != ANSWER_NONE &&
            loginMgr.SelectNamedCharacter())
        {
            return Player_InBase() ? STATE_BASE : STATE_SPACE;
        }

        GameLog.Error($"Lancer/main.cpp(776) : *** ERROR: {PRODUCT_ENVIRONMENT_ERROR}");
        return STATE_QUIT;
    }

    internal static void Main_Shutdown()
    {
        LoadingScreen_Destroy();
        if (currentEnvironment != null)
        {
            currentEnvironment.leave();
            currentEnvironment = null;
        }
        ListServer_Disconnect();
        loginMgr.Reset();
        Intro_Get().shutdown();
        Gameflow_Get().shutdown();
        Space_Get().shutdown();
        MissionBriefing_Get().shutdown();
        CharacterInfo_Shutdown();
        if (toolTipWindow != null)
        {
            toolTipWindow.on_close();
            toolTipWindow.Delete();
        }
        Rollover_Destroy();
        Chat_Shutdown();
        NeuroNet_Destroy();
        ButtonControl_Unload();
        if (rootWindow != null)
        {
            Win3D_Destroy(rootWindow);
        }

        Win3D_Shutdown();
        InterfaceSound_Shutdown();
        Sound_Shutdown();
        DataConfig.shutdown();
        GraphLib_Shutdown();
        Effect_Shutdown();
        Effect_ClearShapeFiles();
        UIScroll_FreeShapes();
        Font_Shutdown();
        ShutdownRichText();
        Debris_Shutdown();
        EffectArch_Shutdown();
        Voice_Shutdown();
        SoundArch_Shutdown();
        RenderMgr_Shutdown(false);
        PerfOptions.Shutdown();
        if (Reputation.Vibe.Count() != 0)
        {
            GameLog.Warning($"Lancer/main.cpp(838) : *** WARNING: {Reputation.Vibe.Count()} REP_INSTANCE(s) orphaned\n");
        }
        MaterialLib_ReleaseAll();
        ALELib.Shutdown();
        global::Liberty.Files.FileSystems.DataFolder.Close();
        DALib_Shutdown();
        loginMgr.Cleanup();
        CFLIDMaker.Shutdown();
        StringShutdown();
    }

    internal static bool Main_WindowMessage(nint hwnd, uint message, long wParam, long lParam, ref long result)
    {
        switch (message)
        {
            case WM_IME_CHAR:
                KeyMap_KeyMessage(WM_CHAR, wParam, lParam);
                result = 0;
                return true;

            case WM_ERASEBKGND:
                if (RenderMgr_IsDeviceReady())
                {
                    result = 1;
                    return true;
                }
                break;

            case WM_ACTIVATEAPP:
                appActive = wParam == 1 ;
                appRunning = !SinglePlayer() || (clientConfig.runInactive && !clientConfig.display.fullscreen) || appActive;
                RenderMgr_Activate(appActive);
                if (!appActive && clientConfig.display.fullscreen)
                {
                    RenderHost.Pipeline.DestroyBuffers();
                }
                break;

            case WM_SYSKEYUP:
                result = 0;
                return true;

            case WM_NCHITTEST:
                if (clientConfig.display.fullscreen)
                {
                    result = 1 ;
                    return true;
                }
                break;

            case WM_SYSCOMMAND:
                switch (wParam)
                {
                    case 0xF140:
                        result = 0;
                        return true;

                    case 0xF060:
                        if (RenderMgr_IsInScene())
                        {
                            if (NN_GeneralDialogs_GetError() == null && !NN_GeneralDialogs_IsNetworkOperationOpen())
                            {
                                if (mainLoopRunning)
                                {
                                    NN_Exit_Open();
                                }
                                else
                                {
                                    quitRequested = true;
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

    internal static IEnvironment? Main_SwitchEnvironment(int state, IEnvironment? current)
    {
        IEnvironment? env = current;
        RefreshLoadingProgress();
        switch (state)
        {
            case STATE_CHARACTER:
                LoadingScreen_SetClear(true);
                LoadingScreen_Show();
                if (env != null)
                {
                    env.leave();
                }
                ListServer_Disconnect();
                if (ListServer_JoinAndLogin(clientConfig.ini_file) && loginMgr.RequestCharacters() != ANSWER_NONE)
                {
                    if (!loginMgr.SelectCharacter(characterID))
                    {
                        GameLog.Warning($"Lancer/main.cpp(956) : *** WARNING: Selection of character id {characterID.file_name} failed\n");
                        returnToIntro = true;
                    }
                    else if (Player_InBase())
                    {
                        env = Gameflow_Get();
                        if (!env.enter(true))
                        {
                            env = null;
                        }
                    }
                    else
                    {
                        env = Space_Get();
                        if (!env.enter(false))
                        {
                            env = null;
                        }
                    }
                }
                break;

            case STATE_BRIEFING:
                LoadingScreen_SetClear(true);
                LoadingScreen_Show();
                if (env != null)
                {
                    env.leave();
                }
                env = MissionBriefing_Get();
                if (!env.enter(false))
                {
                    env = null;
                }
                break;

            case STATE_SPACE:
                LoadingScreen_SetClear(true);
                LoadingScreen_Show();
                if (env != null)
                {
                    env.leave();
                }
                env = Space_Get();
                if (!env.enter(false))
                {
                    env = null;
                }
                break;

            case STATE_BASE:
            {
                LoadingScreen_SetClear(true);
                LoadingScreen_Show();
                bool fromIntro = true;
                if (Win3D_Find("NN_Preferences") == null)
                {
                    neuroNetDialogOpen = false;
                }
                if (env != null)
                {
                    if (env.get_type() != ENVIRONMENT_INTRO)
                    {
                        fromIntro = false;
                    }
                    env.leave();
                }
                env = Gameflow_Get();
                if (!env.enter(fromIntro))
                {
                    env = null;
                }
                break;
            }

            case STATE_INTRO:
                if (env != null)
                {
                    env.leave();
                }
                env = Intro_Get();
                env.enter(false);
                break;

            case STATE_REFRESH_BASE:
                break;

            case STATE_QUIT:
                if (env != null)
                {
                    env.leave();
                }
                env = null;
                global::Liberty.Platform.Interop.User32.PostQuitMessage(0);
                break;
        }
        RefreshLoadingProgress();
        return env;
    }

    internal static void Main_Update(double dt)
    {
        int state = STATE_NONE;
        if (!Timing_IsGameSuspended())
        {
            Timing.UpdateGlobalTime(dt);
        }

        bool serverChanged = false;
        if (lastServer != Globals.g_pServer)
        {
            serverChanged = true;
            lastServer = Globals.g_pServer;
        }

        if (!returnToIntro && !SinglePlayer() && serverConnectionLost)
        {
            if (serverConnected)
            {
                NN_GeneralDialogs_ShowError(IDS_CONNECTION_LOST, false);
            }
            serverConnectionLost = false;
            serverConnected = false;
            ListServer_Disconnect();
            if (!Intro_InServerSelect())
            {
                Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
                returnToIntro = true;
            }
        }

        Win3D_Update(dt);
        if (Globals.g_pServer != null && !Timing_IsGameSuspended())
        {
            Globals.g_pServer.Update();
            Globals.g_pServer.ElapseTime((float)dt);
        }

        if (serverChanged && Globals.g_pServer == null && currentEnvironment != Intro_Get())
        {
            if (!SinglePlayer())
            {
                Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
            }
            returnToIntro = true;
        }
        else if (currentEnvironment != null && !returnToIntro)
        {
            state = currentEnvironment.update((float)dt);
        }

        if (returnToIntro)
        {
            state = STATE_INTRO;
            returnToIntro = false;
        }
        if (pendingState != 0)
        {
            state = pendingState;
            pendingState = STATE_NONE;
        }
        if (state != 0)
        {
            currentEnvironment = Main_SwitchEnvironment(state, currentEnvironment);
        }
        if (currentEnvironment == null)
        {
            global::Liberty.Platform.Interop.User32.PostQuitMessage(0);
        }
    }

    internal static void Main_ParseOptions(CommandLine commandLine)
    {
        for (uint i = 0; i < commandLine.count; i++)
        {
            string word = commandLine.words[i]!;
            if (!word.StartsWith('+') && !word.StartsWith('-'))
            {
                continue;
            }

            string value = word.Length >= 2 ? word.Substring(2) : "";
            switch (word.Length >= 2 ? word[1] : '\0')
            {
                case 'G':
                case 'g':
                    commandLineG = true;
                    break;
                case 'P':
                case 'p':
                {
                    int port = LeadingNumber.Integer(value);
                    if (port != 0)
                    {
                        DPClient.SetSourcePort((uint)port);
                    }
                    break;
                }
                case 'S':
                case 's':
                    loginMgr.AddServerAddress(value);
                    break;
            }
        }
    }

    internal static uint Main_MakeVersion(uint major, uint minor, uint build)
    {
        return (((major << 8) | (minor & 0xFF)) << 16) | (build & 0xFFFF);
    }

    internal static readonly global::Liberty.Platform.WindowHandlers Main_Run_windowCallbacks =
        new(Main_WindowMessage, Main_KeyMessage, Main_BeforePump);

    internal static int Main_Run(nint instance, string? cmdLine)
    {
        int result = 1;
        string exePath = Environment.ProcessPath!;
        Directory.SetCurrentDirectory(Path.GetDirectoryName(exePath)!);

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

        exeModule = instance;
        RichDisplay_AddTextModule("Text\\Resources.txt");

        FileVersionInfo version = FileVersionInfo.GetVersionInfo(exePath);
        bool versioned = version.FileVersion != null || version.ProductVersion != null || version.ProductMajorPart != 0 ||
            version.ProductMinorPart != 0 || version.ProductBuildPart != 0 || version.ProductPrivatePart != 0;
        clientVersion = versioned
            ? Main_MakeVersion((uint)version.ProductMajorPart, (uint)version.ProductMinorPart, (uint)version.ProductPrivatePart)
            : Main_MakeVersion(1, 0, 11);

        CommandLine commandLine = new();
        commandLine.parse(cmdLine);
        Main_ParseOptions(commandLine);
        clientConfig.load(commandLine);
        ListServer_LoadSettings(clientConfig.ini_file);

        mainWindow = global::Liberty.Platform.GameWindow.Create(global::Liberty.Platform.Interop.User32.LoadIconW(exeModule, IDI_GAME),
            clientConfig.display.fullscreen, (int)clientConfig.display.width, (int)clientConfig.display.height,
            Main_Run_windowCallbacks).Handle;
        global::Liberty.Platform.Cursor.Show(false);

        if (Main_Startup(commandLine))
        {
            mainLoopRunning = true;
            if (quitRequested)
            {
                NN_Exit_Open();
            }
            currentEnvironment = Main_SwitchEnvironment(Main_GetInitialState(), null);
            KeyMap_ActivateMap("IDR_ALWAYS_PRESENT");
            for (;;)
            {
                Timing_Update();
                double dt = Timing_GetDelta();
                if (!Main_PumpMessages(ref result))
                {
                    break;
                }
                if (appRunning)
                {
                    Main_Update(dt);
                }
            }
        }
        Main_Shutdown();
        return result;
    }
}
