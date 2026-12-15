using System;
using System.Collections.Generic;
using Liberty.Files.FileSystems;

namespace Liberty.Files.Utf;

public sealed class UtfFileSystem : FileSystem
{
    private const string AllFiles = "*.*";

    private readonly UtfFileSystem _archiveSystem;
    private readonly ArchiveState _state;
    private readonly bool _isDirectory;
    private readonly UtfEntry _baseEntry;
    private readonly string _fileName;
    private string _current = "\\";

    private UtfFileSystem(UtfArchive archive, FileSystemSource source, string fileName)
    {
        _archiveSystem = this;
        _state = new ArchiveState(archive, source);
        _baseEntry = archive.Root;
        _fileName = fileName;
        source.Parent.AddReference();
    }

    private UtfFileSystem(UtfFileSystem archiveSystem, UtfEntry baseEntry, string root)
    {
        _archiveSystem = archiveSystem;
        _state = archiveSystem._state;
        _isDirectory = true;
        _baseEntry = baseEntry;
        _fileName = root;
        archiveSystem.AddReference();
    }

    public UtfArchive Archive => _state.Archive;

    public UtfEntry CurrentEntry => Archive.Find(_current, _baseEntry) ?? _baseEntry;

    internal static UtfFileSystem? Open(string fileName, FileSystem parent, nint parentHandle)
    {
        FileSystemSource source = new(parent, parentHandle);
        UtfArchive? archive = UtfArchive.Read(source);
        parent.SetPosition(parentHandle, 0, null, MoveMethod.Begin, out _);
        return archive != null ? new UtfFileSystem(archive, source, fileName) : null;
    }

    public override GeneralResult CreateInstance(OpenDescription description, out FileSystem? created)
    {
        nint handle = OpenChild(description);
        if (handle != InvalidHandle)
        {
            GeneralResult result = FileSystemFactory.Create(description, _archiveSystem, handle, out created);
            if (result != GeneralResult.Ok)
            {
                _archiveSystem.CloseHandle(handle);
            }
            return result;
        }

        created = null;
        string path = "\\";
        if (description.FileName != null && !AbsolutePath(description.FileName, PathSize, out path))
        {
            return GeneralResult.FileError;
        }
        UtfEntry? entry = description.FindHandle != InvalidHandle ? _state.FoundEntry(description.FindHandle) :
            Archive.Find(path, _baseEntry);
        if (entry is UtfEntry found)
        {
            if (description.FindHandle != InvalidHandle && (description.FileName == null || !found.NameEquals(description.FileName)))
            {
                return GeneralResult.InvalidParameters;
            }
        }
        else if (!_isDirectory)
        {
            entry = Archive.Find(path, _baseEntry);
        }
        if (entry is not UtfEntry directory || !directory.IsDirectory)
        {
            return GeneralResult.FileError;
        }
        string root = Root + path;
        created = new UtfFileSystem(_archiveSystem, directory, root.EndsWith('\\') ? root[..^1] : root);
        return GeneralResult.Ok;
    }

    public override nint OpenChild(OpenDescription description)
    {
        string path = "";
        bool byName = description.FindHandle == InvalidHandle;
        if (byName && _isDirectory && (description.FileName == null || !AbsolutePath(description.FileName, PathSize, out path)))
        {
            return InvalidHandle;
        }
        if (description.DesiredAccess != OpenDescription.GenericRead ||
            description.CreationDistribution != OpenDescription.OpenExisting)
        {
            return InvalidHandle;
        }

        UtfEntry? entry;
        if (byName)
        {
            if (!_isDirectory && (description.FileName == null || !AbsolutePath(description.FileName, PathSize, out path)))
            {
                return InvalidHandle;
            }
            entry = Archive.Find(path, _baseEntry);
        }
        else
        {
            entry = _state.FoundEntry(description.FindHandle);
            if (entry is UtfEntry found && !found.IsDirectory &&
                (description.FileName == null || !found.NameEquals(description.FileName)))
            {
                return InvalidHandle;
            }
        }
        if (entry is not UtfEntry file || file.IsDirectory)
        {
            return InvalidHandle;
        }
        return _state.OpenChild(file);
    }

    public override bool CloseHandle(nint handle)
    {
        if (_isDirectory && handle == 0)
        {
            return false;
        }
        if (_state.CloseChild(handle))
        {
            return true;
        }
        return false;
    }

