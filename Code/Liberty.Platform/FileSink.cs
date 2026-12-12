using System;
using System.IO;

namespace Liberty.Platform;

internal sealed class FileSink(StreamWriter writer, LogSeverity maxSeverity, string? header) : LogSink
{
    private int _lineCount;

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
        if (_lineCount == 0)
        {
            writer.WriteLine(header);
        }
        _lineCount++;
        writer.WriteLine($"{_lineCount,6:x}: {text}");
    }

    public override void Close() => writer.Dispose();
}
