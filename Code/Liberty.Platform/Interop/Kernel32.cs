using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

public static partial class Kernel32
{
    public const uint CreateWaitableTimerHighResolution = 0x00000002;
    public const uint TimerAllAccess = 0x001F0003;
    public const uint Infinite = 0xFFFFFFFF;
    public const uint StartUseShowWindow = 0x00000001;

    [StructLayout(LayoutKind.Sequential)]
    public struct StartupInfo
    {
        public uint Size;
        public nint Reserved;
        public nint Desktop;
        public nint Title;
        public uint X;
        public uint Y;
        public uint Width;
        public uint Height;
        public uint ConsoleColumns;
        public uint ConsoleRows;
        public uint FillAttribute;
        public uint Flags;
        public ushort ShowWindow;
        public ushort Reserved2Size;
        public nint Reserved2;
        public nint StandardInput;
        public nint StandardOutput;
        public nint StandardError;
    }

    [LibraryImport("kernel32.dll")]
    public static partial void GetStartupInfoW(out StartupInfo info);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint GetModuleHandleW(string? name);

    [LibraryImport("kernel32.dll")]
    public static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    public static partial uint GetCurrentThreadId();

    [LibraryImport("kernel32.dll")]
    public static partial nint CreateWaitableTimerExW(nint attributes, nint name, uint flags, uint access);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWaitableTimer(nint timer, in long dueTime, int period, nint completion, nint argument,
        [MarshalAs(UnmanagedType.Bool)] bool resume);

    [LibraryImport("kernel32.dll")]
    public static partial uint WaitForSingleObject(nint handle, uint milliseconds);

    [StructLayout(LayoutKind.Sequential)]
    public struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [LibraryImport("kernel32.dll")]
    public static partial int GlobalMemoryStatusEx(ref MemoryStatusEx status);

    public const uint InvalidFileAttributes = 0xFFFFFFFF;

    public const nint InvalidHandle = -1;

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct FindData
    {
        public uint FileAttributes;
        public ulong CreationTime;
        public ulong LastAccessTime;
        public ulong LastWriteTime;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint Reserved0;
        public uint Reserved1;
        public PathBuffer FileName;
        public AlternateNameBuffer AlternateFileName;

        public readonly string Name
        {
            get
            {
                ReadOnlySpan<char> name = MemoryMarshal.Cast<ushort, char>((ReadOnlySpan<ushort>)FileName);
                int end = name.IndexOf('\0');
                return new string(end < 0 ? name : name[..end]);
            }
        }
    }

    [InlineArray(260)]
    public struct PathBuffer
    {
        private ushort element;
    }

    [InlineArray(14)]
    public struct AlternateNameBuffer
    {
        private ushort element;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "FindFirstFileW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint FindFirstFile(string fileName, out FindData data);

    [LibraryImport("kernel32.dll", EntryPoint = "FindNextFileW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FindNextFile(nint find, out FindData data);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FindClose(nint find);

    [LibraryImport("kernel32.dll", EntryPoint = "GetFileAttributesW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint GetFileAttributes(string fileName);
}
