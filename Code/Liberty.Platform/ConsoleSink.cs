using System;

namespace Liberty.Platform;

internal sealed class ConsoleSink : LogSink
{
    private readonly bool _colors = !Console.IsOutputRedirected;

    public override void Write(LogSeverity severity, LogStyle style, string text)
    {
        ConsoleColor? color = style == LogStyle.Chat ? ConsoleColor.Cyan
            : severity <= LogSeverity.Error ? ConsoleColor.Red
            : severity == LogSeverity.Warning ? ConsoleColor.Yellow
            : null;
        if (!_colors || color is null)
        {
            Console.Out.WriteLine(text);
            return;
        }
        Console.ForegroundColor = color.Value;
        Console.Out.WriteLine(text);
        Console.ResetColor();
    }
}
