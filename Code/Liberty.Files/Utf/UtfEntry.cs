using System;
using System.Text;
using Liberty.Files.FileSystems;

namespace Liberty.Files.Utf;

public readonly struct UtfEntry : IEquatable<UtfEntry>
{
    internal const int RecordSize = 44;

    internal const int NameOffsetField = 4;

    private const int NextOffsetField = 0;
    private const int AttributesField = 8;
    private const int DataOffsetField = 16;
    private const int SizeField = 28;

    internal UtfEntry(UtfArchive archive, int offset)
    {
        Archive = archive;
        Offset = offset;
    }

    public UtfArchive Archive { get; }

    public int Offset { get; }

    public string Name => Encoding.Latin1.GetString(Archive.Name(NameOffset));

    public uint Attributes => Archive.ReadUInt32(Offset, AttributesField);

    public bool IsDirectory => (Attributes & FileAttribute.Directory) != 0;

    public uint Size => Archive.ReadUInt32(Offset, SizeField);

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
