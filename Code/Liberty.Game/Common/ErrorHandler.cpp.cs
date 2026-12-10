using static Liberty.Game.Common.ErrorHandler_cpp;

namespace Liberty.Game.Common;

public static partial class ErrorHandler
{
    public static void log_last_error(string? file, int line, int severity, string? format, uint error)
    {
        string? message = null;
        message = new global::System.ComponentModel.Win32Exception((int)error).Message + "\r\n";
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, severity), format!, file, line, message);
    }
}

internal static partial class ErrorHandler_cpp
{
}
