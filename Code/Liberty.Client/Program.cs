using System;
using System.Diagnostics;
using Liberty.Client.Bases;
using Liberty.Client.Screens;

namespace Liberty.Client;

public static class Program
{
    public static int Run(string? commandLine = null)
    {
        RegisterEventHandlers();
        return RunGame(commandLine);
    }

    private static void RegisterEventHandlers()
    {
        new ClientMain.ApplicationHandler();
        new Chat.ChatHandler();
        new HotspotMouse.LocalHandler();
    }

    public static nint ImageBase => (Process.GetCurrentProcess().MainModule ??
        throw new InvalidOperationException("The process has no main module.")).BaseAddress;

    public static int RunGame(string? commandLine = null)
    {
        LoginManager.Create();
        int result = RunWinMain(commandLine);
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

    internal static int RunWinMain(string? commandLine) =>
        ClientMain.WinMain(ImageBase, commandLine ?? SkipProgramName(Environment.CommandLine));
}
