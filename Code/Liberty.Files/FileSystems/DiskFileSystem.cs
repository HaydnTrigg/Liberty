using System;
using System.IO;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;
using Microsoft.Win32.SafeHandles;

namespace Liberty.Files.FileSystems;

public sealed class DiskFileSystem : FileSystem
{
    private const uint FileFlagsKept = 0x80000000 | 0x10000000 | 0x08000000 | 0x04000000;

    private readonly int rootIndex;
    private readonly FileSystem? parent;
    private readonly nint file;
    private readonly bool isOpen;
    private string fileName;

    private DiskFileSystem(string fileName, int rootIndex, FileSystem? parent, nint file, bool isOpen)
    {
        this.fileName = fileName;
        this.rootIndex = rootIndex;
        this.parent = parent;
        this.file = file;
        this.isOpen = isOpen;
        parent?.AddReference();
    }

    internal static GenResult Create(OpenDescription description, FileSystem? parent, nint parentHandle, out FileSystem? created)
    {
        string name = description.FileName ?? "\\";
        if (parent != null)
        {
            created = new DiskFileSystem(name, 0, parent, parentHandle, isOpen: true);
            return GenResult.Ok;
        }

        created = null;
        uint attributes = Kernel32.GetFileAttributes(name);
        if (attributes == Kernel32.InvalidFileAttributes || (attributes & FileAttribute.Directory) == 0)
        {
            nint handle = OpenFile(name, description, out _);
            if (handle == InvalidHandle)
            {
                return GenResult.FileError;
            }
            created = new DiskFileSystem(name, 0, null, handle, isOpen: true);
            return GenResult.Ok;
        }
        created = Directory(name);
        return GenResult.Ok;
    }

    public override GenResult CreateInstance(OpenDescription description, out FileSystem? created)
    {
        created = null;
        if (isOpen)
        {
            return GenResult.Generic;
        }

        nint handle = OpenChild(description);
        if (handle == InvalidHandle)
        {
            string path = "\\";
            if (description.FileName != null)
            {
                if (!AbsolutePath(description.FileName, MaxPath - rootIndex, out string relative))
                {
                    return GenResult.FileError;
                }
                path = fileName[..rootIndex] + relative;
            }
            uint attributes = Kernel32.GetFileAttributes(path);
            if (attributes == Kernel32.InvalidFileAttributes || (attributes & FileAttribute.Directory) == 0)
            {
                return GenResult.FileError;
            }
            created = Directory(path);
            return GenResult.Ok;
        }

        if (description.Implementation != "DOS")
        {
            return FileSystemFactory.Create(description, this, handle, out created);
        }
        created = new DiskFileSystem(description.FileName ?? "\\", 0, null, handle, isOpen: true);
        return GenResult.Ok;
    }

    public override nint OpenChild(OpenDescription description)
    {
        if (isOpen || description.FileName == null || !ChildPath(description.FileName, out string path))
        {
            LastError = Win32Error.FileNotFound;
            return InvalidHandle;
        }
        uint attributes = Kernel32.GetFileAttributes(path);
        if (attributes != Kernel32.InvalidFileAttributes && (attributes & FileAttribute.Directory) != 0)
        {
            LastError = Win32Error.AccessDenied;
            return InvalidHandle;
        }
        nint handle = OpenFile(path, description, out uint error);
        if (handle == InvalidHandle)
        {
            LastError = error;
        }
        return handle;
    }

    public override bool CloseHandle(nint handle)
    {
        if (handle == 0 || handle == file)
        {
            LastError = Win32Error.InvalidHandle;
            return false;
        }
        if (parent != null)
        {
            return Forward(parent.CloseHandle(handle));
        }
        if (DiskHandles.Remove(handle) is DiskFile diskFile)
        {
            diskFile.Handle.Dispose();
            return true;
        }
        LastError = Win32Error.InvalidHandle;
        return false;
    }

    public override bool Read(nint handle, Span<byte> buffer, out uint read)
    {
        if (parent != null)
        {
            return Forward(parent.Read(Translate(handle), buffer, out read));
        }
        read = 0;
        if (GetFile(handle) is not DiskFile diskFile)
        {
            return false;
        }
        try
        {
            lock (diskFile)
            {
                read = (uint)RandomAccess.Read(diskFile.Handle, buffer, diskFile.Position);
                diskFile.Position += read;
            }
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            LastError = ErrorOf(exception);
            return false;
        }
    }

    public override bool Write(nint handle, ReadOnlySpan<byte> buffer, out uint written)
    {
        if (parent != null)
        {
            return Forward(parent.Write(Translate(handle), buffer, out written));
        }
        written = 0;
        if (GetFile(handle) is not DiskFile diskFile)
        {
            return false;
        }
        try
        {
            lock (diskFile)
            {
                RandomAccess.Write(diskFile.Handle, buffer, diskFile.Position);
                diskFile.Position += buffer.Length;
            }
            written = (uint)buffer.Length;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            LastError = ErrorOf(exception);
            return false;
        }
    }

