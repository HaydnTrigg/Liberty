using System;
using System.IO;

namespace Liberty.Platform;

internal abstract class LogSink
{
    public abstract void Write(LogSeverity severity, LogStyle style, string text);

    public virtual void Close()
    {
    }
}

internal sealed class ConsoleSink : LogSink
{
    private readonly bool colours = !Console.IsOutputRedirected;

    public override void Write(LogSeverity severity, LogStyle style, string text)
    {
        ConsoleColor? colour = style == LogStyle.Chat ? ConsoleColor.Cyan
            : severity <= LogSeverity.Error ? ConsoleColor.Red
            : severity == LogSeverity.Warning ? ConsoleColor.Yellow
            : null;
        if (!colours || colour is null)
        {
            Console.Out.WriteLine(text);
            return;
        }
        Console.ForegroundColor = colour.Value;
        Console.Out.WriteLine(text);
        Console.ResetColor();
    }
}

internal sealed class FileSink(StreamWriter writer, LogSeverity maxSeverity, string? header) : LogSink
{
    private int lineCount;

    public static FileSink? Open(string path, LogSeverity maxSeverity, bool append, string? header)
    {
        try
        {
            FileStream stream = new(path, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
            return new FileSink(new StreamWriter(stream) { AutoFlush = true }, maxSeverity, header);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warning($"Could not open the log file {path}: {exception.Message}");
            return null;
        }
    }

    public override void Write(LogSeverity severity, LogStyle style, string text)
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
        if (lineCount == 0)
        {
            writer.WriteLine(header);
        }
        lineCount++;
        writer.WriteLine($"{lineCount,6:x}: {text}");
    }

    public override void Close() => writer.Dispose();
}
