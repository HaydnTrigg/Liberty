using System;
using System.IO;
using System.Linq;
using System.Threading;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files;
using Liberty.Files.Ini;
using Liberty.Network;
using Liberty.Platform;
using static System.FormattableString;

namespace Liberty.Server;

public sealed class DedicatedServer
{
    private const float FramePeriod = 1.0f / 30.0f;
    private const float FramePeriodWarning = 0.25f;
    private const int LogicThreadExitTimeout = 60000;
    private const int StatusIntervalMilliseconds = 1000;
    private const int LoadSamples = 64;
    private const int InitialLoad = 33;
    private const int FrameBuckets = 10000;
    private const int MessageOfTheDayMaxCharacters = 5120;
    private const string MessageOfTheDayFile = "motd.txt";
    private const string IniName = "Liberty.ini";
    private const string LocalIniPrefix = "SrvLocal-";
    private const string IniHeaderGame = "Liberty";
    private const string IniHeaderListServer = "ListServer";
    private const string ErrorLogFile = "LibertyServer-errors.log";

    private static readonly ManualResetEventSlim s_stop = new(false);

    private readonly ServerConfig _config = ServerConfig.Read();
    private readonly RemoteClient _remote;
    private readonly int[] _loadSamples = new int[LoadSamples];
    private readonly int[] _frameBuckets = new int[FrameBuckets];
    private volatile bool _running;
    private Thread? _logicThread;
    private BandwidthLog? _bandwidthLog;
    private string _bandwidthLogPath = "";
    private string _censusPath = "";
    private string? _listServerArgument;
    private string _listServerHost = "";
    private int _listServerPort = Protocol.ListServerPort;
    private int _port;
    private int _loadIndex;
    private int _frameCount;
    private long _frameTicks;
    private long _longestFrameTicks;

    private DedicatedServer()
    {
        Array.Fill(_loadSamples, InitialLoad);
        _remote = new RemoteClient(_config) { GameServer = ServerModule.Current.Server, GameChatServer = ServerModule.Current.Server };
    }

    public static int Run(string[] arguments)
    {
        ServerModule.Load();
        Log.MaxSeverity = LogSeverity.Trace1;
        string? logs = UserFolders.Get(UserFolder.Logs);
        if (!string.IsNullOrEmpty(logs))
        {
            Log.OpenFile(Path.Join(logs, ErrorLogFile), LogSeverity.Error, true, $"****** New Log ({ServerVersion.Text}) ******");
        }
        GameMode.SetMultiplayerServer(true);

        DedicatedServer server = new();
        return server.ParseCommandLine(arguments) ? server.Serve() : 0;
    }

    public static void Stop() => s_stop.Set();

    private bool ParseCommandLine(string[] arguments)
    {
        for (int index = 0; index < arguments.Length; ++index)
        {
            string argument = arguments[index];
            if (!argument.StartsWith('-') && !argument.StartsWith('/'))
            {
                Log.Write(LogSeverity.Warning, $"Unknown command line parameter: {argument}");
                continue;
            }

            string option = argument[1..];
            if (option == "?" || option.Equals("help", StringComparison.OrdinalIgnoreCase))
            {
                PrintUsage();
                return false;
            }
            if (option.Equals("census", StringComparison.OrdinalIgnoreCase) && index + 1 < arguments.Length)
            {
                _censusPath = arguments[++index];
            }
            else if (option.Equals("listserver", StringComparison.OrdinalIgnoreCase) && index + 1 < arguments.Length)
            {
                _listServerArgument = arguments[++index];
            }
            else if (!_config.TrySet(option) && !TrySetConsoleOption(option))
            {
                Log.Write(LogSeverity.Warning, $"Unknown command line parameter: {option}");
            }
        }
        return true;
    }

    private bool TrySetConsoleOption(string option)
    {
        string rest = option.Length > 0 ? option[1..] : "";
        switch (option.Length > 0 ? char.ToLowerInvariant(option[0]) : '\0')
        {
            case 'b':
                _bandwidthLogPath = rest.Length != 0 ? rest : $"LibertyServerBWLog-{(uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds()}.txt";
                return true;
            case 'l':
                if (!Log.OpenFile(rest, LogSeverity.Trace5, false, null))
                {
                    Log.Write(LogSeverity.Warning, $"Could not open the log file: {rest}");
                }
                return true;
            case 'p':
                _port = Numbers.ParseClampedInt(rest);
                return true;
            case 's':
                int level = Numbers.ParseClampedInt(rest);
                if ((LogSeverity)level is > LogSeverity.Fatal and < LogSeverity.Trace5)
                {
                    Log.MaxSeverity = (LogSeverity)level;
                }
                else
                {
                    Log.Write(LogSeverity.Warning, $"Could not set the log severity: {level} (bad value)");
                }
                return true;
            case 'c':
                return rest.Length == 0;
            default:
                return false;
        }
    }

