using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Liberty.Platform.Interop;

public static partial class DbgHelp
{
    public const uint CrashDumpType = 0x1 | 0x4 | 0x40 | 0x1000 | 0x20;

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct MinidumpExceptionInformation
    {
        public uint ThreadId;
        public nint ExceptionPointers;
        public int ClientPointers;
    }

    [LibraryImport("dbghelp.dll")]
    public static partial int MiniDumpWriteDump(nint process, uint processId, SafeFileHandle file, uint type,
        in MinidumpExceptionInformation exception, nint userStream, nint callback);

    [LibraryImport("dbghelp.dll")]
    public static partial int MiniDumpWriteDump(nint process, uint processId, SafeFileHandle file, uint type,
        nint exception, nint userStream, nint callback);
}
