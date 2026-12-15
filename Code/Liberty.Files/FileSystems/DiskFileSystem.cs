using System;
using System.IO;
using Liberty.Platform.Interop;
using Microsoft.Win32.SafeHandles;

namespace Liberty.Files.FileSystems;

public sealed class DiskFileSystem : FileSystem
{
    private const uint FileFlagsKept = 0x80000000 | 0x10000000 | 0x08000000 | 0x04000000;

    private const uint ShareModesKept = (uint)(FileShare.ReadWrite | FileShare.Delete);

    private readonly int _rootIndex;
    private readonly FileSystem? _parent;
    private readonly nint _file;
    private readonly bool _isOpen;
    private string _fileName;

    private DiskFileSystem(string fileName, int rootIndex, FileSystem? parent, nint file, bool isOpen)
    {
        _fileName = fileName;
        _rootIndex = rootIndex;
        _parent = parent;
        _file = file;
        _isOpen = isOpen;
        parent?.AddReference();
    }

    internal static GeneralResult Create(OpenDescription description, FileSystem? parent, nint parentHandle, out FileSystem? created)
    {
        string name = description.FileName ?? "\\";
        if (parent != null)
        {
            created = new DiskFileSystem(name, 0, parent, parentHandle, isOpen: true);
            return GeneralResult.Ok;
        }

        created = null;
        uint attributes = Kernel32.GetFileAttributes(name);
        if (attributes == Kernel32.InvalidFileAttributes || (attributes & FileAttribute.Directory) == 0)
        {
            nint handle = OpenFile(name, description);
            if (handle == InvalidHandle)
            {
                return GeneralResult.FileError;
            }
            created = new DiskFileSystem(name, 0, null, handle, isOpen: true);
            return GeneralResult.Ok;
        }
        created = Directory(name);
        return GeneralResult.Ok;
    }

    public override GeneralResult CreateInstance(OpenDescription description, out FileSystem? created)
    {
        created = null;
        if (_isOpen)
        {
            return GeneralResult.Generic;
        }

        nint handle = OpenChild(description);
        if (handle == InvalidHandle)
        {
            string path = "\\";
            if (description.FileName != null)
            {
                if (!AbsolutePath(description.FileName, MaxPath - _rootIndex, out string relative))
                {
                    return GeneralResult.FileError;
                }
                path = _fileName[.._rootIndex] + relative;
            }
            uint attributes = Kernel32.GetFileAttributes(path);
            if (attributes == Kernel32.InvalidFileAttributes || (attributes & FileAttribute.Directory) == 0)
            {
                return GeneralResult.FileError;
            }
            created = Directory(path);
            return GeneralResult.Ok;
        }

        if (description.Implementation != "DOS")
        {
            return FileSystemFactory.Create(description, this, handle, out created);
        }
        created = new DiskFileSystem(description.FileName ?? "\\", 0, null, handle, isOpen: true);
        return GeneralResult.Ok;
    }

    public override nint OpenChild(OpenDescription description)
    {
        if (_isOpen || description.FileName == null || !ChildPath(description.FileName, out string path))
        {
            return InvalidHandle;
        }
        uint attributes = Kernel32.GetFileAttributes(path);
        if (attributes != Kernel32.InvalidFileAttributes && (attributes & FileAttribute.Directory) != 0)
        {
            return InvalidHandle;
        }
        return OpenFile(path, description);
    }

    public override bool CloseHandle(nint handle)
    {
        if (handle == 0 || handle == _file)
        {
            return false;
        }
        if (_parent != null)
        {
            return _parent.CloseHandle(handle);
        }
        if (DiskHandles.Remove(handle) is DiskFile diskFile)
        {
            diskFile.Handle.Dispose();
            return true;
        }
        return false;
    }

    public override bool Read(nint handle, Span<byte> buffer, out uint read)
    {
        if (_parent != null)
        {
            return _parent.Read(Translate(handle), buffer, out read);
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
            return false;
        }
    }

    public override bool Write(nint handle, ReadOnlySpan<byte> buffer, out uint written)
    {
        if (_parent != null)
        {
            return _parent.Write(Translate(handle), buffer, out written);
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
            return false;
        }
    }

