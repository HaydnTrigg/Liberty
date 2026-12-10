using static Liberty.Game.Common.Async_cpp;

namespace Liberty.Game.Common;

public static partial class Async
{
    public partial class Action
    {
        protected virtual void Destruct()
        {
            if (@event != null)
            {
                @event.Dispose();
            }
        }

        public void Delete() => Destruct();
    }
}

public static partial class Async
{
    public static bool AddWork(Async.Action? action)
    {
        if (!action.autoDelete)
        {
            action.@event = new global::System.Threading.AutoResetEvent(false);
        }
        action.run();
        if (action.autoDelete)
        {
            action.Delete();
        }
        else
        {
            action.@event!.Set();
        }
        return true;
    }

    public static void Startup()
    {
        async_users++;
    }

    public static void Shutdown()
    {
        async_users--;
    }

    public static void DumpWorkQueue()
    {
    }

    public static int WorkQueueSize()
    {
        return 0;
    }
}

public static partial class Globals
{
    public static uint SafeWaitForSingleObject(object? handle, uint milliseconds)
    {
        uint result;
        do
        {
            if (!global::Liberty.Platform.MessagePump.Pump(out int exitCode))
            {
                return 258;
            }
            result = global::Liberty.Platform.MessagePump.Wait((global::System.Threading.WaitHandle)handle!, milliseconds);
        }
        while (result == 0 + 1);
        return result;
    }
}

internal static partial class Async_cpp
{
    internal static int async_users = 0;
}
