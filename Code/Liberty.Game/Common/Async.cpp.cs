using static Liberty.Game.Common.Async_cpp;

namespace Liberty.Game.Common;

public static partial class Globals
{
    public static void SafeWaitForSingleObject(object? handle, uint milliseconds)
    {
        uint result;
        do
        {
            if (!global::Liberty.Platform.MessagePump.Pump(out _))
            {
                return;
            }
            result = global::Liberty.Platform.MessagePump.Wait((global::System.Threading.WaitHandle)handle!, milliseconds);
        }
        while (result == 0 + 1);
    }
}

internal static partial class Async_cpp
{
}
