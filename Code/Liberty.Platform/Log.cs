using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Liberty.Platform;

public static class Log
{
    public const int GeneralKind = 65536;

    private static readonly Lock Sync = new();
    private static readonly List<LogSink> Sinks = [new ConsoleSink()];
    private static readonly HashSet<string> OnceKeys = [];

    public static LogSeverity MaxSeverity { get; set; } = LogSeverity.Trace5;

    public static void Write(LogSeverity severity, int kind, string text, LogStyle style = LogStyle.Normal)
    {
        if (severity > MaxSeverity)
        {
            return;
        }
        lock (Sync)
        {
            foreach (LogSink sink in Sinks)
            {
                sink.Write(severity, style, text);
            }
        }
    }

    public static void Once(LogSeverity severity, string key, string text)
    {
        lock (Sync)
        {
            if (!OnceKeys.Add(key))
            {
                return;
            }
        }
        Write(severity, GeneralKind, text);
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
        lock (Sync)
        {
            Sinks.Add(sink);
        }
        return true;
    }

    internal static void CloseFiles()
    {
        lock (Sync)
        {
            for (int sinkIndex = Sinks.Count - 1; sinkIndex >= 0; sinkIndex--)
            {
                if (Sinks[sinkIndex] is not ConsoleSink)
                {
                    Sinks[sinkIndex].Close();
                    Sinks.RemoveAt(sinkIndex);
                }
            }
        }
    }

    private static void Report(LogSeverity severity, string text, string file, int line) =>
        Write(severity, GeneralKind, $"{file}({line}) : {Label(severity)}: {text}");

    private static string Label(LogSeverity severity) => severity switch
    {
        LogSeverity.Fatal => "FATAL",
        LogSeverity.Error => "ERROR",
        LogSeverity.Warning => "WARNING",
        LogSeverity.Notice => "NOTICE",
        _ => $"TRACE_{severity - LogSeverity.Trace1 + 1}",
    };
}
