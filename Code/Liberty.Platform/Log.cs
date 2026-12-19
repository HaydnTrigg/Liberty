using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Liberty.Platform;

public static class Log
{
    private static readonly Lock s_sync = new();
    private static readonly bool s_consoleColors = !Console.IsOutputRedirected;
    private static readonly List<LogFile> s_files = [];
    private static readonly HashSet<string> s_onceKeys = [];

    public static LogSeverity MaxSeverity { get; set; } = LogSeverity.Trace5;

    public static void Write(LogSeverity severity, string text)
    {
        if (severity > MaxSeverity)
        {
            return;
        }
        text = text.TrimEnd(' ', '\t', '\n', '\v', '\f', '\r');
        lock (s_sync)
        {
            WriteConsole(severity, text);
            foreach (LogFile file in s_files)
            {
                file.Write(severity, text);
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
        StreamWriter writer;
        try
        {
            writer = new(new FileStream(path, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Warning($"Could not open the log file {path}: {exception.Message}");
            return false;
        }
        lock (s_sync)
        {
            s_files.Add(new LogFile(writer, maxSeverity, header));
        }
        return true;
    }

    internal static void CloseFiles()
    {
        lock (s_sync)
        {
            foreach (LogFile file in s_files)
            {
                file.Close();
            }
            s_files.Clear();
        }
    }

    public static string ReportText(LogSeverity severity, string text, string file, int line) =>
        $"{Path.GetFileName(file)}({line}) : {Label(severity)}: {text}";

    private static void Report(LogSeverity severity, string text, string file, int line) =>
        Write(severity, ReportText(severity, text, file, line));

    private static void WriteConsole(LogSeverity severity, string text)
    {
        bool colored = s_consoleColors && severity <= LogSeverity.Warning;
        if (colored)
        {
            Console.ForegroundColor = severity == LogSeverity.Warning ? ConsoleColor.Yellow : ConsoleColor.Red;
        }
        Console.Out.WriteLine(text);
        if (colored)
        {
            Console.ResetColor();
        }
    }

    private static string Label(LogSeverity severity) => severity switch
    {
        LogSeverity.Fatal => "FATAL",
        LogSeverity.Error => "ERROR",
        LogSeverity.Warning => "WARNING",
        LogSeverity.Notice => "NOTICE",
        _ => $"TRACE_{severity - LogSeverity.Trace1 + 1}",
    };

    private sealed class LogFile(StreamWriter writer, LogSeverity maxSeverity, string? header)
    {
        private int _lineCount;

        public void Write(LogSeverity severity, string text)
        {
            if (severity > maxSeverity)
            {
                return;
            }
            if (header == null)
            {
                writer.WriteLine(text);
                return;
            }
            if (_lineCount == 0)
            {
                writer.WriteLine(header);
            }
            _lineCount++;
            writer.WriteLine($"{_lineCount,6:x}: {text}");
        }

        public void Close() => writer.Dispose();
    }
}
