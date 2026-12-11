
namespace Liberty.Server;
using static System.FormattableString;
using static Liberty.Server.FLServerApp_cpp;

public partial class NullLoadingScreen : ILoadingScreen
{
    public override void refresh()
    {
    }
}

public partial class FLServerApp
{
    public FLServerApp()
    {
        m_bandwidthLog = null;
        s_statsLock = new object();
        for (int sample = 0; sample < s_loadSamples.Length; sample++)
        {
            s_loadSamples[sample] = INITIAL_LOAD;
        }
        s_stats.Zero();
        g_app = this;
    }

    protected virtual void Destruct()
    {
        CloseBandwidthLog();
        g_app = null;
    }

    public void Delete() => Destruct();

    private void ParseParam(string param)
    {
        global::Liberty.Platform.LogSeverity warning = global::Liberty.Platform.LogSeverity.Warning;
        string? value;

        if ((value = MatchOption(param, "name")) != null)
        {
            m_overrides.name = value;
            return;
        }
        if ((value = MatchOption(param, "description")) != null)
        {
            m_overrides.description = value;
            return;
        }
        if ((value = MatchOption(param, "password")) != null)
        {
            m_overrides.password = value;
            return;
        }
        if ((value = MatchOption(param, "players")) != null)
        {
            m_overrides.max_players = LeadingNumber.Integer(value);
            return;
        }
        if ((value = MatchOption(param, "newplayers")) != null)
        {
            m_overrides.allow_new_players = ParseFlag(value);
            return;
        }
        if ((value = MatchOption(param, "pvp")) != null)
        {
            m_overrides.allow_pvp = ParseFlag(value);
            return;
        }
        if ((value = MatchOption(param, "multichar")) != null)
        {
            m_overrides.multiple_characters = ParseFlag(value);
            return;
        }

        string text = param;
        string rest = text.Length > 0 ? text.Substring(1) : "";

        switch (text.Length > 0 ? text[0] : '\0')
        {
            case 'B':
            case 'b':
                if (rest.Length != 0)
                {
                    m_settings.SetBandwidthLog(rest);
                }
                else
                {
                    string name = $"LibertyServerBWLog-{(uint)(global::System.DateTimeOffset.UtcNow.ToUnixTimeSeconds())}.txt";
                    m_settings.SetBandwidthLog(name);
                }
                return;

            case 'E':
            case 'e':
                m_settings.AddLogKind(LeadingNumber.Integer(rest));
                return;

            case 'L':
            case 'l':
                {
                    if (!global::Liberty.Platform.Log.OpenFile(rest, global::Liberty.Platform.LogSeverity.Trace5, false, null))
                    {
                        ServerLogf(warning, $"Could not open the log file: {rest}");
                    }
                }
                return;

            case 'P':
            case 'p':
                m_settings.SetPort(LeadingNumber.Integer(rest));
                return;

            case 'S':
            case 's':
            {
                int level = LeadingNumber.Integer(rest);
                if (!m_settings.SetLogLevel(level))
                {
                    ServerLogf(warning, $"Could not set the log severity: {level} (bad value)");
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

        ServerLogf(warning, $"Unknown command line parameter: {text}");
    }

    private FLServerApp.ParseResult ParseCommandLine(int argc, string[] argv)
    {
        for (int index = 1; index < argc; ++index)
        {
            string param = argv[index];
            if (!param.StartsWith('-') && !param.StartsWith('/'))
            {
                ServerLogf(global::Liberty.Platform.LogSeverity.Warning, $"Unknown command line parameter: {param}");
                continue;
            }

            param = param.Substring(1);
            if (param == "?" || string.Equals(param, "help", global::System.StringComparison.OrdinalIgnoreCase))
            {
                PrintUsage();
                return ParseResult.PARSE_EXIT;
            }
            if (string.Equals(param, "census", global::System.StringComparison.OrdinalIgnoreCase) && index + 1 < argc)
            {
                m_censusPath = argv[++index];
                continue;
            }
            ParseParam(param);
        }
        return ParseResult.PARSE_RUN;
    }

    private void LoadIni(string? path)
    {
        INI_Reader ini = new();

        if (ini.open(path))
        {
            while (ini.read_header())
            {
                if (ini.is_header(INI_HEADER_GAME))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("Data path"))
                        {
                            global::Liberty.Files.FileSystems.DataFolder.Open(ini.get_value_string()!);
                        }
                    }
                }
            }
        }
    }

