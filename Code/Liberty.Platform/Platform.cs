using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

public sealed record PlatformOptions(string Program, bool Client);

public static class Platform
{
    public static PlatformOptions? Options { get; private set; }

    public const string SpewFileName = "FLSpew.txt";

    public static CultureInfo UserCulture => userCulture ?? CultureInfo.CurrentCulture;

    private static CultureInfo? userCulture;

    public static void Start(PlatformOptions options)
    {
        UseInvariantCulture();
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
    }

    public static void UseInvariantCulture()
    {
        userCulture ??= CultureInfo.CurrentCulture;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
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

    public static MemoryStatus GetMemoryStatus()
    {
        Kernel32.MemoryStatusEx status = new() { Length = (uint)Marshal.SizeOf<Kernel32.MemoryStatusEx>() };
        Kernel32.GlobalMemoryStatusEx(ref status);
        return new MemoryStatus(status.TotalPhysical, status.AvailableVirtual);
    }
}

public readonly record struct MemoryStatus(ulong TotalPhysical, ulong AvailableVirtual);
