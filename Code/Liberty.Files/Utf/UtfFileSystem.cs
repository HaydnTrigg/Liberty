using System;
using System.Collections.Generic;
using System.Threading;
using Liberty.Files.FileSystems;

namespace Liberty.Files.Utf;

public sealed class UtfFileSystem : FileSystem
{
    private const string AllFiles = "*.*";

    private readonly UtfFileSystem archiveSystem;
    private readonly ArchiveState state;
    private readonly bool isDirectory;
    private readonly UtfEntry baseEntry;
    private readonly string fileName;
    private string current = "\\";

    private UtfFileSystem(UtfArchive archive, FileSystemSource source, string fileName)
    {
        archiveSystem = this;
        state = new ArchiveState(archive, source);
        baseEntry = archive.Root;
        this.fileName = fileName;
        source.Parent.AddReference();
    }

    private UtfFileSystem(UtfFileSystem archiveSystem, UtfEntry baseEntry, string root)
    {
        this.archiveSystem = archiveSystem;
        state = archiveSystem.state;
        isDirectory = true;
        this.baseEntry = baseEntry;
        fileName = root;
        archiveSystem.AddReference();
    }

    public UtfArchive Archive => state.Archive;

    public UtfEntry CurrentEntry => Archive.Find(current, baseEntry) ?? baseEntry;

    internal static UtfFileSystem? Open(string fileName, FileSystem parent, nint parentHandle)
    {
        FileSystemSource source = new(parent, parentHandle);
        UtfArchive? archive = UtfArchive.Read(source);
        parent.SetPosition(parentHandle, 0, null, MoveMethod.Begin, out _);
        return archive != null ? new UtfFileSystem(archive, source, fileName) : null;
    }

    public override GenResult CreateInstance(OpenDescription description, out FileSystem? created)
    {
        nint handle = OpenChild(description);
        if (handle != InvalidHandle)
        {
            GenResult result = FileSystemFactory.Create(description, archiveSystem, handle, out created);
            if (result != GenResult.Ok)
            {
                archiveSystem.CloseHandle(handle);
            }
            return result;
        }

        created = null;
        string path = "\\";
        if (description.FileName != null && !AbsolutePath(description.FileName, PathSize, out path))
        {
            return GenResult.FileError;
        }
        UtfEntry? entry = description.FindHandle != InvalidHandle ? state.FoundEntry(description.FindHandle) :
            Archive.Find(path, baseEntry);
        if (entry is UtfEntry found)
        {
            if (description.FindHandle != InvalidHandle && (description.FileName == null || !found.NameEquals(description.FileName)))
            {
                return GenResult.InvalidParameters;
            }
        }
        else if (!isDirectory)
        {
            entry = Archive.Find(path, baseEntry);
        }
        if (entry is not UtfEntry directory || !directory.IsDirectory)
        {
            return GenResult.FileError;
        }
        string root = Root + path;
        created = new UtfFileSystem(archiveSystem, directory, root.EndsWith('\\') ? root[..^1] : root);
        return GenResult.Ok;
    }

    public override nint OpenChild(OpenDescription description)
    {
        string path = "";
        bool byName = description.FindHandle == InvalidHandle;
        if (byName && isDirectory && (description.FileName == null || !AbsolutePath(description.FileName, PathSize, out path)))
        {
            LastError = Win32Error.FileNotFound;
            return InvalidHandle;
        }
        if (description.DesiredAccess != OpenDescription.GenericRead ||
            description.CreationDistribution != OpenDescription.OpenExisting)
        {
            LastError = Win32Error.AccessDenied;
            return InvalidHandle;
        }

        UtfEntry? entry;
        if (byName)
        {
            if (!isDirectory && (description.FileName == null || !AbsolutePath(description.FileName, PathSize, out path)))
            {
                LastError = Win32Error.FileNotFound;
                return InvalidHandle;
            }
            entry = Archive.Find(path, baseEntry);
        }
        else
        {
            entry = state.FoundEntry(description.FindHandle);
            if (entry is UtfEntry found && !found.IsDirectory &&
                (description.FileName == null || !found.NameEquals(description.FileName)))
            {
                LastError = Win32Error.InvalidParameter;
                return InvalidHandle;
            }
        }
        if (entry is not UtfEntry file || file.IsDirectory)
        {
            LastError = Win32Error.FileNotFound;
            return InvalidHandle;
        }
        return state.OpenChild(file);
    }

