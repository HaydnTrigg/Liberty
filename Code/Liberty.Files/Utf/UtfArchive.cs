using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32.SafeHandles;

namespace Liberty.Files.Utf;

public sealed class UtfArchive : IDisposable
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

    private readonly SafeFileHandle _handle;
    private readonly long _start;
    private readonly long _length;
    private readonly bool _ownsHandle;
    private byte[] _directory = [];
    private byte[] _names = [];
    private uint _dataStart;

    private UtfArchive(SafeFileHandle handle, long start, long length, bool ownsHandle)
    {
        _handle = handle;
        _start = start;
        _length = length;
        _ownsHandle = ownsHandle;
    }

    public UtfEntry Root => new(this, 0);

    public static UtfArchive? Open(string path)
    {
        SafeFileHandle handle;
        try
        {
            handle = File.OpenHandle(path);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
        UtfArchive? archive = new UtfArchive(handle, 0, RandomAccess.GetLength(handle), true).ReadDirectory();
        if (archive == null)
        {
            handle.Dispose();
        }
        return archive;
    }

    internal UtfArchive? ReadNested(UtfEntry entry) => new UtfArchive(_handle, _start + DataOffset(entry), entry.Size, false).ReadDirectory();

    public void Dispose()
    {
        if (_ownsHandle)
        {
            _handle.Dispose();
        }
    }

    private UtfArchive? ReadDirectory()
    {
        Span<byte> header = new byte[HeaderSize];
        if (ReadAt(0, header) != HeaderSize ||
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

        _directory = new byte[directorySize];
        if (ReadAt(directoryOffset, _directory) != _directory.Length || _directory.Length < UtfEntry.RecordSize ||
            BinaryPrimitives.ReadUInt32LittleEndian(_directory.AsSpan(UtfEntry.NameOffsetField)) != RootNameOffset)
        {
            return null;
        }
        _names = new byte[namesSize];
        _dataStart = dataStart;
        return ReadAt(namesOffset, _names) == _names.Length ? this : null;
    }

    internal UtfEntry? Find(string path, UtfEntry from)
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

    internal IEnumerable<UtfEntry> Children(UtfEntry directory)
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

    internal int Read(UtfEntry entry, Span<byte> buffer, long offset)
    {
        long count = Math.Clamp(entry.Size - offset, 0, buffer.Length);
        return count == 0 ? 0 : ReadAt(DataOffset(entry) + offset, buffer[..(int)count]);
    }

    internal int ReadAt(long offset, Span<byte> buffer)
    {
        try
        {
            return RandomAccess.Read(_handle, buffer[..(int)Math.Clamp(_length - offset, 0, buffer.Length)], _start + offset);
        }
        catch (IOException)
        {
            return -1;
        }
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
