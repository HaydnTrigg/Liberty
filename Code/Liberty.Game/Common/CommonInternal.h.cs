global using static Liberty.Game.Common.CommonInternal_h;

namespace Liberty.Game.Common;

public static partial class CommonInternal_h
{
    public static void COMMON_ERROR(string file, int line, string format, params object?[] args) =>
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: " + format, [file, line, .. args]);

    public static void COMMON_WARNING(string file, int line, string format, params object?[] args) =>
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: " + format, [file, line, .. args]);
}
