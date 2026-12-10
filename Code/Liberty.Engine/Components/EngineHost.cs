using Liberty.Engine.Scene;
using Liberty.Platform;

namespace Liberty.Engine.Components;

public static class EngineHost
{
    private static bool started;

    public static bool IsServer { get; private set; }

    public static IEngineServices? Engine { get; set; }

    public static void Start(bool server)
    {
        if (started)
        {
            return;
        }
        started = true;
        IsServer = server;
        Log.Trace(server ? "Engine: started for the server" : "Engine: started for the client");
    }

    public static void Stop()
    {
        started = false;
    }
}