    public override bool Read(nint handle, Span<byte> buffer, out uint read)
    {
        read = 0;
        if (!CheckHandle(handle))
        {
            return false;
        }
        FileSystemSource source = _state.Source;
        lock (source.Sync)
        {
            if (handle == 0)
            {
                if (!source.Parent.Read(source.Handle, buffer, out read))
                {
                    return false;
                }
                return true;
            }
            Child child = _state.RequireChild(handle);
            uint count = (uint)Math.Min(buffer.Length, Math.Max(child.Entry.Size - (long)child.Position, 0));
            int result = source.ReadAt(Archive.DataOffset(child.Entry) + child.Position, buffer[..(int)count]);
            if (result < 0)
            {
                return false;
            }
            read = (uint)result;
            child.Position += read;
            return true;
        }
    }

    public override uint SetPosition(nint handle, int distance, int? distanceHigh, MoveMethod method, out int newHigh)
    {
        newHigh = distanceHigh ?? 0;
        if (!CheckHandle(handle))
        {
            return InvalidValue;
        }
        if (handle == 0)
        {
            FileSystemSource source = _state.Source;
            lock (source.Sync)
            {
                return source.Parent.SetPosition(source.Handle, distance, distanceHigh, method, out newHigh);
            }
        }
        lock (_state.Source.Sync)
        {
            Child child = _state.RequireChild(handle);
            uint size = child.Entry.Size;
            uint position = method switch
            {
                MoveMethod.Current => (uint)distance + child.Position,
                MoveMethod.End => size - (uint)distance,
                _ => (uint)distance,
            };
            child.Position = Math.Min(position, size);
            newHigh = 0;
            return child.Position;
        }
    }

    public override uint GetSize(nint handle, out uint sizeHigh)
    {
        sizeHigh = 0;
        if (!CheckHandle(handle))
        {
            return InvalidValue;
        }
        lock (_state.Source.Sync)
        {
            return _state.RequireChild(handle).Entry.Size;
        }
    }

    public override nint FindFirst(string pattern, out FindData match)
    {
        match = default;
        if (!AbsolutePath(pattern, PathSize, out string path))
        {
            return InvalidHandle;
        }
        int separator = path.LastIndexOf('\\');
        UtfEntry directory = _baseEntry;
        if (separator > 0)
        {
            if (Archive.Find(path[..separator], _baseEntry) is not UtfEntry found || !found.IsDirectory)
            {
                return InvalidHandle;
            }
            directory = found;
        }
        nint find = _state.OpenFind(directory.FirstChildOffset, path[(separator + 1)..]);
        if (!FindNext(find, out match))
        {
            _state.CloseFind(find);
            return InvalidHandle;
        }
        return find;
    }

    public override bool FindNext(nint find, out FindData match)
    {
        match = default;
        lock (_state.Source.Sync)
        {
            if (_state.GetFind(find) is not Find search)
            {
                return false;
            }
            for (; search.Next != 0; search.Next = new UtfEntry(Archive, search.Next).NextOffset)
            {
                UtfEntry entry = new(Archive, search.Next);
                if (search.Pattern != AllFiles && !FileNames.PatternMatch(entry.Name, search.Pattern))
                {
                    continue;
                }
                match = new FindData(entry.Attributes, entry.Name);
                search.LastMatch = entry;
                search.Next = entry.NextOffset;
                return true;
            }
            return false;
        }
    }

    public override void FindClose(nint find)
    {
        _state.CloseFind(find);
    }

    public override uint GetAttributes(string name)
    {
        if (!AbsolutePath(name, PathSize, out string path))
        {
            return 0;
        }
        if (Archive.Find(path, _baseEntry) is not UtfEntry entry)
        {
            return InvalidValue;
        }
        return entry.Attributes;
    }

    public override bool SetCurrentDirectory(string path)
    {
        if (!AbsolutePath(path, PathSize, out string directory))
        {
            return false;
        }
        if (Archive.Find(directory, _baseEntry) is not UtfEntry entry || !entry.IsDirectory)
        {
            return false;
        }
        _current = directory.EndsWith('\\') ? directory : directory + "\\";
        return true;
    }

    public override string GetFileName() => _isDirectory ? _fileName + _current : _fileName;

    public override byte[]? MapView(nint handle, uint offset, uint count)
    {
        if (!CheckHandle(handle))
        {
            return null;
        }
        FileSystemSource source = _state.Source;
        if (handle == 0)
        {
            return source.Parent.MapView(source.Handle, offset, count);
        }
        UtfEntry entry;
        lock (source.Sync)
        {
            entry = _state.RequireChild(handle).Entry;
        }
        count = count == 0 ? entry.Size : Math.Min(count, entry.Size);
        return source.Parent.MapView(source.Handle, offset + (uint)Archive.DataOffset(entry), count);
    }

