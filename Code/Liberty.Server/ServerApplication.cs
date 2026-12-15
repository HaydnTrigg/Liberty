using static System.FormattableString;

namespace Liberty.Server;

public class ServerApplication
{
    public ServerSettings Settings = new();

    public enum ParseResult
    {
        Run,
        Exit,
    }

    private ServerConfigOverrides _overrides = new();
    private global::System.IO.StreamWriter? _bandwidthLog;
    private string _censusPath = "";

    public ServerApplication()
    {
        _bandwidthLog = null;
        for (int sample = 0; sample < s_loadSamples.Length; sample++)
        {
            s_loadSamples[sample] = InitialLoad;
        }
        s_statistics.Zero();
        Current = this;
    }

    protected virtual void Destruct()
    {
        CloseBandwidthLog();
        Current = null;
    }

    public void Delete() => Destruct();

    private void ParseParameter(string parameter)
    {
        global::Liberty.Platform.LogSeverity warning = global::Liberty.Platform.LogSeverity.Warning;
        string? value;

        if ((value = MatchOption(parameter, "name")) != null)
        {
            _overrides.Name = value;
            return;
        }
        if ((value = MatchOption(parameter, "description")) != null)
        {
            _overrides.Description = value;
            return;
        }
        if ((value = MatchOption(parameter, "password")) != null)
        {
            _overrides.Password = value;
            return;
        }
        if ((value = MatchOption(parameter, "players")) != null)
        {
            _overrides.MaxPlayers = LeadingNumber.Integer(value);
            return;
        }
        if ((value = MatchOption(parameter, "newplayers")) != null)
        {
            _overrides.AllowNewPlayers = ParseFlag(value);
            return;
        }
        if ((value = MatchOption(parameter, "pvp")) != null)
        {
            _overrides.AllowPvp = ParseFlag(value);
            return;
        }
        if ((value = MatchOption(parameter, "multichar")) != null)
        {
            _overrides.MultipleCharacters = ParseFlag(value);
            return;
        }

        string text = parameter;
        string rest = text.Length > 0 ? text.Substring(1) : "";

        switch (text.Length > 0 ? text[0] : '\0')
        {
            case 'B':
            case 'b':
                if (rest.Length != 0)
                {
                    Settings.SetBandwidthLog(rest);
                }
                else
                {
                    string name = $"LibertyServerBWLog-{(uint)(global::System.DateTimeOffset.UtcNow.ToUnixTimeSeconds())}.txt";
                    Settings.SetBandwidthLog(name);
                }
                return;

            case 'E':
            case 'e':
                Settings.AddLogKind(LeadingNumber.Integer(rest));
                return;

            case 'L':
            case 'l':
                {
                    if (!global::Liberty.Platform.Log.OpenFile(rest, global::Liberty.Platform.LogSeverity.Trace5, false, null))
                    {
                        ServerLog.Write(warning, $"Could not open the log file: {rest}");
                    }
                }
                return;

            case 'P':
            case 'p':
                Settings.SetPort(LeadingNumber.Integer(rest));
                return;

            case 'S':
            case 's':
            {
                int level = LeadingNumber.Integer(rest);
                if (!Settings.SetLogLevel((global::Liberty.Platform.LogSeverity)level))
                {
                    ServerLog.Write(warning, $"Could not set the log severity: {level} (bad value)");
                }
                return;
            }

            case 'C':
            case 'c':
                if (rest.Length == 0)
                {
                    return;
                }
                break;
        }

        ServerLog.Write(warning, $"Unknown command line parameter: {text}");
    }

    private ServerApplication.ParseResult ParseCommandLine(int argumentCount, string[] arguments)
    {
        for (int index = 1; index < argumentCount; ++index)
        {
            string parameter = arguments[index];
            if (!parameter.StartsWith('-') && !parameter.StartsWith('/'))
            {
                ServerLog.Write(global::Liberty.Platform.LogSeverity.Warning, $"Unknown command line parameter: {parameter}");
                continue;
            }

            parameter = parameter.Substring(1);
            if (parameter == "?" || string.Equals(parameter, "help", global::System.StringComparison.OrdinalIgnoreCase))
            {
                PrintUsage();
                return ParseResult.Exit;
            }
            if (string.Equals(parameter, "census", global::System.StringComparison.OrdinalIgnoreCase) && index + 1 < argumentCount)
            {
                _censusPath = arguments[++index];
                continue;
            }
            ParseParameter(parameter);
        }
        return ParseResult.Run;
    }