    public override bool CloseHandle(nint handle)
    {
        if (isDirectory && handle == 0)
        {
            LastError = Win32Error.AccessDenied;
            return false;
        }
        if (state.CloseChild(handle))
        {
            return true;
        }
        LastError = Win32Error.InvalidHandle;
        return false;
    }

    public override bool Read(nint handle, Span<byte> buffer, out uint read)
    {
        read = 0;
        if (!CheckHandle(handle))
        {
            return false;
        }
        FileSystemSource source = state.Source;
        lock (source.Sync)
        {
            if (handle == 0)
            {
                if (!source.Parent.Read(source.Handle, buffer, out read))
                {
                    LastError = source.Parent.LastError;
                    return false;
                }
                return true;
            }
            Child child = state.Children[(int)handle]!;
            uint count = (uint)Math.Min(buffer.Length, Math.Max(child.Entry.Size - (long)child.Position, 0));
            int result = source.ReadAt(Archive.DataOffset(child.Entry) + child.Position, buffer[..(int)count]);
            if (result < 0)
            {
                LastError = source.Parent.LastError;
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
            FileSystemSource source = state.Source;
            lock (source.Sync)
            {
                uint result = source.Parent.SetPosition(source.Handle, distance, distanceHigh, method, out newHigh);
                if (result == InvalidValue)
                {
                    LastError = source.Parent.LastError;
                }
                return result;
            }
        }
        lock (state.Source.Sync)
        {
            Child child = state.Children[(int)handle]!;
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
        lock (state.Source.Sync)
        {
            return state.Children[(int)handle]!.Entry.Size;
        }
    }

    public override nint FindFirst(string pattern, out FindData data)
    {
        data = default;
        if (!AbsolutePath(pattern, PathSize, out string path))
        {
            LastError = Win32Error.BadPathName;
            return InvalidHandle;
        }
        int separator = path.LastIndexOf('\\');
        UtfEntry directory = baseEntry;
        if (separator > 0)
        {
            if (Archive.Find(path[..separator], baseEntry) is not UtfEntry found || !found.IsDirectory)
            {
                LastError = Win32Error.BadPathName;
                return InvalidHandle;
            }
            directory = found;
        }
        nint find = state.OpenFind(directory.FirstChildOffset, path[(separator + 1)..]);
        if (!FindNext(find, out data))
        {
            state.CloseFind(find);
            return InvalidHandle;
        }
        return find;
    }

    public override bool FindNext(nint find, out FindData data)
    {
        data = default;
        lock (state.Source.Sync)
        {
            if (state.GetFind(find) is not Find search)
            {
                LastError = Win32Error.InvalidHandle;
                return false;
            }
            for (; search.Next != 0; search.Next = new UtfEntry(Archive, search.Next).NextOffset)
            {
                UtfEntry entry = new(Archive, search.Next);
                if (search.Pattern != AllFiles && !FileNames.PatternMatch(entry.Name, search.Pattern))
                {
                    continue;
                }
                data = new FindData(entry.Attributes, FileTime(entry.CreationTime), FileTime(entry.LastAccessTime),
                    FileTime(entry.LastWriteTime), entry.Size, entry.Name);
                search.Previous = entry;
                search.Next = entry.NextOffset;
                return true;
            }
            LastError = Win32Error.NoMoreFiles;
            return false;
        }
    }

    public override bool FindClose(nint find)
    {
        if (state.CloseFind(find))
        {
            return true;
        }
        LastError = Win32Error.InvalidHandle;
        return false;
    }

    public override uint GetAttributes(string name)
    {
        if (!AbsolutePath(name, PathSize, out string path))
        {
            LastError = Win32Error.BadPathName;
            return 0;
        }
        if (Archive.Find(path, baseEntry) is not UtfEntry entry)
        {
            LastError = Win32Error.FileNotFound;
            return InvalidValue;
        }
        return entry.Attributes;
    }

    public override bool SetCurrentDirectory(string path)
    {
        if (!AbsolutePath(path, PathSize, out string directory))
        {
            LastError = Win32Error.BadPathName;
            return false;
        }
        if (Archive.Find(directory, baseEntry) is not UtfEntry entry || !entry.IsDirectory)
        {
            LastError = Win32Error.BadPathName;
            return false;
        }
        current = directory.EndsWith('\\') ? directory : directory + "\\";
        return true;
    }

    public override string GetFileName() => isDirectory ? fileName + current : fileName;

    public override bool GetAbsolutePath(string input, int size, out string output) => AbsolutePath(input, size, out output);

    public override nint MapView(nint handle, uint offset, uint count)
    {
        if (!CheckHandle(handle))
        {
            return 0;
        }
        FileSystemSource source = state.Source;
        if (handle == 0)
        {
            nint view = source.Parent.MapView(source.Handle, offset, count);
            if (view == 0)
            {
                LastError = source.Parent.LastError;
            }
            return view;
        }
        UtfEntry entry;
        lock (source.Sync)
        {
            entry = state.Children[(int)handle]!.Entry;
        }
        count = count == 0 ? entry.Size : Math.Min(count, entry.Size);
        nint mapped = source.Parent.MapView(source.Handle, offset + (uint)Archive.DataOffset(entry), count);
        if (mapped == 0)
        {
            LastError = source.Parent.LastError;
        }
        return mapped;
    }

    protected override void Close()
    {
        if (isDirectory)
        {
            archiveSystem.Release();
            return;
        }
        state.Source.Parent.CloseHandle(state.Source.Handle);
        state.Source.Parent.Release();
    }

    private int PathSize => FileSystem.MaxPath - Root.Length;

    private string Root => isDirectory ? fileName : "";

    private bool CheckHandle(nint handle)
    {
        if (isDirectory && handle == 0)
        {
            LastError = Win32Error.AccessDenied;
            return false;
        }
        lock (state.Source.Sync)
        {
            if (state.IsOpen(handle))
            {
                return true;
            }
        }
        LastError = Win32Error.InvalidHandle;
        return false;
    }

    private bool AbsolutePath(string input, int size, out string output)
    {
        output = "";
        if (isDirectory)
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
        string result = Truncate(current, size);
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
        output = FileNames.ToBackslashes(Truncate(result + input, isDirectory ? size : size - 1));
        return resolved;
    }

    private static string Truncate(string text, int length) => text.Length > length ? text[..Math.Max(length, 0)] : text;

    private static ulong FileTime(uint dosTime)
    {
        int date = (int)(dosTime & 0xFFFF);
        int time = (int)(dosTime >> 16);
        int year = 1980 + (date >> 9);
        int month = (date >> 5) & 15;
        int day = date & 31;
        int hour = time >> 11;
        int minute = (time >> 5) & 63;
        int second = (time & 31) * 2;
        if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month) || hour > 23 || minute > 59 || second > 59)
        {
            return 0;
        }
        return (ulong)new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc).ToFileTimeUtc();
    }

    private sealed class Child(UtfEntry entry)
    {
        public UtfEntry Entry { get; } = entry;

        public uint Position { get; set; }
    }

    private sealed class Find(int next, string pattern)
    {
        public int Next { get; set; } = next;

        public UtfEntry? Previous { get; set; }

        public string Pattern { get; } = pattern;
    }

    private sealed class ArchiveState(UtfArchive archive, FileSystemSource source)
    {
        public UtfArchive Archive { get; } = archive;

        public FileSystemSource Source { get; } = source;

        public List<Child?> Children { get; } = [new Child(archive.Root)];

        private List<Find?> Finds { get; } = [];

        public bool IsOpen(nint handle) => handle >= 0 && handle < Children.Count && Children[(int)handle] != null;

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
                return GetFind(find)?.Previous;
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

internal sealed class FileSystemSource(FileSystem parent, nint handle) : IFileSource
{
    public Lock Sync { get; } = new();

    public FileSystem Parent { get; } = parent;

    public nint Handle { get; } = handle;

    public int ReadAt(long offset, Span<byte> buffer)
    {
        lock (Sync)
        {
            if (Parent.SetPosition(Handle, (int)offset, (int)(offset >> 32), MoveMethod.Begin, out _) == FileSystem.InvalidValue)
            {
                return -1;
            }
            return Parent.Read(Handle, buffer, out uint read) ? (int)read : -1;
        }
    }
}
