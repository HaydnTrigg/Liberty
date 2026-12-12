using System.Runtime.CompilerServices;
using Liberty.Platform;

namespace Liberty.Game;

public static class GameLog
{
    public delegate void Handler(LogSeverity severity, string message);

    public static Handler Sink { get; set; } = WriteToLog;

    public static void Error(string message, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Report(LogSeverity.Error, message, file, line);

    public static void Warning(string message, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Report(LogSeverity.Warning, message, file, line);

    public static void Notice(string message, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Report(LogSeverity.Notice, message, file, line);

    public static void Trace(string message, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) =>
        Report(LogSeverity.Trace1, message, file, line);

    public static void Write(LogSeverity severity, string text) => Sink(severity, text);

    public static void WriteToLog(LogSeverity severity, string message)
    {
        Log.Write(severity, message.TrimEnd(' ', '\t', '\n', '\v', '\f', '\r'));
    }

    private static void Report(LogSeverity severity, string message, string file, int line) =>
        Sink(severity, Log.ReportText(severity, message, file, line));
}
