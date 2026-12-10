
namespace Liberty.Server;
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
        uint warning = Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING);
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
            m_overrides.max_players = CRuntime._wtoi(value);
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

        string text = ToAnsi(param);
        string rest = text.Length > 0 ? text.Substring(1) : "";

        switch (CRuntime.CharAt(text, 0))
        {
            case 'B':
            case 'b':
                if (rest.Length != 0)
                {
                    m_settings.SetBandwidthLog(rest);
                }
                else
                {
                    string name = Text.Fit(CFormat.Sprintf("LibertyServerBWLog-%u.txt", (uint)global::System.DateTimeOffset.UtcNow.ToUnixTimeSeconds()), 256 - 1);
                    m_settings.SetBandwidthLog(name);
                }
                return;

            case 'E':
            case 'e':
                m_settings.AddLogKind(CRuntime.atoi(rest));
                return;

            case 'L':
            case 'l':
                {
                    if (rest.Length >= CRuntime.MAX_PATH || !global::Liberty.Platform.Log.OpenFile(rest, global::Liberty.Platform.LogSeverity.Trace5, false, null))
                    {
                        ServerLogf(warning, "Could not open the log file: %s", rest);
                    }
                }
                return;

            case 'P':
            case 'p':
                m_settings.SetPort(CRuntime.atoi(rest));
                return;

            case 'S':
            case 's':
            {
                int level = CRuntime.atoi(rest);
                if (!m_settings.SetLogLevel(level))
                {
                    ServerLogf(warning, "Could not set the log severity: %d (bad value)", level);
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

        ServerLogf(warning, "Unknown command line parameter: %s", text);
    }

    private FLServerApp.ParseResult ParseCommandLine(int argc, string[] argv)
    {
        for (int index = 1; index < argc; ++index)
        {
            string param = argv[index];
            if (CRuntime.CharAt(param, 0) != '-' && CRuntime.CharAt(param, 0) != '/')
            {
                ServerLogf(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "Unknown command line parameter: %s", ToAnsi(param));
                continue;
            }

            param = param.Substring(1);
            if (CRuntime.WcsCmp(param, "?") == 0 || CRuntime.WcsICmp(param, "help") == 0)
            {
                PrintUsage();
                return ParseResult.PARSE_EXIT;
            }
            if (CRuntime.WcsICmp(param, "census") == 0 && index + 1 < argc)
            {
                m_censusPath = argv[++index];
                continue;
            }
            ParseParam(param);
        }
        return ParseResult.PARSE_RUN;
    }

    private bool LoadIni(string? path)
    {
        using INI_Reader ini = new();
        bool found_data = false;

        if (ini.open(path, false))
        {
            while (ini.read_header())
            {
                if (ini.is_header(INI_HEADER_GAME))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("Data path"))
                        {
                            DALib.OpenData(ini.get_value_string()!);
                            found_data = true;
                        }
                    }
                }
            }
        }

        return found_data;
    }

    private bool ConfigureSession()
    {
        ServerConfig config = default;
        DefaultServerConfig(ref config);
        ReadServerConfig(ref config);
        ApplyServerConfigOverrides(ref config, m_overrides);

        if (!ValidateServerConfig(in config))
        {
            return false;
        }

        m_settings.SetMaxPlayers(config.max_players);
        m_settings.m_description = Text.FromWide(config.description);
        m_settings.m_serverName = Text.FromWide(config.name);
        m_settings.SetAllowNewPlayers(config.allow_new_players != 0);
        m_settings.m_password = Text.FromWide(config.password);
        m_settings.SetAllowPvp(config.allow_pvp != 0);
        m_settings.SetMultipleCharacters(config.multiple_characters != 0);

        WriteServerConfig(in config);

        ServerLogf(
            Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_TRACE_1),
            "Session \"%S\": %d players, password %s, new players %s, PvP %s, several characters per account %s.",
            Text.FromWide(config.name),
            config.max_players,
            config.password[0] != 0 ? "set" : "none",
            config.allow_new_players != 0 ? "allowed" : "refused",
            config.allow_pvp != 0 ? "on" : "off",
            config.multiple_characters != 0 ? "on" : "off");
        return true;
    }

    private void StartWorkerThreads()
    {
        global::System.Threading.Interlocked.Exchange(ref s_running, 1);
        LogStatus("Starting logic thread...");

        s_logicThread = new global::System.Threading.Thread(() => LogicThreadProc(null)) { IsBackground = true };
        s_logicThread.Start();

        SetRemoteClientSessionName(m_settings.m_serverName);
        SetRemoteClientPassword(m_settings.m_password);
        string? server_sig = global::Liberty.Game.Server.Globals.Server.GetServerSig();
        uint server_id = global::Liberty.Game.Server.Globals.Server.GetServerID();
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

        if (global::System.Threading.Volatile.Read(ref s_running) != 0)
        {
            global::System.Threading.Interlocked.Exchange(ref s_running, 0);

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

            string text = CFormat.Sprintf(
                "Frame time: median %.3f ms, average %.3f ms, at most %.3f ms, over %d frames.",
                median / 1000.0,
                Timing.seconds(s_frameTicks) * 1000.0 / s_frame,
                Timing.seconds(s_frameTicksMax) * 1000.0,
                s_frame);
            LogStatus(text);
        }

        global::Liberty.Game.Server.Globals.Server.Shutdown();
    }

    private void OpenBandwidthLog()
    {
        CloseBandwidthLog();

        if (m_settings.m_bandwidthLog.Length == 0)
        {
            return;
        }

        m_bandwidthLog = CFile.fopen(m_settings.m_bandwidthLog, "wt");
        if (m_bandwidthLog != null)
        {
            CFile.fprintf(m_bandwidthLog, "Timestamp,Connection Count");
            for (int client = 1; client <= MAX_TRACKED_CLIENTS; ++client)
            {
                CFile.fprintf(m_bandwidthLog, ", Bytes Xmit %d, Bytes Recv %d, Packets Xmit %d, Packets Recv %d", client, client, client, client);
            }
            CFile.fprintf(m_bandwidthLog, "\n");
        }
    }

    private void CloseBandwidthLog()
    {
        if (m_bandwidthLog != null)
        {
            CFile.fclose(m_bandwidthLog);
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
        CFile.fprintf(m_bandwidthLog, "%d.%04d, %d", (int)now.ToUnixTimeSeconds(), (int)(now.ToUnixTimeMilliseconds() % 1000), clients);

        GetClientStats(SampleBandwidth_stats, ref clients);
        for (int client = 0; client < MAX_TRACKED_CLIENTS; ++client)
        {
            CFile.fprintf(
                m_bandwidthLog,
                ", %u, %u, %u, %u",
                (uint)(SampleBandwidth_stats[client].BytesSent - SampleBandwidth_previous[client].BytesSent),
                (uint)(SampleBandwidth_stats[client].BytesReceived - SampleBandwidth_previous[client].BytesReceived),
                (uint)(SampleBandwidth_stats[client].MessagesSent - SampleBandwidth_previous[client].MessagesSent),
                (uint)(SampleBandwidth_stats[client].MessagesReceived - SampleBandwidth_previous[client].MessagesReceived));
        }
        CFile.fprintf(m_bandwidthLog, "\n");
        CFile.fflush(m_bandwidthLog);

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

        string title = Text.Fit(CFormat.Swprintf(
            "LibertyServer - %s - Players: %d/%d - Load: %d msec",
            m_settings.m_serverName,
            stats.players,
            m_settings.m_startup.maxPlayers,
            total / LOAD_SAMPLES), 256 - 1);
        global::Liberty.Platform.Platform.SetTitle(title);
    }

    public int Run(int argc, string[] argv)
    {
        InstallServerLog();

        string module_path = Text.Fit(global::System.Environment.ProcessPath, CRuntime.MAX_PATH - 1);

        uint major = 0;
        uint minor = 0;
        uint build = 0;
        if (!CRuntime.DACOM_GetDllVersion(module_path, ref major, ref minor, ref build))
        {
            major = 1;
            minor = 0;
            build = 11;
        }
        SetVersion(major, minor, build);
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

        int versionBuild = VersionBuild();
        int versionMinor = VersionMinor();
        int versionMajor = VersionMajor();
        string banner = Text.Fit(CFormat.Sprintf("LibertyServer Version %d.%d Build %d", versionMajor, versionMinor, versionBuild), 128 - 1);
        LogStatus(banner);
        global::Liberty.Platform.Platform.SetTitle("LibertyServer");

        RegisterLoadingScreen(s_loadingScreen);
        m_settings.SetIniPaths(module_path);
        m_settings.SetRemoteClientDll("RemoteClient.dll");

        LogStatus("Loading initial data...");

        int result = 1;

        if (!DALib.StartupServer("DACOMsrv.ini"))
        {
            ServerLogf(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "Could not start the engine (DACOMsrv.ini).");
        }
        else
        {
            LoadIni(m_settings.m_iniPath);
            LoadIni(m_settings.m_localIniPath);

            if (ConfigureSession())
            {
                SetServerLogFunction(ServerLogf);

                if (global::Liberty.Game.Server.Globals.Server.Startup(m_settings.m_startup))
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
                    ServerLogf(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "The server failed to start.");
                }

                Shutdown();
            }
        }

        DALib.CloseData();
        DALib.ShutdownServer();
        CloseBandwidthLog();

        LogStatus("Server stopped.");
        RemoveServerLog();
        return result;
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
    internal static readonly global::System.Threading.Mutex s_coopMutex = new(false, "LibertyCoopMutex");
    internal static readonly object s_serverMutex = new();
    internal static readonly global::System.Threading.ManualResetEventSlim s_stopEvent = new(false);
    internal static int s_running = 0;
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

    internal static bool ComInitialized(int result)
    {
        return result == 0 || result == 1;
    }

    internal static void LogStatus(string? text)
    {
        lock (s_logMutex)
        {
            int level = g_app!.m_settings.m_logLevel;
            g_app.m_settings.SetLogLevel(Fdump.SEV_TRACE_1);
            ServerLogf(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_TRACE_1), "%s", text);
            g_app.m_settings.SetLogLevel(level);
        }
    }

    internal static string ToAnsi(string? text)
    {
        return CRuntime.AcpToWide(CRuntime.WideToAcp(text ?? ""));
    }

    internal static uint LogicThreadProc(object? arg0)
    {

        LoadMotd();

        ApplyFloatingPointMode();
        LogStatus("Server running, ready for log in.");

        long last = Timing.read_ticks();
        CRuntime.srand(CRuntime.GetTickCount());

        while (global::System.Threading.Volatile.Read(ref s_running) != 0)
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
                ServerLogf(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_TRACE_1), "%d: %f", s_frame, elapsed);
            }

            uint frame_start = CRuntime.GetTickCount();
            WaitForServerRunPermission();
            last = now;
            Timing.read();

            long work;
            lock (s_serverMutex)
            {
                long work_start = Timing.read_ticks();
                global::Liberty.Game.Server.Globals.Server.Update();
                Timing.UpdateGlobalTime(elapsed);
                global::Liberty.Game.Server.Globals.Server.ElapseTime((float)elapsed);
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

            uint frame_end = CRuntime.GetTickCount();

            ServerStats stats = new();
            global::Liberty.Game.Server.Globals.Server.GetServerStats(stats);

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
        global::System.Console.Write(CFormat.Sprintf(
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
        if (CRuntime.WcsICmp(param, option, length) == 0 && CRuntime.CharAt(param, length) == ':')
        {
            return param.Substring(length + 1);
        }
        return null;
    }

    internal static bool ParseFlag(string value)
    {
        return CRuntime.WcsICmp(value, "1") == 0 || CRuntime.WcsICmp(value, "yes") == 0 || CRuntime.WcsICmp(value, "on") == 0 || CRuntime.WcsICmp(value, "true") == 0;
    }
}