    protected override void Close()
    {
        if (_isDirectory)
        {
            _archiveSystem.Release();
            return;
        }
        _state.Source.Parent.CloseHandle(_state.Source.Handle);
        _state.Source.Parent.Release();
    }

    private int PathSize => FileSystem.MaxPath - Root.Length;

    private string Root => _isDirectory ? _fileName : "";

    private bool CheckHandle(nint handle)
    {
        if (_isDirectory && handle == 0)
        {
            return false;
        }
        lock (_state.Source.Sync)
        {
            if (_state.IsOpen(handle))
            {
                return true;
            }
        }
        return false;
    }

    private bool AbsolutePath(string input, int size, out string output)
    {
        output = "";
        if (_isDirectory)
        {
            size--;
        }
        if (size <= 0)
        {
            return false;
        }
        if (input.StartsWith('\\') || input.StartsWith('/'))
        {
            output = FileNames.ToBackslashes(Truncate(input, size - 1));
            return true;
        }
        string result = Truncate(_current, size);
        bool resolved = true;
        if (input.StartsWith(".\\", StringComparison.Ordinal) || input.StartsWith("./", StringComparison.Ordinal))
        {
            input = input[2..];
        }
        while (input.StartsWith("..", StringComparison.Ordinal))
        {
            int separator = result.Length > 2 ? result.LastIndexOf('\\', result.Length - 2) : -1;
            if (separator >= 0)
            {
                result = result[..(separator + 1)];
            }
            else
            {
                resolved = false;
            }
            input = input[2..];
            if (input.StartsWith('\\') || input.StartsWith('/'))
            {
                input = input[1..];
            }
        }
        output = FileNames.ToBackslashes(Truncate(result + input, _isDirectory ? size : size - 1));
        return resolved;
    }

    private static string Truncate(string text, int length) => text.Length > length ? text[..Math.Max(length, 0)] : text;

    private sealed class Child(UtfEntry entry)
    {
        public UtfEntry Entry { get; } = entry;

        public uint Position { get; set; }
    }

    private sealed class Find(int next, string pattern)
    {
        public int Next { get; set; } = next;

        public UtfEntry? LastMatch { get; set; }

        public string Pattern { get; } = pattern;
    }

    private sealed class ArchiveState(UtfArchive archive, FileSystemSource source)
    {
        public UtfArchive Archive { get; } = archive;

        public FileSystemSource Source { get; } = source;

        public List<Child?> Children { get; } = [new Child(archive.Root)];

        private List<Find?> Finds { get; } = [];

        public bool IsOpen(nint handle) => handle >= 0 && handle < Children.Count && Children[(int)handle] != null;

        public Child RequireChild(nint handle) =>
            Children[(int)handle] ?? throw new InvalidOperationException("The handle is not open.");

        public nint OpenChild(UtfEntry entry)
        {
            lock (Source.Sync)
            {
                return Allocate(Children, new Child(entry), 1);
            }
        }

        public bool CloseChild(nint handle)
        {
            lock (Source.Sync)
            {
                if (handle == 0 || (handle & MappingFlag) != 0)
                {
                    return IsOpen(handle & ~MappingFlag);
                }
                if (!IsOpen(handle))
                {
                    return false;
                }
                Children[(int)handle] = null;
                return true;
            }
        }

        public nint OpenFind(int next, string pattern)
        {
            lock (Source.Sync)
            {
                return Allocate(Finds, new Find(next, pattern), 0) + 1;
            }
        }

        public Find? GetFind(nint find) => find >= 1 && find <= Finds.Count ? Finds[(int)find - 1] : null;

        public bool CloseFind(nint find)
        {
            lock (Source.Sync)
            {
                if (GetFind(find) == null)
                {
                    return false;
                }
                Finds[(int)find - 1] = null;
                return true;
            }
        }

        public UtfEntry? FoundEntry(nint find)
        {
            lock (Source.Sync)
            {
                return GetFind(find)?.LastMatch;
            }
        }

        private static nint Allocate<T>(List<T?> slots, T value, int first) where T : class
        {
            for (int index = first; index < slots.Count; index++)
            {
                if (slots[index] == null)
                {
                    slots[index] = value;
                    return index;
                }
            }
            slots.Add(value);
            return slots.Count - 1;
        }
    }

    internal const nint MappingFlag = 0x40000000;
}
