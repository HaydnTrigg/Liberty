
namespace Liberty.Server;
using static Liberty.Server.ServerLog_cpp;

public static partial class Globals
{
    internal const int GENERAL_LOG_KIND = 65536;

    internal static readonly object s_logMutex = new();

    public static void InstallServerLog()
    {
        lock (s_logMutex)
        {
            s_previousHandler = GameLog.Sink;
            GameLog.Sink = ServerLogf;
        }
    }

    public static void RemoveServerLog()
    {
        lock (s_logMutex)
        {
            if (GameLog.Sink == (GameLog.Handler)ServerLogf)
            {
                GameLog.Sink = s_previousHandler!;
            }
        }
    }

    public static void OpenServerErrorLog()
    {
        string? folder = global::Liberty.Platform.UserFolders.Get(global::Liberty.Platform.UserFolder.Logs);
        if (string.IsNullOrEmpty(folder))
        {
            return;
        }
        string path = global::System.IO.Path.Join(folder, ERROR_LOG_FILE);
        string header = $"****** New Log (Version {VersionMajor()}.{VersionMinor()} Build {VersionBuild()}) ******";
        global::Liberty.Platform.Log.OpenFile(path, global::Liberty.Platform.LogSeverity.Error, true, header);
    }

    public static void ServerLogf(global::Liberty.Platform.LogSeverity severity, string message)
    {
        lock (s_logMutex)
        {
            bool show = g_app != null && (int)severity <= g_app.m_settings.m_logLevel;
            if (show && severity != global::Liberty.Platform.LogSeverity.Fatal)
            {
                show = g_app!.m_settings.m_logKinds.Contains(GENERAL_LOG_KIND);
            }

            if (show)
            {
                int style = message.Length > 5 && message[5] == '>' ? (int)global::Liberty.Platform.LogStyle.Chat : (int)global::Liberty.Platform.LogStyle.Normal;
                global::Liberty.Platform.Log.Write(severity,
                    message.TrimEnd(' ', '\t', '\n', '\v', '\f', '\r'), (global::Liberty.Platform.LogStyle)style);
            }
        }
    }
}

internal static partial class ServerLog_cpp
{
    internal const string ERROR_LOG_FILE = "LibertyServer-errors.log";
    internal static GameLog.Handler? s_previousHandler = null;
}
