using Liberty.Platform;

namespace Liberty.Game.Server;

public static class ServerReport
{
    public static void Log(string message) =>
        GameLog.Write(LogSeverity.Notice, "LOG: " + message);
}
