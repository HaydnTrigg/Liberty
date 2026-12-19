using System;

namespace Liberty.Files.Text;

public static class AsciiCase
{
    public static char ToLower(char character) => character is >= 'A' and <= 'Z' ? (char)(character + 32) : character;

    public static bool EqualsIgnoreCase(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }
        for (int index = 0; index < left.Length; index++)
        {
            if (ToLower(left[index]) != ToLower(right[index]))
            {
                return false;
            }
        }
        return true;
    }
}
