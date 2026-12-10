using System.Runtime.CompilerServices;

namespace Liberty.Platform.Interop;

public static class HResult
{
    public const int Ok = 0;

    public static bool Succeeded(int result) => result >= 0;

    public static bool Check(int result, string what, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (result >= 0)
        {
            return true;
        }
        Log.Error($"{what} failed: 0x{result:X8}", file, line);
        return false;
    }
}
