using Liberty.Platform;

namespace Liberty.Game.Runtime;

public static class Fdump
{
    public const int SEV_FATAL = 0;

    public const int SEV_ERROR = 1;

    public const int SEV_WARNING = 2;

    public const int SEV_NOTICE = 3;

    public const int SEV_TRACE_1 = 4;

    public const int SEV_TRACE_2 = 5;

    public const int SEV_TRACE_3 = 6;

    public const int SEV_TRACE_4 = 7;

    public const int SEV_TRACE_5 = 8;

    public const int ERR_MISSION = 0;

    public const int ERR_NETWORK = 1;

    public const int ERR_RULES = 2;

    public const int ERR_GENERAL = 65536;

    public const int ERR_FILE = ERR_GENERAL + 1;

    public const int ERR_MEMORY = ERR_GENERAL + 2;

    public const int ERR_CORRUPT = ERR_GENERAL + 3;

    public const int ERR_ASSERT = ERR_GENERAL + 4;

    public const int ERR_BADPARAM = ERR_GENERAL + 5;

    public const int ERR_PERFORMANCE = ERR_GENERAL + 6;

    public const int ERR_PARSER = ERR_GENERAL + 7;

    public const int ERR_UNREACHABLE = ERR_GENERAL + 8;

    public const int ERR_NOT_IMPLEMENTED = ERR_GENERAL + 9;

    public const int ERR_SEV_BITS = 4;

    public delegate int Handler(uint code, string format, params object?[] args);

    public static Handler FDUMP { get; set; } = WriteToLog;

    public static uint ErrorCode(int kind, int severity) => (uint)(severity & 0xF) | ((uint)kind << 4);

    public static int Severity(uint code) => unchecked((int)(code << (32 - ERR_SEV_BITS))) >> (32 - ERR_SEV_BITS);

    public static int Kind(uint code) => unchecked((int)code) >> ERR_SEV_BITS;

    public static int Report(uint code, string format, params object?[] args) => FDUMP(code, format, args);

    public static int Report(int kind, int severity, string format, params object?[] args) =>
        Report(ErrorCode(kind, severity), format, args);

    public static int WriteToLog(uint code, string format, params object?[] args)
    {
        Log.Write((LogSeverity)(code & 0xF), (int)(code >> 4), CFormat.Sprintf(format, args).TrimEnd(' ', '\t', '\n', '\v', '\f', '\r'));
        return 0;
    }
}
