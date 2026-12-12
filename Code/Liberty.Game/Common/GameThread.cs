namespace Liberty.Game.Common;

public static class GameThread
{
    public static void WaitPumpingMessages(object? handle, uint milliseconds)
    {
        const uint MessagesArrived = 1;
        uint result;
        do
        {
            if (!global::Liberty.Platform.MessagePump.Pump(out _))
            {
                return;
            }
            result = global::Liberty.Platform.MessagePump.Wait((global::System.Threading.WaitHandle)handle!, milliseconds);
        }
        while (result == MessagesArrived);
    }
}
