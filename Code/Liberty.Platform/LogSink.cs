namespace Liberty.Platform;

internal abstract class LogSink
{
    public abstract void Write(LogSeverity severity, LogStyle style, string text);

    public virtual void Close()
    {
    }
}
