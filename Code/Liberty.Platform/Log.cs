using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Liberty.Platform;

public static class Log
{
    private static readonly Lock s_sync = new();
    private static readonly List<LogSink> s_sinks = [new ConsoleSink()];
    private static readonly HashSet<string> s_onceKeys = [];

    public static LogSeverity MaxSeverity { get; set; } = LogSeverity.Trace5;

    public static void Write(LogSeverity severity, string text, LogStyle style = LogStyle.Normal)
    {
        if (severity > MaxSeverity)
        {
            return;
        }
        lock (s_sync)
        {
            foreach (LogSink sink in s_sinks)
            {
                sink.Write(severity, style, text);
            }
        }
    }

    public static void Once(LogSeverity severity, string key, string text)
    {
        lock (s_sync)
        {
            if (!s_onceKeys.Add(key))
            {
                return;
            }
        }
        Write(severity, text);
    }

    public static void Fatal(string text, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Report(LogSeverity.Fatal, text, file, line);

    public static void Error(string text, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Report(LogSeverity.Error, text, file, line);

    public static void Warning(string text, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Report(LogSeverity.Warning, text, file, line);

    public static void Notice(string text, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Report(LogSeverity.Notice, text, file, line);

    public static void Trace(string text, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Report(LogSeverity.Trace1, text, file, line);

    public static bool OpenFile(string path, LogSeverity maxSeverity, bool append, string? header = null)
    {
        FileSink? sink = FileSink.Open(path, maxSeverity, append, header);
        if (sink == null)
        {
            return false;
        }
        lock (s_sync)
        {
            s_sinks.Add(sink);
        }
        return true;
    }

    internal static void CloseFiles()
    {
        lock (s_sync)
        {
            for (int sinkIndex = s_sinks.Count - 1; sinkIndex >= 0; sinkIndex--)
            {
                if (s_sinks[sinkIndex] is not ConsoleSink)
                {
                    s_sinks[sinkIndex].Close();
                    s_sinks.RemoveAt(sinkIndex);
                }
            }
        }
    }

    public static string ReportText(LogSeverity severity, string text, string file, int line) =>
        $"{System.IO.Path.GetFileName(file)}({line}) : {Label(severity)}: {text}";

    private static void Report(LogSeverity severity, string text, string file, int line) =>
        Write(severity, ReportText(severity, text, file, line));

    private static string Label(LogSeverity severity) => severity switch
    {
        LogSeverity.Fatal => "FATAL",
        LogSeverity.Error => "ERROR",
        LogSeverity.Warning => "WARNING",
        LogSeverity.Notice => "NOTICE",
        _ => $"TRACE_{severity - LogSeverity.Trace1 + 1}",
    };
}
