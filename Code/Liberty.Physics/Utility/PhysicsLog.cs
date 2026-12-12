using System;
using Liberty.Platform;

namespace Liberty.Physics.Utility;

internal static class PhysicsLog
{
	public const string NoError = null;

	public static Exception FatalError() => throw new InvalidOperationException("IVP fatal error");

	public static void Message(string message)
	{
		Info(message);
	}

	public static void Info(string message) => Log.Notice(message.TrimEnd('\n'));

	public static void Error(string message) => Log.Error(message.TrimEnd('\n'));
}
