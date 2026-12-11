global using static Liberty.Game.Common.CommonInternal_h;

namespace Liberty.Game.Common;

public static partial class CommonInternal_h
{
    public static void COMMON_ERROR(string file, int line, string message) =>
        GameLog.Error($"{file}({line}) : *** ERROR: {message}");

    public static void COMMON_WARNING(string file, int line, string message) =>
        GameLog.Warning($"{file}({line}) : *** WARNING: {message}");
}
