using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Liberty.Platform.Interop;

namespace Liberty.Platform;

internal static class CrashDumps
{
    private static string s_program = "Liberty";
    private static int s_written;

    public static void Install(string program)
    {
        CrashDumps.s_program = program;
        AppDomain.CurrentDomain.UnhandledException += (_, _) => Write();
    }

    private static void Write()
    {
        if (Interlocked.Exchange(ref s_written, 1) != 0)
        {
            return;
        }
        try
        {
            string folder = Path.Combine(AppContext.BaseDirectory, "crashes");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"{s_program}_{DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}.dmp");
            using FileStream file = new(path, FileMode.Create, FileAccess.Write);
            DbgHelp.MinidumpExceptionInformation exception = new()
            {
                ThreadId = Kernel32.GetCurrentThreadId(),
                ExceptionPointers = Marshal.GetExceptionPointers(),
            };
            if (exception.ExceptionPointers != 0)
            {
                DbgHelp.MiniDumpWriteDump(Kernel32.GetCurrentProcess(), (uint)Environment.ProcessId, file.SafeFileHandle, DbgHelp.CrashDumpType,
                    exception, 0, 0);
            }
            else
            {
                DbgHelp.MiniDumpWriteDump(Kernel32.GetCurrentProcess(), (uint)Environment.ProcessId, file.SafeFileHandle, DbgHelp.CrashDumpType,
                    0, 0, 0);
            }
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
