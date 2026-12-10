using System;
using System.IO;
using System.Reflection;
using System.Text;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public sealed record PlatformOptions(string Program, bool Client);

public static class Platform
{
    public static bool IsStarted { get; private set; }

    public static PlatformOptions? Options { get; private set; }

    public const string SpewFileName = "FLSpew.txt";

    public static void Start(PlatformOptions options)
    {
        Options = options;
        CrashDumps.Install(options.Program);
        try
        {
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }
        catch (IOException)
        {
        }
        if (options.Client)
        {
            User32.SetProcessDpiAwarenessContext(User32.DpiAwarenessPerMonitorV2);
            Log.MaxSeverity = LogSeverity.Trace4;
            string? folder = UserFolders.Logs;
            if (folder != null)
            {
                Log.OpenFile(Path.Combine(folder, SpewFileName), LogSeverity.Trace4, append: false);
            }
        }
        IsStarted = true;
    }

    public static void Stop()
    {
        if (Options is { Client: false })
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string? name = assembly.GetName().Name;
                if (name is "Liberty.Graphics" or "Liberty.Rendering" or "Liberty.Audio" or "Liberty.Video")
                {
                    Log.Error($"{Options.Program} loaded {name}, an assembly of the client");
                }
            }
        }
        IsStarted = false;
        Log.CloseFiles();
    }

    public static void SetTitle(string title)
    {
        try
        {
            Console.Title = title;
        }
        catch (IOException)
        {
        }
    }

    public static unsafe MemoryStatus GetMemoryStatus()
    {
        Kernel32.MemoryStatusEx status = new() { Length = (uint)sizeof(Kernel32.MemoryStatusEx) };
        Kernel32.GlobalMemoryStatusEx(&status);
        return new MemoryStatus(status.TotalPhysical, status.AvailableVirtual);
    }
}

public readonly record struct MemoryStatus(ulong TotalPhysical, ulong AvailableVirtual);
