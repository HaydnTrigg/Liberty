using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Liberty.Files.FileSystems;

public abstract class FileSystem
{
    public const nint InvalidHandle = -1;

    public const uint InvalidValue = 0xFFFFFFFF;

    internal const int MaxPath = 260;

    private int references = 1;

    public uint LastError { get; protected set; }

    public void AddReference() => Interlocked.Increment(ref references);

    public void Release()
    {
        if (Interlocked.Decrement(ref references) == 0)
        {
            Close();
        }
    }

    public abstract GenResult CreateInstance(OpenDescription description, out FileSystem? created);

    public abstract nint OpenChild(OpenDescription description);

    public abstract bool CloseHandle(nint handle);

    public abstract bool Read(nint handle, Span<byte> buffer, out uint read);

    public virtual bool Write(nint handle, ReadOnlySpan<byte> buffer, out uint written)
    {
        written = 0;
        LastError = Win32Error.AccessDenied;
        return false;
    }

    public abstract uint SetPosition(nint handle, int distance, int? distanceHigh, MoveMethod method, out int newHigh);

    public abstract uint GetSize(nint handle, out uint sizeHigh);

    public abstract nint FindFirst(string pattern, out FindData data);

    public abstract bool FindNext(nint find, out FindData data);

    public abstract bool FindClose(nint find);

    public abstract uint GetAttributes(string name);

    public abstract bool SetCurrentDirectory(string path);

    public virtual bool CreateDirectory(string path)
    {
        LastError = Win32Error.AccessDenied;
        return false;
    }

    public abstract string GetFileName();

    public abstract bool GetAbsolutePath(string input, int size, out string output);

    public abstract nint MapView(nint handle, uint offset, uint count);

    public bool UnmapView(nint address)
    {
        if (MappedViews.Remove(address))
        {
            return true;
        }
        LastError = Win32Error.InvalidAddress;
        return false;
    }

    public byte[]? MapViewBytes(nint handle, uint offset, uint count)
    {
        nint address = MapView(handle, offset, count);
        return address != 0 ? MappedViews.Get(address) : null;
    }

    public bool UnmapView(byte[] view) => UnmapView(Marshal.UnsafeAddrOfPinnedArrayElement(view, 0));

    protected virtual void Close()
    {
    }

    protected nint MapCopy(uint count, ReadInto read)
    {
        if (count == 0)
        {
            LastError = Win32Error.FileInvalid;
            return 0;
        }
        byte[] view = GC.AllocateUninitializedArray<byte>(checked((int)count), pinned: true);
        if (!read(view))
        {
            return 0;
        }
        return MappedViews.Add(view);
    }

    protected delegate bool ReadInto(Span<byte> buffer);

    private static class MappedViews
    {
        private static readonly Lock Sync = new();
        private static readonly Dictionary<nint, byte[]> Views = [];

        public static nint Add(byte[] view)
        {
            nint address = Marshal.UnsafeAddrOfPinnedArrayElement(view, 0);
            lock (Sync)
            {
                Views.Add(address, view);
            }
            return address;
        }

        public static byte[]? Get(nint address)
        {
            lock (Sync)
            {
                return Views.GetValueOrDefault(address);
            }
        }

        public static bool Remove(nint address)
        {
            lock (Sync)
            {
                return Views.Remove(address);
            }
        }
    }
}

public enum GenResult
{
    Ok = 0,
    Generic = -1,
    InvalidParameters = -2,
    InterfaceUnsupported = -3,
    OutOfMemory = -4,
    FileError = -6,
}

public enum MoveMethod : uint
{
    Begin = 0,
    Current = 1,
    End = 2,
}

public sealed class OpenDescription(
    string? fileName,
    string? implementation = null,
    uint desiredAccess = OpenDescription.GenericRead,
    uint shareMode = OpenDescription.FileShareRead,
    uint creationDistribution = OpenDescription.OpenExisting,
    uint flagsAndAttributes = 0,
    nint findHandle = FileSystem.InvalidHandle)
{
    public const uint GenericRead = 0x80000000;
    public const uint GenericWrite = 0x40000000;
    public const uint FileShareRead = 1;
    public const uint OpenExisting = 3;

    public string? FileName { get; } = fileName;

    public string? Implementation { get; } = implementation;

    public uint DesiredAccess { get; } = desiredAccess;

    public uint ShareMode { get; } = shareMode;

    public uint CreationDistribution { get; } = creationDistribution;

    public uint FlagsAndAttributes { get; } = flagsAndAttributes;

    public nint FindHandle { get; } = findHandle;

    public OpenDescription WithImplementation(string? kind) =>
        new(FileName, kind, DesiredAccess, ShareMode, CreationDistribution, FlagsAndAttributes, FindHandle);
}

public readonly struct FindData(uint attributes, ulong creationTime, ulong lastAccessTime, ulong lastWriteTime, ulong size, string name)
{
    public uint Attributes { get; } = attributes;

    public ulong CreationTime { get; } = creationTime;

    public ulong LastAccessTime { get; } = lastAccessTime;

    public ulong LastWriteTime { get; } = lastWriteTime;

    public ulong Size { get; } = size;

    public string Name { get; } = name;
}

public static class Win32Error
{
    public const uint None = 0;
    public const uint FileNotFound = 2;
    public const uint InvalidHandle = 6;
    public const uint AccessDenied = 5;
    public const uint OutOfStructures = 84;
    public const uint InvalidParameter = 87;
    public const uint NegativeSeek = 131;
    public const uint BadPathName = 161;
    public const uint NoMoreFiles = 18;
    public const uint NotSupported = 50;
    public const uint InvalidAddress = 487;
    public const uint FileInvalid = 1006;
}

public static class FileAttribute
{
    public const uint Directory = 0x10;
    public const uint Archive = 0x20;
}