    private bool ConfigureSession()
    {
        ServerConfig config = ReadServerConfig();
        ApplyServerConfigOverrides(config, m_overrides);

        if (!ValidateServerConfig(config))
        {
            return false;
        }

        m_settings.SetMaxPlayers(config.max_players);
        m_settings.m_description = config.description;
        m_settings.m_serverName = config.name;
        m_settings.SetAllowNewPlayers(config.allow_new_players);
        m_settings.m_password = config.password;
        m_settings.SetAllowPvp(config.allow_pvp);
        m_settings.SetMultipleCharacters(config.multiple_characters);

        WriteServerConfig(config);

        ServerLogf(
            global::Liberty.Platform.LogSeverity.Trace1,
            $"Session \"{config.name}\": {config.max_players} players, password {(config.password.Length != 0 ? "set" : "none")}, new players {(config.allow_new_players ? "allowed" : "refused")}, PvP {(config.allow_pvp ? "on" : "off")}, several characters per account {(config.multiple_characters ? "on" : "off")}.");
        return true;
    }

    private void StartWorkerThreads()
    {
        s_running = true;
        LogStatus("Starting logic thread...");

        s_logicThread = new global::System.Threading.Thread(() => LogicThreadProc()) { IsBackground = true };
        s_logicThread.Start();

        SetRemoteClientSessionName(m_settings.m_serverName);
        SetRemoteClientPassword(m_settings.m_password);
        string? server_sig = ServerModule.Current.Server.GetServerSig();
        uint server_id = ServerModule.Current.Server.GetServerID();
        string description = m_settings.m_description;
        int version = VersionPacked();
        bool allow_new_players = m_settings.GetAllowNewPlayers();
        bool allow_pvp = m_settings.GetAllowPvp();
        SetRemoteClientResponseData(
            allow_pvp,
            allow_new_players,
            version,
            description,
            server_id,
            server_sig);
    }

    private void Shutdown()
    {
        LogStatus("Please wait while the server shuts down...");

        if (s_running)
        {
            s_running = false;

            if (s_logicThread != null)
            {
                s_logicThread.Join((int)LOGIC_THREAD_EXIT_TIMEOUT);
                s_logicThread = null;
            }
        }

        if (s_frame > 0)
        {
            int median = 0;
            for (int counted = 0; median < FRAME_BUCKETS - 1; ++median)
            {
                counted += s_frameBuckets[median];
                if (counted * 2 >= s_frame)
                {
                    break;
                }
            }

            LogStatus(global::System.FormattableString.Invariant(
                $"Frame time: median {median / 1000.0:F3} ms, average {Timing.seconds(s_frameTicks) * 1000.0 / s_frame:F3} ms, at most {Timing.seconds(s_frameTicksMax) * 1000.0:F3} ms, over {s_frame} frames."));
        }

        ServerModule.Current.Server.Shutdown();
    }

    private void OpenBandwidthLog()
    {
        CloseBandwidthLog();

        if (m_settings.m_bandwidthLog.Length == 0)
        {
            return;
        }

        try
        {
            m_bandwidthLog = new global::System.IO.StreamWriter(m_settings.m_bandwidthLog, false, global::System.Text.Encoding.Latin1);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException or
            global::System.ArgumentException or global::System.NotSupportedException)
        {
            return;
        }
        m_bandwidthLog.Write("Timestamp,Connection Count");
        for (int client = 1; client <= MAX_TRACKED_CLIENTS; ++client)
        {
            m_bandwidthLog.Write($", Bytes Xmit {client}, Bytes Recv {client}, Packets Xmit {client}, Packets Recv {client}");
        }
        m_bandwidthLog.WriteLine();
    }

