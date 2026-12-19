using System;
using Liberty.Platform;

namespace Liberty.Host;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        Platform.Host.Start(new HostOptions("Lancer", HostKind.Client));
        try
        {
            return Client.Program.Run();
        }
        finally
        {
            Platform.Host.Stop();
        }
    }
}
