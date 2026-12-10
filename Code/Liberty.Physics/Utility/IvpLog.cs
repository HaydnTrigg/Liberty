using Liberty.Platform;

namespace Liberty.Physics;

public static class IvpLog
{
	public static void Info(string message) => Log.Notice(message.TrimEnd('\n'));

	public static void Warning(string message) => Log.Warning(message.TrimEnd('\n'));

	public static void Error(string message) => Log.Error(message.TrimEnd('\n'));
}