    private void CloseBandwidthLog()
    {
        if (m_bandwidthLog != null)
        {
            m_bandwidthLog.Dispose();
            m_bandwidthLog = null;
        }
    }

    private static global::Liberty.Network.ConnectionStats[] SampleBandwidth_stats = new global::Liberty.Network.ConnectionStats[MAX_TRACKED_CLIENTS];

    private static global::Liberty.Network.ConnectionStats[] SampleBandwidth_previous = new global::Liberty.Network.ConnectionStats[MAX_TRACKED_CLIENTS];

    private void SampleBandwidth()
    {
        int clients = GetNumClients();
        if (m_bandwidthLog == null || clients == 0 || clients > MAX_TRACKED_CLIENTS)
        {
            return;
        }

        global::System.DateTimeOffset now = global::System.DateTimeOffset.UtcNow;
        m_bandwidthLog.Write($"{(int)now.ToUnixTimeSeconds()}.{(int)(now.ToUnixTimeMilliseconds() % 1000):D4}, {clients}");

        GetClientStats(SampleBandwidth_stats, ref clients);
        for (int client = 0; client < MAX_TRACKED_CLIENTS; ++client)
        {
            global::Liberty.Network.ConnectionStats current = SampleBandwidth_stats[client];
            global::Liberty.Network.ConnectionStats before = SampleBandwidth_previous[client];
            m_bandwidthLog.Write($", {(uint)(current.BytesSent - before.BytesSent)}, {(uint)(current.BytesReceived - before.BytesReceived)}, " +
                $"{(uint)(current.MessagesSent - before.MessagesSent)}, {(uint)(current.MessagesReceived - before.MessagesReceived)}");
        }
        m_bandwidthLog.WriteLine();
        m_bandwidthLog.Flush();

        global::System.Array.Copy(SampleBandwidth_stats, SampleBandwidth_previous, MAX_TRACKED_CLIENTS);
    }

    private void UpdateTitle()
    {
        int total = 0;
        ServerStats stats = new();

        lock (s_statsLock)
        {
            foreach (int sample in s_loadSamples)
            {
                total += sample;
            }
            stats.CopyFrom(s_stats);
        }

        string title = $"LibertyServer - {m_settings.m_serverName} - Players: {stats.players}/{m_settings.m_startup.maxPlayers} - Load: {total / LOAD_SAMPLES} msec";
        global::Liberty.Platform.Platform.SetTitle(title);
    }

