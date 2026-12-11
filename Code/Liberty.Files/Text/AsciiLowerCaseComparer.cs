using System;

namespace Liberty.Files.Text;

public sealed class AsciiLowerCaseComparer : StringComparer
{
    public static AsciiLowerCaseComparer Instance { get; } = new();

    private AsciiLowerCaseComparer()
    {
    }

    public override int Compare(string? left, string? right)
    {
        if (ReferenceEquals(left, right))
        {
            return 0;
        }
        if (left is null)
        {
            return -1;
        }
        if (right is null)
        {
            return 1;
        }
        int length = Math.Min(left.Length, right.Length);
        for (int index = 0; index < length; index++)
        {
            int difference = Lower(left[index]) - Lower(right[index]);
            if (difference != 0)
            {
                return difference;
            }
        }
        return left.Length - right.Length;
    }

    public override bool Equals(string? left, string? right) => Compare(left, right) == 0;

    public override int GetHashCode(string text)
    {
        HashCode hash = new();
        foreach (char character in text)
        {
            hash.Add(Lower(character));
        }
        return hash.ToHashCode();
    }

    private static char Lower(char character) => character is >= 'A' and <= 'Z' ? (char)(character + 32) : character;
}
