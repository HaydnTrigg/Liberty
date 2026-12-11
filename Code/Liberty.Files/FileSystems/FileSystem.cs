using System;
using System.Collections.Generic;
using System.Threading;

namespace Liberty.Files.FileSystems;

public abstract class FileSystem
{
    public const nint InvalidHandle = -1;

    public const uint InvalidValue = 0xFFFFFFFF;

    internal const int MaxPath = 260;

    private int references = 1;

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
        return false;
    }

    public abstract uint SetPosition(nint handle, int distance, int? distanceHigh, MoveMethod method, out int newHigh);

    public abstract uint GetSize(nint handle, out uint sizeHigh);

    public abstract nint FindFirst(string pattern, out FindData data);

    public abstract bool FindNext(nint find, out FindData data);

    public abstract void FindClose(nint find);

    public abstract uint GetAttributes(string name);

    public abstract bool SetCurrentDirectory(string path);

    public abstract string GetFileName();

    public abstract byte[]? MapView(nint handle, uint offset, uint count);

    protected virtual void Close()
    {
    }

    protected static byte[]? MapCopy(uint count, ReadInto read)
    {
        if (count == 0)
        {
            return null;
        }
        byte[] view = GC.AllocateUninitializedArray<byte>(checked((int)count));
        return read(view) ? view : null;
    }

    protected delegate bool ReadInto(Span<byte> buffer);
}

public enum GenResult
{
    Ok = 0,
    Generic = -1,
    InvalidParameters = -2,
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

public readonly struct FindData(uint attributes, string name)
{
    public uint Attributes { get; } = attributes;

    public string Name { get; } = name;
}

public static class FileAttribute
{
    public const uint Directory = 0x10;
    public const uint Archive = 0x20;
}