    private void LoadIni(string path)
    {
        IniFileReader ini = new();

        if (ini.Open(path))
        {
            while (ini.ReadHeader())
            {
                if (ini.IsHeader(IniHeaderGame))
                {
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("Data path"))
                        {
                            global::Liberty.Files.FileSystems.DataFolder.Open(ini.GetValueString());
                        }
                    }
                }
            }
        }
    }

    private bool ConfigureSession()
    {
        ServerConfig config = ServerConfig.Read();
        ServerConfig.ApplyOverrides(config, _overrides);

        if (!ServerConfig.Validate(config))
        {
            return false;
        }

        Settings.SetMaxPlayers(config.MaxPlayers);
        Settings.Description = config.Description;
        Settings.ServerName = config.Name;
        Settings.SetAllowNewPlayers(config.AllowNewPlayers);
        Settings.Password = config.Password;
        Settings.SetAllowPvp(config.AllowPvp);
        Settings.SetMultipleCharacters(config.MultipleCharacters);

        ServerConfig.Write(config);

        ServerLog.Write(
            global::Liberty.Platform.LogSeverity.Trace1,
            $"Session \"{config.Name}\": {config.MaxPlayers} players, password {(config.Password.Length != 0 ? "set" : "none")}, new players {(config.AllowNewPlayers ? "allowed" : "refused")}, PvP {(config.AllowPvp ? "on" : "off")}, several characters per account {(config.MultipleCharacters ? "on" : "off")}.");
        return true;
    }

    private void StartWorkerThreads()
    {
        s_running = true;
        LogStatus("Starting logic thread...");

        s_logicThread = new global::System.Threading.Thread(() => RunLogicThread()) { IsBackground = true };
        s_logicThread.Start();

        RemoteClient.SetSessionName(Settings.ServerName);
        RemoteClient.SetPassword(Settings.Password);
        string? serverSignature = ServerModule.Current.Server.GetServerSignature();
        uint serverId = ServerModule.Current.Server.GetServerId();
        string description = Settings.Description;
        int version = ServerVersion.Packed();
        bool allowNewPlayers = Settings.GetAllowNewPlayers();
        bool allowPvp = Settings.GetAllowPvp();
        RemoteClient.SetEnumerationResponse(
            allowPvp,
            allowNewPlayers,
            version,
            description,
            serverId,
            serverSignature);
    }

    private void Shutdown()
    {
        LogStatus("Please wait while the server shuts down...");

        if (s_running)
        {
            s_running = false;

            if (s_logicThread != null)
            {
                if (!s_logicThread.Join((int)LogicThreadExitTimeout))
                {
                    ServerLog.Write(global::Liberty.Platform.LogSeverity.Error, "The logic thread did not finish its frame within 60 seconds; the server stops without shutting down.");
                    global::System.Environment.Exit(1);
                }
                s_logicThread = null;
            }
        }

        if (s_frameCount > 0)
        {
            int median = 0;
            for (int counted = 0; median < FrameBuckets - 1; ++median)
            {
                counted += s_frameBuckets[median];
                if (counted * 2 >= s_frameCount)
                {
                    break;
                }
            }

            LogStatus(global::System.FormattableString.Invariant(
                $"Frame time: median {median / 1000.0:F3} ms, average {Timing.Seconds(s_frameTicks) * 1000.0 / s_frameCount:F3} ms, at most {Timing.Seconds(s_longestFrameTicks) * 1000.0:F3} ms, over {s_frameCount} frames."));
        }

        ServerModule.Current.Server.Shutdown();
    }

    private void OpenBandwidthLog()
    {
        CloseBandwidthLog();

        if (Settings.BandwidthLog.Length == 0)
        {
            return;
        }

        try
        {
            _bandwidthLog = new global::System.IO.StreamWriter(Settings.BandwidthLog, false, global::System.Text.Encoding.Latin1);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException or
            global::System.ArgumentException or global::System.NotSupportedException)
        {
            return;
        }
        _bandwidthLog.Write("Timestamp,Connection Count");
        for (int client = 1; client <= MaxTrackedClients; ++client)
        {
            _bandwidthLog.Write($", Bytes Xmit {client}, Bytes Recv {client}, Packets Xmit {client}, Packets Recv {client}");
        }
        _bandwidthLog.WriteLine();
    }

    private void CloseBandwidthLog()
    {
        if (_bandwidthLog != null)
        {
            _bandwidthLog.Dispose();
            _bandwidthLog = null;
        }
    }

    private static global::Liberty.Network.ConnectionStatistics[] s_bandwidthStatistics = new global::Liberty.Network.ConnectionStatistics[MaxTrackedClients];

    private static global::Liberty.Network.ConnectionStatistics[] s_previousBandwidthStatistics = new global::Liberty.Network.ConnectionStatistics[MaxTrackedClients];

    private void SampleBandwidth()
    {
        int clients = RemoteClient.GetClientCount();
        if (_bandwidthLog == null || clients == 0 || clients > MaxTrackedClients)
        {
            return;
        }

        global::System.DateTimeOffset now = global::System.DateTimeOffset.UtcNow;
        _bandwidthLog.Write($"{(int)now.ToUnixTimeSeconds()}.{(int)(now.ToUnixTimeMilliseconds() % 1000):D4}, {clients}");

        RemoteClient.Instance.GetClientStatistics(s_bandwidthStatistics, ref clients);
        for (int client = 0; client < MaxTrackedClients; ++client)
        {
            global::Liberty.Network.ConnectionStatistics current = s_bandwidthStatistics[client];
            global::Liberty.Network.ConnectionStatistics before = s_previousBandwidthStatistics[client];
            _bandwidthLog.Write($", {(uint)(current.BytesSent - before.BytesSent)}, {(uint)(current.BytesReceived - before.BytesReceived)}, " +
                $"{(uint)(current.MessagesSent - before.MessagesSent)}, {(uint)(current.MessagesReceived - before.MessagesReceived)}");
        }
        _bandwidthLog.WriteLine();
        _bandwidthLog.Flush();

        global::System.Array.Copy(s_bandwidthStatistics, s_previousBandwidthStatistics, MaxTrackedClients);
    }

    private void UpdateConsoleTitle()
    {
        int total = 0;
        ServerStatistics statistics = new();

        lock (s_statisticsLock)
        {
            foreach (int sample in s_loadSamples)
            {
                total += sample;
            }
            statistics.CopyFrom(s_statistics);
        }

        string title = $"LibertyServer - {Settings.ServerName} - Players: {statistics.PlayerCount}/{Settings.Startup.MaxPlayers} - Load: {total / LoadSamples} msec";
        global::Liberty.Platform.Platform.SetTitle(title);
    }

    public int Run(int argumentCount, string[] arguments)
    {
        ServerLog.Install();

        string modulePath = global::System.Environment.ProcessPath ?? "";

        global::System.Diagnostics.FileVersionInfo? version = global::System.IO.File.Exists(modulePath) ?
            global::System.Diagnostics.FileVersionInfo.GetVersionInfo(modulePath) : null;
        if (version == null || (version.FileVersion == null && version.ProductVersion == null && version.ProductMajorPart == 0 &&
            version.ProductMinorPart == 0 && version.ProductBuildPart == 0 && version.ProductPrivatePart == 0))
        {
            ServerVersion.Set(1, 0, 11);
        }
        else
        {
            ServerVersion.Set((uint)version.ProductMajorPart, (uint)version.ProductMinorPart, (uint)version.ProductPrivatePart);
        }
        ServerLog.OpenErrorLog();

        GameMode.SetMultiplayerServer(true);

        Settings.SetPort(0);
        Settings.SetMaxPlayers(global::Liberty.Network.HostSession.DefaultMaxPlayers);

        if (ParseCommandLine(argumentCount, arguments) == ParseResult.Exit)
        {
            ServerLog.Remove();
            return 0;
        }
        ApplyFloatingPointMode();

        LogStatus($"LibertyServer Version {ServerVersion.Major()}.{ServerVersion.Minor()} Build {ServerVersion.Build()}");
        global::Liberty.Platform.Platform.SetTitle("LibertyServer");

        LoadingProgress.Register(s_loadingScreen);
        Settings.SetIniPaths(modulePath);
        Settings.Startup.Client = RemoteClient.Instance;
        Settings.Startup.ChatClient = RemoteClient.Instance;

        LogStatus("Loading initial data...");

        int result = 1;

        StartupEngine();
        LoadIni(Settings.IniPath);
        LoadIni(Settings.LocalIniPath);

        if (ConfigureSession())
        {
            RemoteClient.SetServerLogFunction(ServerLog.Write);

            if (ServerModule.Current.Server.Startup(Settings.Startup))
            {
                result = 0;
                if (_censusPath.Length != 0)
                {
                    LogStatus("Writing the data census...");
                    result = ServerCensus.WriteCensus(_censusPath) ? 0 : 1;
                }
                else if (!s_stopEvent.Wait(0))
                {
                    StartWorkerThreads();
                    OpenBandwidthLog();
                    LogStatus("Press Ctrl+C to shut the server down.");

                    while (!s_stopEvent.Wait(StatusIntervalMilliseconds))
                    {
                        SampleBandwidth();
                        UpdateConsoleTitle();
                    }
                }
            }
            else
            {
                ServerLog.Write(global::Liberty.Platform.LogSeverity.Error, "The server failed to start.");
            }

            Shutdown();
        }

        global::Liberty.Files.FileSystems.DataFolder.Close();
        ShutdownEngine();
        CloseBandwidthLog();

        LogStatus("Server stopped.");
        ServerLog.Remove();
        return result;
    }

    private static void StartupEngine()
    {
        EngineHost.Start(server: true);

        global::Liberty.Engine.Scene.SceneEngine engine = new();
        engine.AddComponent("Animation", new global::Liberty.Engine.Scene.Animation.AnimationComponent(engine));
        engine.AddComponent("Hardpoint", new global::Liberty.Engine.Scene.Hardpoints(engine));
        engine.AddComponent("RenderManager", new ServerRenderManager(engine));
        EngineHost.Engine = engine;
        EngineHost.FindComponents();
    }

    private static void ShutdownEngine()
    {
        EngineHost.Release();
        EngineHost.Stop();
    }

    private sealed class ServerRenderManager(global::Liberty.Engine.Scene.SceneEngine engine) : global::Liberty.Engine.Scene.IEngineComponent
    {
        private readonly global::Liberty.Engine.Meshes.MeshBoundsComponent _bounds = new(engine);

        public bool Initialize(global::Liberty.Engine.Scene.SceneEngine scene) => true;

        public void CreateArchetype(int archetype, global::Liberty.Files.FileSystems.FileSystem files)
        {
            if (files is global::Liberty.Files.Utf.UtfFileSystem utf)
            {
                _bounds.CreateArchetype(archetype, utf.CurrentEntry);
            }
        }

        public void DestroyArchetype(int archetype) => _bounds.DestroyArchetype(archetype);

        public void CreateInstance(int instance, int archetype) => _bounds.CreateInstance(instance, archetype);

        public void DestroyInstance(int instance) => _bounds.DestroyInstance(instance);

        public void UpdateInstance(int instance, float seconds)
        {
        }
    }

    public static void RequestStop()
    {
        s_stopEvent.Set();
    }

    public const int LoadSamples = 64;

    public const int InitialLoad = 33;

    private const int StatusIntervalMilliseconds = 1000;

    public const int MaxTrackedClients = 16;

    internal static readonly object s_serverLock = new();

    internal static readonly global::System.Threading.ManualResetEventSlim s_stopEvent = new(false);

    internal static volatile bool s_running;

    internal static global::System.Threading.Thread? s_logicThread = null;

    internal static int s_frameCount = 0;

    internal const float FramePeriod = (float)(1.0f / 30.0f);

    internal const float FramePeriodWarning = 0.25f;

    internal const uint LogicThreadExitTimeout = 60000;

    internal static readonly object s_statisticsLock = new();

    internal static int[] s_loadSamples = new int[LoadSamples];

    internal static int s_loadIndex = 0;

    internal static ServerStatistics s_statistics = new();

    internal const int FrameBuckets = 10000;

    internal static long s_frameTicks = 0;

    internal static long s_longestFrameTicks = 0;

    internal static int[] s_frameBuckets = new int[FrameBuckets];

    internal const string IniHeaderGame = "Liberty";

    internal static NullLoadingScreen s_loadingScreen = new();

    internal void LogStatus(string text)
    {
        lock (ServerLog.s_logLock)
        {
            global::Liberty.Platform.LogSeverity level = Settings.LogLevel;
            Settings.SetLogLevel(global::Liberty.Platform.LogSeverity.Trace1);
            ServerLog.Write(global::Liberty.Platform.LogSeverity.Trace1, text);
            Settings.SetLogLevel(level);
        }
    }

    internal uint RunLogicThread()
    {
        LoadMessageOfTheDay();

        ApplyFloatingPointMode();
        LogStatus("Server running, ready for log in.");

        long lastFrameTicks = Timing.ReadTicks();
        global::Liberty.Game.GameRandom.Seed(unchecked((int)global::System.Environment.TickCount64));

        while (s_running)
        {
            long now = Timing.ReadTicks();
            long elapsedTicks = now - lastFrameTicks;
            double elapsed = Timing.Seconds(elapsedTicks);

            if (elapsed < FramePeriod)
            {
                global::System.Threading.Thread.Sleep((int)(uint)DoubleToInt((FramePeriod - elapsed) * 1000.0));
            }
            else if (elapsed > FramePeriodWarning)
            {
                ServerLog.Write(global::Liberty.Platform.LogSeverity.Trace1, Invariant($"{s_frameCount}: {elapsed:F6}"));
            }

            long frameStart = global::System.Environment.TickCount64;
            RunPermission.WaitForServer();
            lastFrameTicks = now;
            Timing.Read();

            long workTicks;
            lock (s_serverLock)
            {
                long workStart = Timing.ReadTicks();
                ServerModule.Current.Server.Update();
                Timing.UpdateGlobalTime(elapsed);
                ServerModule.Current.Server.ElapseTime((float)elapsed);
                workTicks = Timing.ReadTicks() - workStart;
            }

            s_frameTicks += workTicks;
            if (workTicks > s_longestFrameTicks)
            {
                s_longestFrameTicks = workTicks;
            }
            double microseconds = Timing.Seconds(workTicks) * 1000000.0;
            ++s_frameBuckets[microseconds < FrameBuckets ? DoubleToInt(microseconds) : FrameBuckets - 1];

            Timing.Read();
            ++s_frameCount;
            RunPermission.GiveClient();

            long frameEnd = global::System.Environment.TickCount64;

            ServerStatistics statistics = new();
            ServerModule.Current.Server.GetServerStatistics(statistics);

            lock (s_statisticsLock)
            {
                s_loadSamples[s_loadIndex] = (int)(frameEnd - frameStart);
                if (++s_loadIndex >= LoadSamples)
                {
                    s_loadIndex = 0;
                }
                s_statistics.CopyFrom(statistics);
            }
        }

        return 0;
    }

    internal static void PrintUsage()
    {
        global::System.Console.Write((
            "LibertyServer [options]\n" +
            "\n" +
            "Session (remembered in LibertyServer.cfg; given values replace the stored ones):\n" +
            "  -name:<text>          server name (required the first time)\n" +
            "  -description:<text>   server description\n" +
            "  -password:<text>      join password (empty for none)\n" +
            "  -players:<1-128>      player limit\n" +
            "  -newplayers:<0|1>     allow new players\n" +
            "  -pvp:<0|1>            allow players to harm other players\n" +
            "  -multichar:<0|1>      let an account play several characters at once,\n" +
            "                        one per client (default 1)\n" +
            "\n" +
            "Console:\n" +
            "  -s<1-7>               log verbosity (default 4)\n" +
            "  -e<c>                 also show messages of error kind <c>\n" +
            "  -l<file>              copy the log to a file\n" +
            "  -b[file]              write per-second transport statistics\n" +
            "  -p<port>              listen port\n" +
            "  -census <file>        write the data census to the file once started, then stop\n" +
            "\n" +
            "Press Ctrl+C to shut the server down.\n").Replace("\n", "\r\n"));
    }

    internal static string? MatchOption(string parameter, string option)
    {
        int length = option.Length;
        if (parameter.StartsWith(option + ":", global::System.StringComparison.OrdinalIgnoreCase))
        {
            return parameter.Substring(length + 1);
        }
        return null;
    }

    internal static bool ParseFlag(string value)
    {
        return value == "1" || string.Equals(value, "yes", global::System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "on", global::System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "true", global::System.StringComparison.OrdinalIgnoreCase);
    }

    public static ServerApplication? Current;

    public static void LoadMessageOfTheDay()
    {
        string path = ServerModule.Current.Players.MakeLocalUserPath(MessageOfTheDayFile);

        byte[] bytes = new byte[MessageOfTheDayMaxCharacters * sizeof(char)];
        try
        {
            using global::System.IO.FileStream file = new(path, global::System.IO.FileMode.Open, global::System.IO.FileAccess.Read,
                global::System.IO.FileShare.ReadWrite);
            file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            return;
        }

        s_messageOfTheDay = FixedField.Text(global::Liberty.Game.Text.FromUtf16(bytes), MessageOfTheDayMaxCharacters);
        ServerModule.Current.Players.SetMessageOfTheDay(ref s_messageOfTheDay);
    }

    public const int MessageOfTheDayMaxCharacters = 5120;

    internal static string s_messageOfTheDay = "";

    internal const string MessageOfTheDayFile = "motd.dat";

    public static void ApplyFloatingPointMode()
    {
    }
}
