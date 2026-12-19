using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Liberty.Files.Text;

namespace Liberty.Files.Utf;

public readonly struct UtfEntry : IEquatable<UtfEntry>
{
    internal const int RecordSize = 44;

    internal const int NameOffsetField = 4;

    private const int NextOffsetField = 0;
    private const int AttributesField = 8;
    private const int DataOffsetField = 16;
    private const int SizeField = 28;
    private const uint DirectoryAttribute = 0x10;

    internal UtfEntry(UtfArchive archive, int offset)
    {
        Archive = archive;
        Offset = offset;
    }

    internal UtfArchive Archive { get; }

    public int Offset { get; }

    public string Name => Encoding.Latin1.GetString(Archive.Name(NameOffset));

    public uint Attributes => Archive.ReadUInt32(Offset, AttributesField);

    public bool IsDirectory => (Attributes & DirectoryAttribute) != 0;

    public uint Size => Archive.ReadUInt32(Offset, SizeField);

    public IEnumerable<UtfEntry> Children => Archive.Children(this);

    public UtfEntry? Child(string path) => Archive.Find(path, this);

    public UtfEntry? Directory(string name) => Child(name) is { IsDirectory: true } entry ? entry : null;

    public UtfEntry? File(string name) => Child(name) is { IsDirectory: false } entry ? entry : null;

    public int Read(Span<byte> buffer, long offset = 0) => Archive.Read(this, buffer, offset);

    public byte[]? ReadAll(string name)
    {
        if (File(name) is not UtfEntry file)
        {
            return null;
        }
        byte[] data = GC.AllocateUninitializedArray<byte>((int)file.Size);
        return file.Read(data) == data.Length ? data : null;
    }

    public bool Read<T>(string name, ref T value) where T : unmanaged
    {
        T read = default;
        if (File(name) is not UtfEntry file || file.Read(MemoryMarshal.AsBytes(new Span<T>(ref read))) != Unsafe.SizeOf<T>())
        {
            return false;
        }
        value = read;
        return true;
    }

    public bool ReadArray<T>(string name, out T[] values) where T : unmanaged
    {
        values = [];
        if (File(name) is not UtfEntry file)
        {
            return false;
        }
        uint count = file.Size / (uint)Unsafe.SizeOf<T>();
        if (count != 0)
        {
            values = new T[count];
            Span<byte> bytes = MemoryMarshal.AsBytes(values.AsSpan());
            if (file.Read(bytes) != bytes.Length)
            {
                values = [];
                return false;
            }
        }
        return true;
    }

    public string? ReadString(string name, int maximum)
    {
        if (File(name) is not UtfEntry file)
        {
            return null;
        }
        byte[] bytes = new byte[Math.Min(file.Size, (uint)maximum - 1)];
        return file.Read(bytes) == bytes.Length ? CString(bytes) : null;
    }

    public UtfEntry? OpenDirectory() => IsDirectory ? this : Archive.ReadNested(this)?.Root;

    public static string CString(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        return Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
    }

    internal int NameOffset => (int)Archive.ReadUInt32(Offset, NameOffsetField);

    internal int NextOffset => (int)Archive.ReadUInt32(Offset, NextOffsetField);

    internal uint DataOffset => Archive.ReadUInt32(Offset, DataOffsetField);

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
            if (AsciiCase.ToLower((char)name[index]) != AsciiCase.ToLower(text[index]))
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
