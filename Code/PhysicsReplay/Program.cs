using System;

namespace Liberty.Physics.Replay;

internal static class Program
{
	private const string Usage = "usage: PhysicsReplay <trace>";

	private static int Main(string[] args)
	{
		if (args.Length == 1 && !args[0].StartsWith("--"))
		{
			Platform.Host.Start(new Platform.HostOptions("PhysicsReplay", Platform.HostKind.Tool));
			try
			{
				return Replay.Run(args[0]);
			}
			finally
			{
				Platform.Host.Stop();
			}
		}
		Console.Error.WriteLine(Usage);
		return 2;
	}
}