    private int Serve()
    {
        Log.Write(LogSeverity.Trace1, $"LibertyServer {ServerVersion.Text}");
        Platform.Host.SetTitle("LibertyServer");
        Log.Write(LogSeverity.Trace1, "Loading initial data...");

        string folder = Path.GetDirectoryName(Environment.ProcessPath) ?? "";
        string iniPath = Path.Join(folder, IniName);
        StartupEngine();
        LoadIni(iniPath);
        LoadIni(Path.Join(folder, LocalIniPrefix + IniName));

        int result = 1;
        if (ConfigureSession())
        {
            if (ServerModule.Current.Server.Startup(StartupInfo(iniPath)))
            {
                result = 0;
                if (_censusPath.Length != 0)
                {
                    Log.Write(LogSeverity.Trace1, "Writing the data census...");
                    result = ServerCensus.WriteCensus(_censusPath) ? 0 : 1;
                }
                else if (!s_stop.Wait(0))
                {
                    _bandwidthLog = _bandwidthLogPath.Length != 0 ? BandwidthLog.Open(_bandwidthLogPath, _config.MaxPlayers) : null;
                    _running = true;
                    Log.Write(LogSeverity.Trace1, "Starting logic thread...");
                    _logicThread = new Thread(RunLogicThread) { IsBackground = true };
                    _logicThread.Start();
                    Log.Write(LogSeverity.Trace1, "Press Ctrl+C to shut the server down.");
                    using (StartAnnouncer())
                    {
                        s_stop.Wait();
                    }
                }
            }
            else
            {
                Log.Write(LogSeverity.Error, "The server failed to start.");
            }

            Shutdown();
        }

        DataFolder.Close();
        _bandwidthLog?.Dispose();

        Log.Write(LogSeverity.Trace1, "Server stopped.");
        return result;
    }

    private static void StartupEngine()
    {
        SceneEngine engine = new();
        engine.AddComponent(new ServerRenderManager());
        EngineHost.Engine = engine;
    }

    private ListServerAnnouncer? StartAnnouncer()
    {
        if (!_config.InternetAccessible)
        {
            return null;
        }
        string host = _listServerHost;
        int port = _listServerPort;
        if (_listServerArgument != null && NetworkAddress.TrySplit(_listServerArgument, out host, out port) && port == 0)
        {
            port = Protocol.ListServerPort;
        }
        if (host.Length == 0)
        {
            return null;
        }
        ListServerAnnouncer? announcer = ListServerAnnouncer.Start(host, port, () => _remote.Listing);
        if (announcer == null)
        {
            Log.Write(LogSeverity.Warning, $"Not a list server address: {_listServerArgument ?? NetworkAddress.Join(host, port)}");
        }
        return announcer;
    }

