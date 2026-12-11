using Liberty.Platform;

namespace Liberty.Game;

public static class GameLog
{
    public delegate void Handler(LogSeverity severity, string message);

    public static Handler Sink { get; set; } = WriteToLog;

    public static void Error(string message) => Sink(LogSeverity.Error, message);

    public static void Warning(string message) => Sink(LogSeverity.Warning, message);

    public static void Notice(string message) => Sink(LogSeverity.Notice, message);

    public static void Trace(string message) => Sink(LogSeverity.Trace1, message);

    public static void WriteToLog(LogSeverity severity, string message)
    {
        Log.Write(severity, message.TrimEnd(' ', '\t', '\n', '\v', '\f', '\r'));
    }
}