    public override uint SetPosition(nint handle, int distance, int? distanceHigh, MoveMethod method, out int newHigh)
    {
        if (_parent != null)
        {
            return _parent.SetPosition(Translate(handle), distance, distanceHigh, method, out newHigh);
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
                return InvalidValue;
            }
            diskFile.Position = position;
        }
        newHigh = (int)(position >> 32);
        return (uint)position;
    }

    public override uint GetSize(nint handle, out uint sizeHigh)
    {
        if (_parent != null)
        {
            return _parent.GetSize(Translate(handle), out sizeHigh);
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

    public override nint FindFirst(string pattern, out FindData match)
    {
        match = default;
        if (_isOpen)
        {
            return InvalidHandle;
        }
        if (!ChildPath(pattern, out string path))
        {
            return InvalidHandle;
        }
        nint find = Kernel32.FindFirstFile(path, out Kernel32.FindData found);
        if (find == Kernel32.InvalidHandle)
        {
            return InvalidHandle;
        }
        match = ToFindData(found);
        return DiskHandles.Add(new DiskFind(find));
    }

    public override bool FindNext(nint find, out FindData match)
    {
        match = default;
        if (DiskHandles.Get(find) is not DiskFind diskFind)
        {
            return false;
        }
        if (!Kernel32.FindNextFile(diskFind.Handle, out Kernel32.FindData found))
        {
            return false;
        }
        match = ToFindData(found);
        return true;
    }

    public override void FindClose(nint find)
    {
        if (DiskHandles.Remove(find) is DiskFind diskFind)
        {
            Kernel32.FindClose(diskFind.Handle);
        }
    }

    public override uint GetAttributes(string name)
    {
        if (_isOpen)
        {
            return 0;
        }
        if (!ChildPath(name, out string path))
        {
            return 0;
        }
        return Kernel32.GetFileAttributes(path);
    }

    public override bool SetCurrentDirectory(string path)
    {
        if (_isOpen)
        {
            return false;
        }
        if (!ChildPath(path, out string directory))
        {
            return false;
        }
        uint attributes = Kernel32.GetFileAttributes(directory);
        if (attributes == Kernel32.InvalidFileAttributes || (attributes & FileAttribute.Directory) == 0)
        {
            return false;
        }
        _fileName = directory.EndsWith('\\') ? directory : directory + "\\";
        return true;
    }

    public override string GetFileName() => _rootIndex != 0 ? _fileName[.._rootIndex] : _fileName;

    public override byte[]? MapView(nint handle, uint offset, uint count)
    {
        if (_parent != null)
        {
            return _parent.MapView(Translate(handle), offset, count);
        }
        if (GetFile(handle) is not DiskFile diskFile)
        {
            return null;
        }
        long length = RandomAccess.GetLength(diskFile.Handle);
        if (offset > length || count != 0 && offset + (long)count > length)
        {
            return null;
        }
        return MapCopy(count != 0 ? count : (uint)(length - offset),
            buffer => RandomAccess.Read(diskFile.Handle, buffer, offset) == buffer.Length);
    }

    protected override void Close()
    {
        if (_parent != null)
        {
            _parent.CloseHandle(_file);
            _parent.Release();
        }
        else if (_isOpen && DiskHandles.Remove(_file) is DiskFile diskFile)
        {
            diskFile.Handle.Dispose();
        }
    }

    private static DiskFileSystem Directory(string path)
    {
        int rootIndex = path.EndsWith('\\') ? path.Length - 1 : path.Length;
        return new DiskFileSystem(path[..rootIndex] + "\\", rootIndex, null, InvalidHandle, isOpen: false);
    }

    private static nint OpenFile(string path, OpenDescription description)
    {
        FileAccess fileAccess = (description.DesiredAccess & OpenDescription.GenericWrite) == 0 ? FileAccess.Read :
            (description.DesiredAccess & OpenDescription.GenericRead) == 0 ? FileAccess.Write : FileAccess.ReadWrite;
        try
        {
            SafeFileHandle handle = File.OpenHandle(path, (FileMode)description.CreationDistribution, fileAccess,
                (FileShare)(description.ShareMode & ShareModesKept), (FileOptions)(description.FlagsAndAttributes & FileFlagsKept));
            return DiskHandles.Add(new DiskFile(handle));
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return InvalidHandle;
        }
    }

    private static FindData ToFindData(in Kernel32.FindData found) => new(found.FileAttributes, found.Name);

    private nint Translate(nint handle) => handle == 0 ? _file : handle;

    private DiskFile? GetFile(nint handle)
    {
        if (DiskHandles.Get(Translate(handle)) is DiskFile diskFile)
        {
            return diskFile;
        }
        return null;
    }

    private bool ChildPath(string name, out string path)
    {
        bool resolved = AbsolutePath(name, MaxPath - _rootIndex, out string relative);
        path = _fileName[.._rootIndex] + relative;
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
                if (input.StartsWith(_fileName, StringComparison.Ordinal))
                {
                    input = input[_fileName.Length..];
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

        string result = input.StartsWith("..", StringComparison.Ordinal) ? "" : Truncate(_fileName[_rootIndex..], size);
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