    private void LoadIni(string path)
    {
        IniReader ini = new();
        if (!ini.Open(path))
        {
            return;
        }
        while (ini.ReadHeader())
        {
            if (ini.IsHeader(IniHeaderGame))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("Data path"))
                    {
                        DataFolder.Open(ini.Value);
                    }
                }
            }
            else if (ini.IsHeader(IniHeaderListServer))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("hostname"))
                    {
                        _listServerHost = ini.Value;
                    }
                    else if (ini.IsValue("port"))
                    {
                        _listServerPort = ini.GetInt(0);
                    }
                }
            }
        }
    }

    private bool ConfigureSession()
    {
        if (!_config.Validate())
        {
            return false;
        }
        _config.Write();

        Log.Write(
            LogSeverity.Trace1,
            $"Session \"{_config.Name}\": {_config.MaxPlayers} players, password {(_config.Password.Length != 0 ? "set" : "none")}, new players {(_config.AllowNewPlayers ? "allowed" : "refused")}, PvP {(_config.AllowPvp ? "on" : "off")}, several characters per account {(_config.MultipleCharacters ? "on" : "off")}.");
        return true;
    }

    private ServerStartupInfo StartupInfo(string iniPath) => new()
    {
        Client = _remote,
        ChatClient = _remote,
        IniPath = iniPath,
        MaxPlayers = _config.MaxPlayers,
        Port = _port,
        AllowPvp = _config.AllowPvp,
        AllowNewPlayers = _config.AllowNewPlayers,
        MultipleCharacters = _config.MultipleCharacters,
    };

    private void Shutdown()
    {
        Log.Write(LogSeverity.Trace1, "Please wait while the server shuts down...");

        if (_logicThread != null)
        {
            _running = false;
            if (!_logicThread.Join(LogicThreadExitTimeout))
            {
                Log.Write(LogSeverity.Error, "The logic thread did not finish its frame within 60 seconds; the server stops without shutting down.");
                Environment.Exit(1);
            }
        }

        if (_frameCount > 0)
        {
            int median = 0;
            for (int counted = 0; median < FrameBuckets - 1; ++median)
            {
                counted += _frameBuckets[median];
                if (counted * 2 >= _frameCount)
                {
                    break;
                }
            }

            Log.Write(LogSeverity.Trace1, Invariant(
                $"Frame time: median {median / 1000.0:F3} ms, average {Timing.Seconds(_frameTicks) * 1000.0 / _frameCount:F3} ms, at most {Timing.Seconds(_longestFrameTicks) * 1000.0:F3} ms, over {_frameCount} frames."));
        }

        ServerModule.Current.Server.Shutdown();
    }

    private void RunLogicThread()
    {
        LoadMessageOfTheDay();
        Log.Write(LogSeverity.Trace1, "Server running, ready for log in.");

        long lastFrameTicks = Timing.ReadTicks();
        long lastStatus = Environment.TickCount64;
        GameRandom.Seed(unchecked((int)Environment.TickCount64));

        while (_running)
        {
            long now = Timing.ReadTicks();
            double elapsed = Timing.Seconds(now - lastFrameTicks);
            if (elapsed < FramePeriod)
            {
                Thread.Sleep(DoubleToInt((FramePeriod - elapsed) * 1000.0));
            }
            else if (elapsed > FramePeriodWarning)
            {
                Log.Write(LogSeverity.Trace1, Invariant($"{_frameCount}: {elapsed:F6}"));
            }

            long frameStart = Environment.TickCount64;
            lastFrameTicks = now;
            Timing.Read();

            long workStart = Timing.ReadTicks();
            ServerModule.Current.Server.Update();
            Timing.UpdateGlobalTime(elapsed);
            ServerModule.Current.Server.ElapseTime((float)elapsed);
            long workTicks = Timing.ReadTicks() - workStart;

            _frameTicks += workTicks;
            _longestFrameTicks = Math.Max(_longestFrameTicks, workTicks);
            double microseconds = Timing.Seconds(workTicks) * 1000000.0;
            ++_frameBuckets[microseconds < FrameBuckets ? DoubleToInt(microseconds) : FrameBuckets - 1];

            Timing.Read();
            ++_frameCount;

            long frameEnd = Environment.TickCount64;
            _loadSamples[_loadIndex] = (int)(frameEnd - frameStart);
            _loadIndex = (_loadIndex + 1) % LoadSamples;

            if (frameEnd - lastStatus >= StatusIntervalMilliseconds)
            {
                lastStatus = frameEnd;
                _bandwidthLog?.Sample(_remote);
                UpdateConsoleTitle();
            }
        }
    }

    private void UpdateConsoleTitle() => Platform.Host.SetTitle(
        $"LibertyServer - {_config.Name} - Players: {ServerModule.Current.Players.ActiveCount}/{_config.MaxPlayers} - Load: {_loadSamples.Sum() / LoadSamples} msec");

    private static void LoadMessageOfTheDay()
    {
        string text;
        try
        {
            text = File.ReadAllText(ServerModule.Current.Players.MakeLocalUserPath(MessageOfTheDayFile));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        if (text.Length > MessageOfTheDayMaxCharacters)
        {
            text = text[..MessageOfTheDayMaxCharacters];
        }
        ServerModule.Current.Players.SetMessageOfTheDay(ref text);
    }

    private static void PrintUsage()
    {
        Console.Write((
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
            "  -l<file>              copy the log to a file\n" +
            "  -b[file]              write per-second transport statistics\n" +
            "  -p<port>              listen port\n" +
            "  -listserver <host[:port]>\n" +
            "                        announce the server to a list server (default:\n" +
            "                        [ListServer] of Liberty.ini; needs internet = true)\n" +
            "  -census <file>        write the data census to the file once started, then stop\n" +
            "\n" +
            "Press Ctrl+C to shut the server down.\n").Replace("\n", "\r\n"));
    }
}