    public int Run(int argc, string[] argv)
    {
        InstallServerLog();

        string module_path = global::System.Environment.ProcessPath ?? "";

        global::System.Diagnostics.FileVersionInfo? version = global::System.IO.File.Exists(module_path) ?
            global::System.Diagnostics.FileVersionInfo.GetVersionInfo(module_path) : null;
        if (version == null || (version.FileVersion == null && version.ProductVersion == null && version.ProductMajorPart == 0 &&
            version.ProductMinorPart == 0 && version.ProductBuildPart == 0 && version.ProductPrivatePart == 0))
        {
            SetVersion(1, 0, 11);
        }
        else
        {
            SetVersion((uint)version.ProductMajorPart, (uint)version.ProductMinorPart, (uint)version.ProductPrivatePart);
        }
        OpenServerErrorLog();

        SetIsMPServer(true);

        m_settings.SetPort(0);
        m_settings.SetMaxPlayers(16);

        if (ParseCommandLine(argc, argv) == ParseResult.PARSE_EXIT)
        {
            RemoveServerLog();
            return 0;
        }
        ApplyFloatingPointMode();

        LogStatus($"LibertyServer Version {VersionMajor()}.{VersionMinor()} Build {VersionBuild()}");
        global::Liberty.Platform.Platform.SetTitle("LibertyServer");

        RegisterLoadingScreen(s_loadingScreen);
        m_settings.SetIniPaths(module_path);
        m_settings.m_startup.client = Client;
        m_settings.m_startup.chatClient = Client;

        LogStatus("Loading initial data...");

        int result = 1;

        if (!StartupEngine("DACOMsrv.ini"))
        {
            ServerLogf(global::Liberty.Platform.LogSeverity.Error, "Could not start the engine (DACOMsrv.ini).");
        }
        else
        {
            LoadIni(m_settings.m_iniPath);
            LoadIni(m_settings.m_localIniPath);

            if (ConfigureSession())
            {
                SetServerLogFunction(ServerLogf);

                if (ServerModule.Current.Server.Startup(m_settings.m_startup))
                {
                    result = 0;
                    if (m_censusPath.Length != 0)
                    {
                        LogStatus("Writing the data census...");
                        result = WriteCensus(m_censusPath) ? 0 : 1;
                    }
                    else if (!s_stopEvent.Wait(0))
                    {
                        StartWorkerThreads();
                        OpenBandwidthLog();
                        LogStatus("Press Ctrl+C to shut the server down.");

                        while (!s_stopEvent.Wait(1000))
                        {
                            SampleBandwidth();
                            UpdateTitle();
                        }
                    }
                }
                else
                {
                    ServerLogf(global::Liberty.Platform.LogSeverity.Error, "The server failed to start.");
                }

                Shutdown();
            }
        }

        global::Liberty.Files.FileSystems.DataFolder.Close();
        ShutdownEngine();
        CloseBandwidthLog();

        LogStatus("Server stopped.");
        RemoveServerLog();
        return result;
    }

    private static bool StartupEngine(string iniFile)
    {
        if (!global::System.IO.File.Exists(iniFile))
        {
            global::System.Diagnostics.Debug.Write("ERROR: creating DACOM with INI file\n");
            return false;
        }

        EngineHost.Start(server: true);

        global::Liberty.Engine.Scene.SceneEngine engine = new();
        engine.AddComponent("Animation", new global::Liberty.Engine.Scene.Animation.AnimationComponent());
        engine.AddComponent("Hardpoint", new global::Liberty.Engine.Scene.Hardpoints());
        engine.AddComponent("RenderManager", new ServerRenderManager(engine));
        EngineHost.Engine = engine;
        EngineHost.FindComponents();
        return true;
    }

    private static void ShutdownEngine()
    {
        global::System.Diagnostics.Debug.Write("DALib::Shutdown () ENTER\n");
        EngineHost.Release();
        EngineHost.Stop();
        global::System.Diagnostics.Debug.Write("DALib::Shutdown () EXIT\n");
    }

    private sealed class ServerRenderManager(global::Liberty.Engine.Scene.SceneEngine engine) : global::Liberty.Engine.Scene.IEngineComponent
    {
        private readonly global::Liberty.Engine.Meshes.MeshBoundsComponent bounds = new(engine);

        public bool Initialize(global::Liberty.Engine.Scene.SceneEngine scene) => true;

        public void CreateArchetype(int archetype, global::Liberty.Files.FileSystems.FileSystem files)
        {
            if (files is global::Liberty.Files.Utf.UtfFileSystem utf)
            {
                bounds.CreateArchetype(archetype, utf.CurrentEntry);
            }
        }

        public void DestroyArchetype(int archetype) => bounds.DestroyArchetype(archetype);

        public object? QueryArchetypeInterface(int archetype, string interfaceName) => null;

        public void CreateInstance(int instance, int archetype) => bounds.CreateInstance(instance, archetype);

        public void DestroyInstance(int instance) => bounds.DestroyInstance(instance);

        public void UpdateInstance(int instance, float dt)
        {
        }
    }
}

public static partial class Globals
{
    public static void LibertyServer_Stop()
    {
        s_stopEvent.Set();
    }
}

