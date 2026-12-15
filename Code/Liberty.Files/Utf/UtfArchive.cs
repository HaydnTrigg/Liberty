using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Liberty.Files.Utf;

public sealed class UtfArchive
{
    private const uint Signature = 'U' | ('T' << 8) | ('F' << 16) | (' ' << 24);
    private const uint Version = 0x101;
    private const int HeaderSize = 56;
    private const int VersionField = 4;
    private const int DirectoryOffsetField = 8;
    private const int DirectorySizeField = 12;
    private const int NamesOffsetField = 24;
    private const int NamesSizeField = 28;
    private const int DataStartField = 36;
    private const uint RootNameOffset = 1;

    private readonly IFileSource _source;
    private readonly byte[] _directory;
    private readonly byte[] _names;
    private readonly uint _dataStart;

    private UtfArchive(IFileSource source, byte[] directory, byte[] names, uint dataStart)
    {
        _source = source;
        _directory = directory;
        _names = names;
        _dataStart = dataStart;
    }

    public UtfEntry Root => new(this, 0);

    internal static UtfArchive? Read(IFileSource source)
    {
        Span<byte> header = new byte[HeaderSize];
        if (source.ReadAt(0, header) != HeaderSize ||
            BinaryPrimitives.ReadUInt32LittleEndian(header) != Signature ||
            BinaryPrimitives.ReadUInt32LittleEndian(header[VersionField..]) != Version)
        {
            return null;
        }
        uint directoryOffset = BinaryPrimitives.ReadUInt32LittleEndian(header[DirectoryOffsetField..]);
        uint directorySize = BinaryPrimitives.ReadUInt32LittleEndian(header[DirectorySizeField..]);
        uint namesOffset = BinaryPrimitives.ReadUInt32LittleEndian(header[NamesOffsetField..]);
        uint namesSize = BinaryPrimitives.ReadUInt32LittleEndian(header[NamesSizeField..]);
        uint dataStart = BinaryPrimitives.ReadUInt32LittleEndian(header[DataStartField..]);

        byte[] directory = new byte[directorySize];
        if (source.ReadAt(directoryOffset, directory) != directory.Length || directory.Length < UtfEntry.RecordSize ||
            BinaryPrimitives.ReadUInt32LittleEndian(directory.AsSpan(UtfEntry.NameOffsetField)) != RootNameOffset)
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
        return count == 0 ? 0 : _source.ReadAt(DataOffset(entry) + offset, buffer[..(int)count]);
    }

    internal long DataOffset(UtfEntry entry) => (long)entry.DataOffset + _dataStart;

    internal uint ReadUInt32(int entry, int fieldOffset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(_directory.AsSpan(entry + fieldOffset));

    internal ReadOnlySpan<byte> Name(int nameOffset)
    {
        ReadOnlySpan<byte> name = _names.AsSpan(Math.Min(nameOffset, _names.Length));
        int end = name.IndexOf((byte)0);
        return end < 0 ? name : name[..end];
    }
}
