using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

internal static class CrashDumps
{
    private static string program = "Liberty";
    private static int written;

    public static void Install(string program)
    {
        CrashDumps.program = program;
        AppDomain.CurrentDomain.UnhandledException += (_, _) => Write();
    }

    private static unsafe void Write()
    {
        if (Interlocked.Exchange(ref written, 1) != 0)
        {
            return;
        }
        try
        {
            string folder = Path.Combine(AppContext.BaseDirectory, "crashes");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"{program}_{DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}.dmp");
            using FileStream file = new(path, FileMode.Create, FileAccess.Write);
            DbgHelp.MinidumpExceptionInformation exception = new()
            {
                ThreadId = Kernel32.GetCurrentThreadId(),
                ExceptionPointers = Marshal.GetExceptionPointers(),
            };
            DbgHelp.MiniDumpWriteDump(Kernel32.GetCurrentProcess(), (uint)Environment.ProcessId, file.SafeFileHandle, DbgHelp.CrashDumpType,
                exception.ExceptionPointers != 0 ? &exception : null, 0, 0);
            Console.Error.WriteLine($"Crash: dump written to {path}");
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