internal static partial class FLServerApp_cpp
{
    public const int LOAD_SAMPLES = 64;
    public const int INITIAL_LOAD = 33;
    public const int MAX_TRACKED_CLIENTS = 16;
    internal static readonly object s_serverMutex = new();
    internal static readonly global::System.Threading.ManualResetEventSlim s_stopEvent = new(false);
    internal static volatile bool s_running;
    internal static global::System.Threading.Thread? s_logicThread = null;
    internal static int s_frame = 0;
    internal const float FRAME_PERIOD = (float)(1.0f / 30.0f);
    internal const float FRAME_PERIOD_WARNING = 0.25f;
    internal const uint LOGIC_THREAD_EXIT_TIMEOUT = 60000;
    internal static object s_statsLock = null!;
    internal static int[] s_loadSamples = new int[LOAD_SAMPLES];
    internal static int s_loadIndex = 0;
    internal static ServerStats s_stats = new();
    internal const int FRAME_BUCKETS = 10000;
    internal static long s_frameTicks = 0;
    internal static long s_frameTicksMax = 0;
    internal static int[] s_frameBuckets = new int[FRAME_BUCKETS];
    internal const string INI_HEADER_GAME = "Liberty";
    internal static NullLoadingScreen s_loadingScreen = new();

    internal static void LogStatus(string? text)
    {
        lock (s_logMutex)
        {
            int level = g_app!.m_settings.m_logLevel;
            g_app.m_settings.SetLogLevel((int)global::Liberty.Platform.LogSeverity.Trace1);
            ServerLogf(global::Liberty.Platform.LogSeverity.Trace1, text);
            g_app.m_settings.SetLogLevel(level);
        }
    }

    internal static uint LogicThreadProc()
    {

        LoadMotd();

        ApplyFloatingPointMode();
        LogStatus("Server running, ready for log in.");

        long last = Timing.read_ticks();
        global::Liberty.Game.GameRandom.Seed(unchecked((int)global::System.Environment.TickCount64));

        while (s_running)
        {
            long now = Timing.read_ticks();
            long delta = now - last;
            double elapsed = Timing.seconds(delta);

            if (elapsed < FRAME_PERIOD)
            {
                global::System.Threading.Thread.Sleep((int)(uint)DoubleToInt((FRAME_PERIOD - elapsed) * 1000.0));
            }
            else if (elapsed > FRAME_PERIOD_WARNING)
            {
                ServerLogf(global::Liberty.Platform.LogSeverity.Trace1, Invariant($"{s_frame}: {elapsed:F6}"));
            }

            long frame_start = global::System.Environment.TickCount64;
            WaitForServerRunPermission();
            last = now;
            Timing.read();

            long work;
            lock (s_serverMutex)
            {
                long work_start = Timing.read_ticks();
                ServerModule.Current.Server.Update();
                Timing.UpdateGlobalTime(elapsed);
                ServerModule.Current.Server.ElapseTime((float)elapsed);
                work = Timing.read_ticks() - work_start;
            }

            s_frameTicks += work;
            if (work > s_frameTicksMax)
            {
                s_frameTicksMax = work;
            }
            double microseconds = Timing.seconds(work) * 1000000.0;
            ++s_frameBuckets[microseconds < FRAME_BUCKETS ? DoubleToInt(microseconds) : FRAME_BUCKETS - 1];

            Timing.read();
            ++s_frame;
            GiveClientRunPermission();

            long frame_end = global::System.Environment.TickCount64;

            ServerStats stats = new();
            ServerModule.Current.Server.GetServerStats(stats);

            lock (s_statsLock)
            {
                s_loadSamples[s_loadIndex] = (int)(frame_end - frame_start);
                if (++s_loadIndex >= LOAD_SAMPLES)
                {
                    s_loadIndex = 0;
                }
                s_stats.CopyFrom(stats);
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

    internal static string? MatchOption(string param, string option)
    {
        int length = option.Length;
        if (param.StartsWith(option + ":", global::System.StringComparison.OrdinalIgnoreCase))
        {
            return param.Substring(length + 1);
        }
        return null;
    }

    internal static bool ParseFlag(string value)
    {
        return value == "1" || string.Equals(value, "yes", global::System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "on", global::System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "true", global::System.StringComparison.OrdinalIgnoreCase);
    }
}
