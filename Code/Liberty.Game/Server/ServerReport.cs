using Liberty.Platform;

namespace Liberty.Game.Server;

public static class ServerReport
{
    public static void Log(string message) =>
        Liberty.Platform.Log.Write(LogSeverity.Notice, "LOG: " + message);
}
