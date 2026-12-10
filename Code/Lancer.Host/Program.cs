using System;
using Liberty.Platform;

namespace Liberty.Lancer;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        Platform.Platform.Start(new PlatformOptions("Lancer", Client: true));
        try
        {
            return Client.Program.Run();
        }
        finally
        {
            Platform.Platform.Stop();
        }
    }
}