    public override uint SetPosition(nint handle, int distance, int? distanceHigh, MoveMethod method, out int newHigh)
    {
        if (parent != null)
        {
            uint result = parent.SetPosition(Translate(handle), distance, distanceHigh, method, out newHigh);
            return result == InvalidValue ? Forward(result) : result;
        }
        newHigh = distanceHigh ?? 0;
        if (GetFile(handle) is not DiskFile diskFile)
        {
            return InvalidValue;
        }
        long position = distanceHigh is int high ? ((long)high << 32) | (uint)distance : distance;
        lock (diskFile)
        {
            switch (method)
            {
                case MoveMethod.Current:
                    position += diskFile.Position;
                    break;
                case MoveMethod.End:
                    position = RandomAccess.GetLength(diskFile.Handle) - position;
                    break;
            }
            if (position < 0)
            {
                LastError = Win32Error.NegativeSeek;
                return InvalidValue;
            }
            diskFile.Position = position;
        }
        newHigh = (int)(position >> 32);
        return (uint)position;
    }

    public override uint GetSize(nint handle, out uint sizeHigh)
    {
        if (parent != null)
        {
            uint result = parent.GetSize(Translate(handle), out sizeHigh);
            return result == InvalidValue ? Forward(result) : result;
        }
        sizeHigh = 0;
        if (GetFile(handle) is not DiskFile diskFile)
        {
            return InvalidValue;
        }
        long length = RandomAccess.GetLength(diskFile.Handle);
        sizeHigh = (uint)(length >> 32);
        return (uint)length;
    }

    public override nint FindFirst(string pattern, out FindData data)
    {
        data = default;
        if (isOpen)
        {
            LastError = Win32Error.FileNotFound;
            return InvalidHandle;
        }
        if (!ChildPath(pattern, out string path))
        {
            LastError = Win32Error.BadPathName;
            return InvalidHandle;
        }
        nint find = Kernel32.FindFirstFile(path, out Kernel32.FindData found);
        if (find == Kernel32.InvalidHandle)
        {
            LastError = (uint)Marshal.GetLastPInvokeError();
            return InvalidHandle;
        }
        data = ToFindData(found);
        return DiskHandles.Add(new DiskFind(find));
    }

    public override bool FindNext(nint find, out FindData data)
    {
        data = default;
        if (DiskHandles.Get(find) is not DiskFind diskFind)
        {
            LastError = Win32Error.InvalidHandle;
            return false;
        }
        if (!Kernel32.FindNextFile(diskFind.Handle, out Kernel32.FindData found))
        {
            LastError = (uint)Marshal.GetLastPInvokeError();
            return false;
        }
        data = ToFindData(found);
        return true;
    }

    public override bool FindClose(nint find)
    {
        if (DiskHandles.Remove(find) is DiskFind diskFind)
        {
            return Kernel32.FindClose(diskFind.Handle);
        }
        LastError = Win32Error.InvalidHandle;
        return false;
    }

    public override uint GetAttributes(string name)
    {
        if (isOpen)
        {
            LastError = Win32Error.AccessDenied;
            return 0;
        }
        if (!ChildPath(name, out string path))
        {
            LastError = Win32Error.BadPathName;
            return 0;
        }
        uint attributes = Kernel32.GetFileAttributes(path);
        if (attributes == Kernel32.InvalidFileAttributes)
        {
            LastError = (uint)Marshal.GetLastPInvokeError();
        }
        return attributes;
    }

    public override bool SetCurrentDirectory(string path)
    {
        if (isOpen)
        {
            LastError = Win32Error.AccessDenied;
            return false;
        }
        if (!ChildPath(path, out string directory))
        {
            LastError = Win32Error.BadPathName;
            return false;
        }
        uint attributes = Kernel32.GetFileAttributes(directory);
        if (attributes == Kernel32.InvalidFileAttributes || (attributes & FileAttribute.Directory) == 0)
        {
            LastError = Win32Error.BadPathName;
            return false;
        }
        fileName = directory.EndsWith('\\') ? directory : directory + "\\";
        return true;
    }

    public override bool CreateDirectory(string path)
    {
        if (isOpen)
        {
            LastError = Win32Error.AccessDenied;
            return false;
        }
        if (!ChildPath(path, out string directory))
        {
            LastError = Win32Error.BadPathName;
            return false;
        }
        if (!Kernel32.CreateDirectory(directory))
        {
            LastError = (uint)Marshal.GetLastPInvokeError();
            return false;
        }
        return true;
    }

    public override string GetFileName() => rootIndex != 0 ? fileName[..rootIndex] : fileName;

    public override bool GetAbsolutePath(string input, int size, out string output) => AbsolutePath(input, size, out output);

    public override nint MapView(nint handle, uint offset, uint count)
    {
        if (parent != null)
        {
            nint view = parent.MapView(Translate(handle), offset, count);
            return view == 0 ? Forward(view) : view;
        }
        if (GetFile(handle) is not DiskFile diskFile)
        {
            return 0;
        }
        long length = RandomAccess.GetLength(diskFile.Handle);
        if (offset > length || count != 0 && offset + (long)count > length)
        {
            LastError = Win32Error.AccessDenied;
            return 0;
        }
        return MapCopy(count != 0 ? count : (uint)(length - offset),
            buffer => RandomAccess.Read(diskFile.Handle, buffer, offset) == buffer.Length);
    }

