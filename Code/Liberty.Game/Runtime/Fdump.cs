using Liberty.Platform;

namespace Liberty.Game.Runtime;

public static class Fdump
{
    public const int SEV_FATAL = 0;

    public const int SEV_ERROR = 1;

    public const int SEV_WARNING = 2;

    public const int SEV_NOTICE = 3;

    public const int SEV_TRACE_1 = 4;

    public const int ERR_GENERAL = 65536;

    public const int ERR_SEV_BITS = 4;

    public delegate void Handler(uint code, string format, params object?[] args);

    public static Handler FDUMP { get; set; } = WriteToLog;

    public static uint ErrorCode(int kind, int severity) => (uint)(severity & 0xF) | ((uint)kind << 4);

    public static void Report(uint code, string format, params object?[] args) => FDUMP(code, format, args);

    public static void WriteToLog(uint code, string format, params object?[] args)
    {
        Log.Write((LogSeverity)(code & 0xF), CFormat.Sprintf(format, args).TrimEnd(' ', '\t', '\n', '\v', '\f', '\r'));
    }
}
