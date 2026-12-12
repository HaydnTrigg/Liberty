using Liberty.Files.Text;

namespace Liberty.Game.Common;

public struct CharacterId : global::System.IComparable<CharacterId>
{
    public const int MaxFileNameLength = 511;

    public CharacterId()
    {
        _fileName = "";
    }

    public CharacterId(string? name)
    {
        string text = global::System.Text.Encoding.Latin1.GetString(global::System.Text.Encoding.Latin1.GetBytes(name ?? ""));
        int end = text.IndexOf('\0');
        if (end >= 0)
        {
            text = text.Substring(0, end);
        }
        _fileName = text.Length > MaxFileNameLength ? text.Substring(0, MaxFileNameLength) : text;
    }

    public static CharacterId FromBytes(global::System.ReadOnlySpan<byte> bytes)
    {
        return new CharacterId(global::System.Text.Encoding.Latin1.GetString(bytes));
    }

    public readonly string FileName => _fileName ?? "";

    public readonly byte[] GetBytes()
    {
        return global::System.Text.Encoding.Latin1.GetBytes(FileName);
    }

    public readonly bool IsValid()
    {
        return FileName.Length != 0;
    }

    public void Invalidate()
    {
        _fileName = "";
    }

    private string? _fileName;

    public static bool operator <(CharacterId left, CharacterId right)
    {
        return AsciiLowerCaseComparer.Instance.Compare(left.FileName, right.FileName) < 0;
    }

    public readonly int CompareTo(CharacterId other)
    {
        return AsciiLowerCaseComparer.Instance.Compare(FileName, other.FileName);
    }

    public static bool operator >(CharacterId left, CharacterId right)
    {
        return right < left;
    }

    public static bool operator ==(CharacterId left, CharacterId right)
    {
        return AsciiLowerCaseComparer.Instance.Equals(left.FileName, right.FileName);
    }

    public override readonly bool Equals(object? value)
    {
        return value is CharacterId other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return AsciiLowerCaseComparer.Instance.GetHashCode(FileName);
    }

    public static bool operator !=(CharacterId left, CharacterId right)
    {
        return !(left == right);
    }
}
