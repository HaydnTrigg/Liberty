namespace Liberty.Server;

internal static class ServerLog
{
    internal const string ErrorLogFile = "LibertyServer-errors.log";
    internal static GameLog.Handler s_previousHandler = GameLog.Sink;

    internal const int GeneralLogKind = 65536;

    private const int ChatMarkerIndex = 5;

    internal static readonly object s_logLock = new();

    public static void Install()
    {
        lock (s_logLock)
        {
            s_previousHandler = GameLog.Sink;
            GameLog.Sink = Write;
        }
    }

    public static void Remove()
    {
        lock (s_logLock)
        {
            if (GameLog.Sink == (GameLog.Handler)Write)
            {
                GameLog.Sink = s_previousHandler;
            }
        }
    }

    public static void OpenErrorLog()
    {
        string? folder = global::Liberty.Platform.UserFolders.Get(global::Liberty.Platform.UserFolder.Logs);
        if (string.IsNullOrEmpty(folder))
        {
            return;
        }
        string path = global::System.IO.Path.Join(folder, ErrorLogFile);
        string header = $"****** New Log (Version {ServerVersion.Major()}.{ServerVersion.Minor()} Build {ServerVersion.Build()}) ******";
        global::Liberty.Platform.Log.OpenFile(path, global::Liberty.Platform.LogSeverity.Error, true, header);
    }

    public static void Write(global::Liberty.Platform.LogSeverity severity, string message)
    {
        lock (s_logLock)
        {
            ServerApplication? application = ServerApplication.Current;
            if (application != null && severity <= application.Settings.LogLevel &&
                (severity == global::Liberty.Platform.LogSeverity.Fatal || application.Settings.LogKinds.Contains(GeneralLogKind)))
            {
                global::Liberty.Platform.LogStyle style = message.Length > ChatMarkerIndex && message[ChatMarkerIndex] == '>' ? global::Liberty.Platform.LogStyle.Chat : global::Liberty.Platform.LogStyle.Normal;
                global::Liberty.Platform.Log.Write(severity,
                    message.TrimEnd(' ', '\t', '\n', '\v', '\f', '\r'), style);
            }
        }
    }
}
