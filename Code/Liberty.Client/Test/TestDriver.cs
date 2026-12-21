using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using Liberty.Game.Server;
using Liberty.Platform;
using Liberty.Platform.Interop;
using Liberty.Video;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class TestDriver
{
    public static bool JoinServer()
    {
        if (!LoginServer())
        {
            return false;
        }

        string character = CharacterName(Role);
        if (LoginManager.Instance.FindCharacter(character) is CharacterSet.CharacterInfo old)
        {
            CharacterId id = old.Id;
            LoginManager.Instance.DestroyCharacter(id);
            if (LoginManager.Instance.FindCharacter(character) != null)
            {
                Finish(false, "the old test character was not deleted");
                return false;
            }
        }

        List<NewCharacterOptions.Faction> factions = LoginManager.Instance.NewCharacterFactions;
        if (factions.Count == 0 || factions[0].Bases.Count == 0 || factions[0].Packages.Count == 0 || factions[0].Pilots.Count == 0)
        {
            Finish(false, "no new character choices");
            return false;
        }
        NewCharacterRequest request = new();
        request.Name = character.Substring(0, Math.Min(character.Length, NewCharacterRequest.MaxNameLength + 1));
        request.Nickname = factions[0].Id;
        request.Base = factions[0].Bases.Min;
        request.Package = factions[0].Packages.Min;
        request.Pilot = factions[0].Pilots.Min;
        LoginManager.Instance.CreateNewCharacter(request);
        if (LoginManager.Instance.FindCharacter(character) is not { } made)
        {
            Finish(false, "the test character was not made");
            return false;
        }
        Report("character made");
        Intro.StartGame(made.Id);
        return true;
    }

    public static bool LaunchAndFly()
    {
        ulong now = Autopilot.GameNow;
        switch (s_flyStep)
        {
            case FlyStep.FlyToBase:
                if (IdleInBase())
                {
                    EnterFly(FlyStep.FlyInBase, "in the base");
                }
                break;

            case FlyStep.FlyInBase:
                if (!IdleInBase())
                {
                    s_flyStepStart = now;
                }
                else if (now - s_flyStepStart > SettleTime)
                {
                    Launch();
                }
                break;

            case FlyStep.FlyLaunching:
                if (!s_briefingContinued && ClientMain.CurrentEnvironment == MissionBriefing.Get() && WindowManager.Find("NeuroNetNavMap") != null)
                {
                    KeyMap.SendEvent(UserCommand.Cancel, false);
                    s_briefingContinued = true;
                    Report("the mission's briefing continued");
                }
                else if (InControlInSpace())
                {
                    s_flightStart = PlayerObject().GetPosition();
                    PlayerControls.SetThrottle(1.0f);
                    EnterFly(FlyStep.FlyFlying, "in space, full throttle");
                }
                break;

            case FlyStep.FlyFlying:
                if (Space.GetPlayer() is ClientGameObject player)
                {
                    if ((player.GetPosition() - s_flightStart).Magnitude() > FlyDistance && s_sceneFrames[(int)FrameScene.SceneSpace].Count >= FlyFrames())
                    {
                        s_flyStep = FlyStep.FlyToBase;
                        return true;
                    }
                }
                break;
        }
        return false;
    }

    public static bool InControlInSpace()
    {
        if (ClientMain.CurrentEnvironment != Space.GetEnvironment() || Space.IsLoading() || Letterbox.IsOn())
        {
            return false;
        }
        ClientGameObject? player = Space.GetPlayer();
        Ship? ship = player != null ? Ship.Cast(player.Link.CommonObject) : null;
        return ship != null && !ship.ControlExclusion.Player;
    }

    public static bool IdleInBase() => ClientMain.CurrentEnvironment == Gameflow.Get() && Player.IsDocked() && !Letterbox.IsOn();

    public static RoomId FindRoom(string? nickname)
    {
        if (LocationController.Instance.GetBaseData(Player.GetBase()) is not { } @base)
        {
            return RoomId.None;
        }
        foreach (RoomData? room in @base.GetConstRoomDataList())
        {
            if (string.Equals(room.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
            {
                return room.RoomId;
            }
        }
        return RoomId.None;
    }

    public static bool DockWith(ObjectId @object)
    {
        Hud.TargetObject(@object, 0);
        KeyMap.SendEvent(UserCommand.ManeuverDock, false);
        ClientGameObject? player = Space.GetPlayer();
        Ship? ship = player != null ? Ship.Cast(player.Link.CommonObject) : null;
        if (ship == null || Require(ship.GetBehaviorInterface()).CurrentBehavior != BehaviorType.Dock)
        {
            Finish(false, "the ship did not take the dock");
            return false;
        }
        return true;
    }

    public static void Start()
    {
        s_routeStart = (ulong)Environment.TickCount64;
        string? name = Environment.GetEnvironmentVariable("LIBERTY_TEST");
        if (string.IsNullOrEmpty(name))
        {
            return;
        }
        s_routeName = name;
        Role = Environment.GetEnvironmentVariable("LIBERTY_TEST_ROLE") ?? "";
        foreach (TestRoute known in s_routes)
        {
            if (string.Equals(s_routeName, known.Name, StringComparison.OrdinalIgnoreCase))
            {
                s_route = known;
            }
        }
        if (s_route == null)
        {
            s_route = MenuRoute.Route;
            Finish(false, "unknown route");
            return;
        }
        Report("started");
        CollisionLog.Install();
        ShowInTitle(null);
        if (s_route.Prepare != null)
        {
            s_route.Prepare();
        }
    }

    public static void ShowInTitle(string? detail)
    {
        string? testCase = Environment.GetEnvironmentVariable("LIBERTY_TEST_NAME");
        if (!string.IsNullOrEmpty(testCase))
        {
            User32.SetWindowTextW(ClientMain.MainWindow, detail == null ? $"Liberty - {testCase}" : $"Liberty - {testCase} - {detail}");
        }
    }

    public static void PostKey(VirtualKey key) => Keyboard.PostPress(ClientMain.MainWindow, key);

    public static bool CapturePixels(out uint[] pixels, ref int width, ref int height)
    {
        pixels = [];
        if (!User32.GetClientRect(ClientMain.MainWindow, out Rect client) ||
            client.Right <= 0 || client.Bottom <= 0)
        {
            return false;
        }
        width = client.Right;
        height = client.Bottom;

        Gdi.BitmapInfoHeader header = new();
        header.biSize = (uint)Unsafe.SizeOf<Gdi.BitmapInfoHeader>();
        header.biWidth = width;
        header.biHeight = -height;
        header.biPlanes = 1;
        header.biBitCount = 32;

        nint screen = Gdi.GetDC(ClientMain.MainWindow);
        nint memory = Gdi.CreateCompatibleDC(screen);
        nint bitmap = Gdi.CreateDibSection(screen, in header, out nint bits);
        nint old = Gdi.SelectObject(memory, bitmap);
        bool taken = bitmap != 0 && Gdi.PrintWindow(ClientMain.MainWindow, memory, PrintWindowClientOnly | PrintWindowRenderFullContent);
        Gdi.SelectObject(memory, old);
        Gdi.DeleteDC(memory);
        Gdi.ReleaseDC(ClientMain.MainWindow, screen);
        if (taken)
        {
            int[] first = new int[width * height];
            Marshal.Copy(bits, first, 0, width * height);
            pixels = MemoryMarshal.Cast<int, uint>(new ReadOnlySpan<int>(first)).ToArray();
        }
        if (bitmap != 0)
        {
            Gdi.DeleteObject(bitmap);
        }
        return taken;
    }

    public static bool Capture(string? name)
    {
        string? folder = Environment.GetEnvironmentVariable("LIBERTY_USER_DATA");
        int width = 0;
        int height = 0;
        uint[] pixels = [];
        if (string.IsNullOrEmpty(folder) || !CapturePixels(out pixels, ref width, ref height))
        {
            return false;
        }

        Gdi.BitmapInfoHeader header = new();
        header.biSize = (uint)Unsafe.SizeOf<Gdi.BitmapInfoHeader>();
        header.biWidth = width;
        header.biHeight = -height;
        header.biPlanes = 1;
        header.biBitCount = 32;
        header.biSizeImage = (uint)(pixels.Length * sizeof(uint));

        string path = $"{folder}\\{name}.bmp";
        Gdi.BitmapFileHeader fileHeader = new();
        fileHeader.bfType = BitmapFileType;
        fileHeader.bfOffBits = (uint)(Unsafe.SizeOf<Gdi.BitmapFileHeader>() +
            Unsafe.SizeOf<Gdi.BitmapInfoHeader>());
        fileHeader.bfSize = fileHeader.bfOffBits + header.biSizeImage;
        try
        {
            using FileStream file = new(path, FileMode.Create, FileAccess.Write);
            file.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<Gdi.BitmapFileHeader>(in fileHeader)));
            file.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<Gdi.BitmapInfoHeader>(in header)));
            file.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<uint>(pixels)));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static string CharacterName(string characterRole) => WithRole(TestCharacter, characterRole);

    public static bool IsRunning() => s_route != null;

    public static bool SkipsMovies() => s_route != null && s_route.Movie == null;

    public static void MovieUpdate(MoviePlayer movie)
    {
        if (s_route == null || s_route.Movie == null || s_done)
        {
            return;
        }
        if ((ulong)Environment.TickCount64 - s_routeStart > s_routeTime)
        {
            Finish(false, "out of time");
            return;
        }
        s_route.Movie(movie);
    }

    public static void Update()
    {
        if (s_route == null || s_done)
        {
            return;
        }

        if ((ulong)Environment.TickCount64 - s_routeStart > s_routeTime)
        {
            Finish(false, "out of time");
            return;
        }
        if (ClientMain.ServerConnectionLost)
        {
            Finish(false, "the connection to the server was lost");
            return;
        }

        TimeFrame();

        if (!s_started)
        {
            if (ReachIdleMenu())
            {
                Report("main menu");
                s_started = true;
                s_route.Start();
            }
        }
        else
        {
            GateCheck.Update();
            s_route.Update?.Invoke();
        }
    }

    public static void SwapTimed(in long start)
    {
        long now = Stopwatch.GetTimestamp();
        s_frameSwap += now - start;
    }

    public static void Report(string text) => Print($"{s_routeName}: {text}");

    public static void Finish(bool passed, string? why)
    {
        if (s_done)
        {
            return;
        }
        ReportFrames();
        if (passed)
        {
            why = null;
            for (int checkIndex = 0; why == null && checkIndex < s_finishChecks.Length; checkIndex++)
            {
                why = s_finishChecks[checkIndex]();
            }
            passed = why == null;
        }
        if (passed)
        {
            Print($"PASS {s_routeName}");
        }
        else
        {
            Surroundings.Report();
            Print($"FAIL {s_routeName}: {why}");
        }
        s_done = true;
        User32.PostMessageW(ClientMain.MainWindow, WindowMessage.Close, 0, 0);
    }

    public static bool ReachIdleMenu() => Intro.IsMenuIdle();

    public static Vector? GunAim { get; set; }

    public static MissionMessageType? MissionResult { get; private set; }

    internal static readonly List<(MissionMessageType Kind, string Text)> MissionResults = [];

    public static void MissionMessage(MissionMessageType kind, FormattedText message)
    {
        if (kind is MissionMessageType.Succeeded or MissionMessageType.Success or
            MissionMessageType.Failed or MissionMessageType.Failure)
        {
            MissionResult = kind;
            string text = "";
            message.Format(ref text, 255);
            MissionResults.Add((kind, text));
        }
    }

    public static bool Died { get; set; }

    public static GameState? BootIntoSave()
    {
        if (s_route is not { SkipsMenu: true })
        {
            return null;
        }
        string? file = Environment.GetEnvironmentVariable("LIBERTY_TEST_SAVE");
        if (string.IsNullOrEmpty(file) || file.Length >= 64 ||
            !ListServer.JoinAndLogin(ClientConfig.Current.IniFile) ||
            LoginManager.Instance.RequestCharacters() == WaitResult.None ||
            !LoginManager.Instance.SelectCharacter(new CharacterId(file)))
        {
            Finish(false, "the save LIBERTY_TEST_SAVE could not be started");
            return GameState.Quit;
        }
        Report("started in the save");
        s_started = true;
        s_route.Start?.Invoke();
        return Player.IsDocked() ? GameState.Base : GameState.Space;
    }

    public static bool LoadSave()
    {
        string? file = Environment.GetEnvironmentVariable("LIBERTY_TEST_SAVE");
        if (string.IsNullOrEmpty(file) || file.Length >= 64)
        {
            Finish(false, "LIBERTY_TEST_SAVE is not set");
            return false;
        }
        CharacterId id = new(file);
        if (LoginManager.Instance.FindCharacter(id) == null)
        {
            Finish(false, "the save is not in the save list");
            return false;
        }
        Intro.StartGame(id);
        return true;
    }

    public static bool FindServer()
    {
        uint port = TestPort();
        if (port == 0)
        {
            return false;
        }
        bool lan = Environment.GetEnvironmentVariable("LIBERTY_TEST_LAN") != null;
        string? listServer = Environment.GetEnvironmentVariable("LIBERTY_TEST_LIST_SERVER");
        if (s_findStart == 0)
        {
            LoginManager.EnumerateLan = lan;
            LoginManager.UseInternet = listServer != null;
            LoginManager.ListServerAddress = listServer ?? "";
            Intro.BeginMultiplayer();
            if (listServer == null && !lan)
            {
                string address = $"127.0.0.1:{port}";
                LoginManager.Instance.AddServerAddress(address);
            }
            LoginManager.Instance.ResetServerLists();
            s_findStart = (ulong)Environment.TickCount64;
            Report($"enumerating {(listServer != null ? $"the list server {listServer}" : lan ? "the local network" : "127.0.0.1")}");
        }

        LoginManager.Instance.UpdateServerLists();
        foreach (ServerInfo server in LoginManager.Instance.Servers)
        {
            if (server.Port != port || (lan && !server.Lan) || server.Name != TestServerName() || server.Ping >= ServerInfo.PingNotAsked)
            {
                continue;
            }
            if (server.Description != TestServerDescription || !server.AllowNewPlayers || server.RequiresPassword ||
                server.Ping > MaxPing)
            {
                string why = $"the server's answer is not the test server's (new players {(server.AllowNewPlayers ? 1 : 0)}, password {(server.RequiresPassword ? 1 : 0)}, ping {server.Ping})";
                Finish(false, why);
                return false;
            }
            s_foundServer.CopyFrom(server);
            s_serverFound = true;
            Report($"found {server.Name}, ping {server.Ping} ms");
            return true;
        }
        if ((ulong)Environment.TickCount64 - s_findStart > FindTime)
        {
            string why = "the server did not answer the enumeration (answered:";
            foreach (ServerInfo server in LoginManager.Instance.Servers)
            {
                why += $" {server.Address}:{server.Port}{(server.Lan ? " lan" : "")}";
            }
            why += ")";
            Finish(false, why);
        }
        return false;
    }

    public static bool LoginServer()
    {
        ServerInfo server = s_foundServer.Clone();
        if (!s_serverFound)
        {
            server.SetAddress("127.0.0.1");
            server.Port = TestPort();
            server.Valid = true;
            if (server.Port == 0)
            {
                return false;
            }
        }

        Intro.BeginMultiplayer();
        LoginManager.Instance.SetServer(server);
        LoginManager.Instance.ServerPassword = "";
        Player.Reset();
        if (!ListServer.Connect(ClientConfig.Current.IniFile))
        {
            Finish(false, "RemoteServer.dll did not start");
            return false;
        }
        WaitResult joined = LoginManager.Instance.JoinServer(true);
        if (joined != WaitResult.Received)
        {
            string why = $"the server was not joined ({(int)joined})";
            Finish(false, why);
            return false;
        }
        Report("joined");

        LoginManager.Instance.AccountName = WithRole(TestAccount, Role);
        LoginManager.Instance.NewPlayer = true;
        if (LoginManager.Instance.Login() != WaitResult.Received)
        {
            string why = $"the login was refused ({(int)LoginManager.Instance.LoginResponse})";
            Finish(false, why);
            return false;
        }
        LoginManager.Instance.Reset();
        Report("logged in");

        LoginManager.Instance.LoadNewCharacters();
        if (LoginManager.Instance.RequestCharacters() != WaitResult.Received)
        {
            Finish(false, "no character list");
            return false;
        }
        return true;
    }

    internal static readonly ulong s_routeTime = ulong.TryParse(Environment.GetEnvironmentVariable("LIBERTY_TEST_TIME"), out ulong seconds) ? seconds * 1000 : 50000;
    internal const ulong SettleTime = 500;
    internal const ulong FindTime = 5000;
    internal const uint MaxPing = 1000;
    internal const float FlyDistance = 100.0f;
    internal const int FrameWarmup = 30;
    internal const string TestAccount = "LibertyTestAccount";
    internal const string TestCharacter = "TestPilot";

    private const uint PrintWindowClientOnly = 1;

    private const uint PrintWindowRenderFullContent = 2;

    private const ushort BitmapFileType = 0x4D42;
    internal const string DefaultTestServerName = "LibertyTest";
    internal const string TestServerDescription = "Liberty test routes";
    internal static readonly TestRoute[] s_routes = new TestRoute[]
    {
        MenuRoute.Route,
        NewGameRoute.Route,
        FlyRoute.Route,
        SolarFireRoute.Route,
        MultiplayerRoute.Route,
        InputRoute.Route,
        MeetRoute.Route,
        MoviesRoute.Route,
        ThnRoute.Route,
        AudioRoute.Route,
        FramesRoute.Route,
        MultiplayerTradeRoute.Route,
        MultiplayerRelogRoute.Route,
        MultiplayerEquipmentRoute.Route,
        SinglePlayerSaveRoute.Route,
        NeuroNetWindowsRoute.Route,
        NeuroNetWindowsRoute.Multiplayer,
        VendorsRoute.Route,
        VendorsRoute.Dealers,
        BarRoute.Route,
        DockRoute.Route,
        JumpRoute.Route,
        CollideRoute.Route,
        CombatRoute.Route,
        CombatRoute.Multiplayer,
        AlchemyRoute.Route,
        MissionAcceptRoute.Route,
        MissionBattleRoute.Route,
        DockRoute.Multiplayer,
        MissionAcceptRoute.Multiplayer,
        SinglePlayerMissionRoute.Route,
        TradeLaneRoute.Route,
        DockingRoute.Route,
        GateRoute.Route,
        MissionRunRoute.Route,
        TradeRunRoute.Route,
        WreckRunRoute.Route,
        DeathRoute.Route,
        FriendlyFireRoute.Route,
        ContrabandRoute.Route,
        CensusRoute.Route,
        SinglePlayerSessionsRoute.Route,
        StorySceneRoute.Route,
        MultiplayerNewCharacterRoute.Route,
        BenchmarkRoute.Route,
        StoryRoute.Route,
    };
    internal static TestRoute? s_route;
    internal static string s_routeName = "";
    public static string Role { get; internal set; } = "";
    internal static bool s_started;
    internal static bool s_done;
    internal static ulong s_routeStart;
    internal static readonly Func<string?>[] s_finishChecks = [AudioRoute.CheckAudio];

    public enum FlyStep
    {
        FlyToBase,
        FlyInBase,
        FlyLaunching,
        FlyFlying,
    }

    internal static FlyStep s_flyStep;
    internal static ulong s_flyStepStart;
    internal static Vector s_flightStart;
    internal static bool s_briefingContinued;
    internal static ulong s_findStart;
    internal static bool s_serverFound;
    internal static readonly ServerInfo s_foundServer = new();

    internal static string WithRole(string name, string withRole)
    {
        string named = name;
        for (int characterIndex = 0; characterIndex < withRole.Length; characterIndex++)
        {
            named += char.ToUpperInvariant(withRole[characterIndex]);
        }
        return named;
    }

    internal static string TestServerName()
    {
        string? name = Environment.GetEnvironmentVariable("LIBERTY_TEST_SERVER");
        return string.IsNullOrEmpty(name) ? DefaultTestServerName : name;
    }

    internal static uint TestPort()
    {
        string? portText = Environment.GetEnvironmentVariable("LIBERTY_TEST_PORT");
        if (string.IsNullOrEmpty(portText))
        {
            Finish(false, "LIBERTY_TEST_PORT is not set");
            return 0;
        }
        return uint.TryParse(portText, out uint port) ? port : 0;
    }

    internal static void Print(string line) =>
        Log.Write(LogSeverity.Notice, "LIBERTY_TEST " + line);

    internal enum FrameScene
    {
        SceneNone = -1,
        SceneMenu,
        SceneBase,
        SceneSpace,
        SceneCount
    }

    internal static readonly string[] s_sceneNames = { "menu", "base", "space" };
    internal static readonly List<double>[] s_sceneFrames = Arrays.New((int)FrameScene.SceneCount, () => new List<double>());
    internal static readonly int[] s_sceneFramesSeen = new int[(int)FrameScene.SceneCount];
    internal static FrameScene s_frameScene = FrameScene.SceneNone;
    internal static long s_frameStart;
    internal static long s_frameSwap;

    internal static FrameScene CurrentScene()
    {
        if (InControlInSpace())
        {
            return FrameScene.SceneSpace;
        }
        if (IdleInBase())
        {
            return FrameScene.SceneBase;
        }
        return ClientMain.InIntro() ? FrameScene.SceneMenu : FrameScene.SceneNone;
    }

    internal static void TimeFrame()
    {
        long now = Stopwatch.GetTimestamp();
        FrameScene scene = CurrentScene();
        if (scene != FrameScene.SceneNone && scene == s_frameScene && ++s_sceneFramesSeen[(int)scene] > FrameWarmup)
        {
            long frequency = Stopwatch.Frequency;
            s_sceneFrames[(int)scene].Add((double)(now - s_frameStart - s_frameSwap) * 1000.0 / (double)frequency);
        }
        s_frameScene = scene;
        s_frameStart = now;
        s_frameSwap = 0;
    }

    internal static void ReportFrames()
    {
        for (int scene = 0; scene < (int)FrameScene.SceneCount; scene++)
        {
            List<double> frames = s_sceneFrames[scene];
            if (frames.Count < FrameWarmup)
            {
                continue;
            }
            double total = 0;
            foreach (double frame in frames)
            {
                total += frame;
            }
            List<double> sorted = [.. frames];
            sorted.Sort();
            Report(string.Create(CultureInfo.InvariantCulture, $"{s_sceneNames[scene]} frames: {frames.Count}, mean {total / frames.Count:F3} ms, median {sorted[sorted.Count / 2]:F3} ms"));
        }
    }

    internal static int FlyFrames() => int.TryParse(Environment.GetEnvironmentVariable("LIBERTY_TEST_FLY_FRAMES"), out int frames) ? frames : 0;

    internal static void EnterFly(FlyStep next, string what)
    {
        s_flyStep = next;
        s_flyStepStart = Autopilot.GameNow;
        Report(what);
    }

    internal static void Launch()
    {
        if (Player.ShipArchetype == ArchetypeId.None)
        {
            Finish(false, "no ship to launch");
            return;
        }
        if (ShipObject.GetPlayer() is ShipObject ship)
        {
            ship.Launch();
        }
        else
        {
            BaseSupport.EndInSpaceflight();
        }
        NavBar.Close();
        s_briefingContinued = false;
        EnterFly(FlyStep.FlyLaunching, "launching");
    }
}