    protected override void Close()
    {
        if (parent != null)
        {
            parent.CloseHandle(file);
            parent.Release();
        }
        else if (isOpen && DiskHandles.Remove(file) is DiskFile diskFile)
        {
            diskFile.Handle.Dispose();
        }
    }

    private static DiskFileSystem Directory(string path)
    {
        int rootIndex = path.EndsWith('\\') ? path.Length - 1 : path.Length;
        return new DiskFileSystem(path[..rootIndex] + "\\", rootIndex, null, InvalidHandle, isOpen: false);
    }

    private static nint OpenFile(string path, OpenDescription description, out uint error)
    {
        error = Win32Error.None;
        FileAccess fileAccess = (description.DesiredAccess & OpenDescription.GenericWrite) == 0 ? FileAccess.Read :
            (description.DesiredAccess & OpenDescription.GenericRead) == 0 ? FileAccess.Write : FileAccess.ReadWrite;
        try
        {
            SafeFileHandle handle = File.OpenHandle(path, (FileMode)description.CreationDistribution, fileAccess,
                (FileShare)(description.ShareMode & 7), (FileOptions)(description.FlagsAndAttributes & FileFlagsKept));
            return DiskHandles.Add(new DiskFile(handle));
        }
        catch (ArgumentException)
        {
            error = Win32Error.InvalidParameter;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = ErrorOf(exception);
        }
        return InvalidHandle;
    }

    private static uint ErrorOf(Exception exception) => exception switch
    {
        FileNotFoundException => Win32Error.FileNotFound,
        DirectoryNotFoundException => 3,
        PathTooLongException => 206,
        UnauthorizedAccessException => Win32Error.AccessDenied,
        _ when (exception.HResult & 0xFFFF0000) == 0x80070000 => (uint)exception.HResult & 0xFFFF,
        _ => 31,
    };

    private static FindData ToFindData(in Kernel32.FindData found) =>
        new(found.FileAttributes, found.CreationTime, found.LastAccessTime, found.LastWriteTime,
            ((ulong)found.FileSizeHigh << 32) | found.FileSizeLow, found.Name);

    private nint Translate(nint handle) => handle == 0 ? file : handle;

    private DiskFile? GetFile(nint handle)
    {
        if (DiskHandles.Get(Translate(handle)) is DiskFile diskFile)
        {
            return diskFile;
        }
        LastError = Win32Error.InvalidHandle;
        return null;
    }

    private T Forward<T>(T result)
    {
        if (parent != null)
        {
            LastError = parent.LastError;
        }
        return result;
    }

    private bool ChildPath(string name, out string path)
    {
        bool resolved = AbsolutePath(name, MaxPath - rootIndex, out string relative);
        path = fileName[..rootIndex] + relative;
        return resolved;
    }

    private bool AbsolutePath(string input, int size, out string output)
    {
        output = "";
        if (size <= 0)
        {
            return false;
        }

        uint attributes = Kernel32.GetFileAttributes(input);
        if (attributes != Kernel32.InvalidFileAttributes && (attributes & FileAttribute.Archive) != 0)
        {
            if (IsRelative(input))
            {
                if (input.StartsWith(fileName, StringComparison.Ordinal))
                {
                    input = input[fileName.Length..];
                }
            }
            else if (input.Length >= 2 && input[1] == ':')
            {
                output = input;
                return true;
            }
        }

        if (input.StartsWith('\\'))
        {
            output = FileNames.ToBackslashes(Truncate(input, size - 1));
            return true;
        }

        string result = input.StartsWith("..", StringComparison.Ordinal) ? "" : Truncate(fileName[rootIndex..], size);
        bool resolved = true;
        if (input.StartsWith(".\\", StringComparison.Ordinal) || input.StartsWith("./", StringComparison.Ordinal))
        {
            input = input[2..];
        }
        while (input.StartsWith("..", StringComparison.Ordinal))
        {
            if (result.Length > 1)
            {
                if (result.EndsWith('\\'))
                {
                    result = result[..^1];
                }
                int separator = result.LastIndexOf('\\');
                if (separator >= 0)
                {
                    result = result[..(separator + 1)];
                }
                else
                {
                    resolved = false;
                }
            }
            else if (3 < size)
            {
                result = "..\\";
            }
            else
            {
                resolved = false;
                break;
            }
            input = input[2..];
            if (input.StartsWith('\\') || input.StartsWith('/'))
            {
                input = input[1..];
            }
        }
        output = FileNames.ToBackslashes(result + Truncate(input, size - result.Length));
        return resolved;
    }

    private static bool IsRelative(string path) =>
        !(path.Length > 0 && path[0] == '\\') && !(path.Length >= 2 && path[1] == ':');

    private static string Truncate(string text, int length) => text.Length > length ? text[..Math.Max(length, 0)] : text;

    private sealed class DiskFile(SafeFileHandle handle)
    {
        public SafeFileHandle Handle { get; } = handle;

        public long Position { get; set; }
    }

    private sealed record DiskFind(nint Handle);
}
