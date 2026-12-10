using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Liberty.Files.FileSystems;
using Microsoft.Win32.SafeHandles;

namespace Liberty.Files.Utf;

public sealed class UtfArchive
{
    private const uint Signature = 'U' | ('T' << 8) | ('F' << 16) | (' ' << 24);
    private const uint Version = 0x101;
    private const int HeaderSize = 56;

    private readonly IFileSource source;
    private readonly byte[] directory;
    private readonly byte[] names;
    private readonly uint dataStart;

    private UtfArchive(IFileSource source, byte[] directory, byte[] names, uint dataStart)
    {
        this.source = source;
        this.directory = directory;
        this.names = names;
        this.dataStart = dataStart;
    }

    public UtfEntry Root => new(this, 0);

    public static UtfArchive? Open(string path)
    {
        SafeFileHandle file;
        try
        {
            file = File.OpenHandle(path);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        UtfArchive? archive = Read(new DiskSource(file));
        if (archive == null)
        {
            file.Dispose();
        }
        return archive;
    }

    internal static UtfArchive? Read(IFileSource source)
    {
        Span<byte> header = stackalloc byte[HeaderSize];
        if (source.ReadAt(0, header) != HeaderSize ||
            BinaryPrimitives.ReadUInt32LittleEndian(header) != Signature ||
            BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) != Version)
        {
            return null;
        }
        uint directoryOffset = BinaryPrimitives.ReadUInt32LittleEndian(header[8..]);
        uint directorySize = BinaryPrimitives.ReadUInt32LittleEndian(header[12..]);
        uint namesOffset = BinaryPrimitives.ReadUInt32LittleEndian(header[24..]);
        uint namesSize = BinaryPrimitives.ReadUInt32LittleEndian(header[28..]);
        uint dataStart = BinaryPrimitives.ReadUInt32LittleEndian(header[36..]);

        byte[] directory = new byte[directorySize];
        if (source.ReadAt(directoryOffset, directory) != directory.Length || directory.Length < UtfEntry.RecordSize ||
            BinaryPrimitives.ReadUInt32LittleEndian(directory.AsSpan(4)) != 1)
        {
            return null;
        }
        byte[] names = new byte[namesSize];
        if (source.ReadAt(namesOffset, names) != names.Length)
        {
            return null;
        }
        return new UtfArchive(source, directory, names, dataStart);
    }

    public UtfEntry? Find(string path) => Find(path, Root);

    public UtfEntry? Find(string path, UtfEntry from)
    {
        ReadOnlySpan<char> rest = path;
        if (rest.Length > 0 && rest[0] == '\\')
        {
            rest = rest[1..];
            if (rest.Length == 0)
            {
                return from;
            }
        }
        if (!from.IsDirectory)
        {
            return null;
        }
        int entry = from.FirstChildOffset;
        int separator = rest.IndexOf('\\');
        ReadOnlySpan<char> name = separator < 0 ? rest : rest[..separator];
        while (entry != 0)
        {
            UtfEntry candidate = new(this, entry);
            if (!candidate.NameEquals(name))
            {
                entry = candidate.NextOffset;
                continue;
            }
            if (separator < 0 || separator == rest.Length - 1)
            {
                return candidate;
            }
            rest = rest[(separator + 1)..];
            if (!candidate.IsDirectory)
            {
                return null;
            }
            entry = candidate.FirstChildOffset;
            separator = rest.IndexOf('\\');
            name = separator < 0 ? rest : rest[..separator];
        }
        return null;
    }

    public IEnumerable<UtfEntry> Children(UtfEntry directory)
    {
        if (!directory.IsDirectory)
        {
            yield break;
        }
        for (int entry = directory.FirstChildOffset; entry != 0; entry = new UtfEntry(this, entry).NextOffset)
        {
            yield return new UtfEntry(this, entry);
        }
    }

    public int Read(UtfEntry entry, Span<byte> buffer, long offset)
    {
        long count = Math.Clamp(entry.Size - offset, 0, buffer.Length);
        return count == 0 ? 0 : source.ReadAt(DataOffset(entry) + offset, buffer[..(int)count]);
    }

    internal long DataOffset(UtfEntry entry) => (long)entry.DataOffset + dataStart;

    internal IFileSource Source => source;

    internal uint ReadUInt32(int entry, int field) =>
        BinaryPrimitives.ReadUInt32LittleEndian(directory.AsSpan(entry + field));

    internal ReadOnlySpan<byte> Name(int nameOffset)
    {
        ReadOnlySpan<byte> name = names.AsSpan(Math.Min(nameOffset, names.Length));
        int end = name.IndexOf((byte)0);
        return end < 0 ? name : name[..end];
    }

    private sealed class DiskSource(SafeFileHandle file) : IFileSource
    {
        public int ReadAt(long offset, Span<byte> buffer)
        {
            try
            {
                return RandomAccess.Read(file, buffer, offset);
            }
            catch (IOException)
            {
                return -1;
            }
        }
    }
}

public readonly struct UtfEntry : IEquatable<UtfEntry>
{
    internal const int RecordSize = 44;

    internal UtfEntry(UtfArchive archive, int offset)
    {
        Archive = archive;
        Offset = offset;
    }

    public UtfArchive Archive { get; }

    public int Offset { get; }

    public string Name => Encoding.Latin1.GetString(Archive.Name(NameOffset));

    public uint Attributes => Archive.ReadUInt32(Offset, 8);

    public bool IsDirectory => (Attributes & FileAttribute.Directory) != 0;

    public uint Size => Archive.ReadUInt32(Offset, 28);

    public uint CreationTime => Archive.ReadUInt32(Offset, 32);

    public uint LastAccessTime => Archive.ReadUInt32(Offset, 36);

    public uint LastWriteTime => Archive.ReadUInt32(Offset, 40);

    internal int NameOffset => (int)Archive.ReadUInt32(Offset, 4);

    internal int NextOffset => (int)Archive.ReadUInt32(Offset, 0);

    internal uint DataOffset => Archive.ReadUInt32(Offset, 16);

    internal int FirstChildOffset => (int)DataOffset;

    internal bool NameEquals(ReadOnlySpan<char> text)
    {
        ReadOnlySpan<byte> name = Archive.Name(NameOffset);
        if (name.Length != text.Length)
        {
            return false;
        }
        for (int index = 0; index < name.Length; index++)
        {
            if (FileNames.ToLower((char)name[index]) != FileNames.ToLower(text[index]))
            {
                return false;
            }
        }
        return true;
    }

    public bool Equals(UtfEntry other) => ReferenceEquals(Archive, other.Archive) && Offset == other.Offset;

    public override bool Equals(object? other) => other is UtfEntry entry && Equals(entry);

    public override int GetHashCode() => Offset;
}

internal interface IFileSource
{
    int ReadAt(long offset, Span<byte> buffer);
}
