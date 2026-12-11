using Liberty.Files.Text;

namespace Liberty.Game.Common;

public partial struct CHARACTER_ID : global::System.IComparable<CHARACTER_ID>
{
    public static bool operator <(CHARACTER_ID a, CHARACTER_ID b)
    {
        return AsciiLowerCaseComparer.Instance.Compare(a.file_name, b.file_name) < 0;
    }

    public readonly int CompareTo(CHARACTER_ID other)
    {
        return AsciiLowerCaseComparer.Instance.Compare(file_name, other.file_name);
    }

    public static bool operator >(CHARACTER_ID a, CHARACTER_ID b)
    {
        return b < a;
    }

    public static bool operator ==(CHARACTER_ID a, CHARACTER_ID b)
    {
        return AsciiLowerCaseComparer.Instance.Equals(a.file_name, b.file_name);
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is CHARACTER_ID other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return AsciiLowerCaseComparer.Instance.GetHashCode(file_name);
    }

    public static bool operator !=(CHARACTER_ID a, CHARACTER_ID b)
    {
        return !(a == b);
    }
}
