using Liberty.Client.Bases;
using Liberty.Client.Screens;

namespace Liberty.Client;

public static class Program
{
    public static int Run()
    {
        RegisterEventHandlers();
        return RunGame();
    }

    private static void RegisterEventHandlers()
    {
        new ClientMain.ApplicationHandler();
        new Chat.ChatHandler();
        new HotspotMouse.LocalHandler();
    }

    public static nint ImageBase => (global::System.Diagnostics.Process.GetCurrentProcess().MainModule ??
        throw new global::System.InvalidOperationException("The process has no main module.")).BaseAddress;

    public static int RunGame()
    {
        LoginManager.Create();
        int result = RunWinMain();
        LoginManager.Destroy();
        return result;
    }

    internal static string SkipProgramName(string line)
    {
        int position = 0;
        bool quoted = false;
        while (position < line.Length && (quoted || line[position] is not (' ' or '\t')))
        {
            if (line[position] == '"')
            {
                quoted = !quoted;
            }
            position++;
        }
        while (position < line.Length && line[position] is ' ' or '\t')
        {
            position++;
        }
        return line.Substring(position);
    }

    internal static int RunWinMain()
    {
        return ClientMain.WinMain(ImageBase, SkipProgramName(global::System.Environment.CommandLine));
    }
}
