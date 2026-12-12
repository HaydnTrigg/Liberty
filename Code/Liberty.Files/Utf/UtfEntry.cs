using System;
using System.Text;
using Liberty.Files.FileSystems;

namespace Liberty.Files.Utf;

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
