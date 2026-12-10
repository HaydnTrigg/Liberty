using System;

namespace Liberty.Files.FileSystems;

internal static class FileNames
{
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

    public static string ToBackslashes(string path) => path.Replace('/', '\\');

    public static bool PatternMatch(string name, string pattern)
    {
        int dot = pattern.IndexOf('.');
        if (dot < 0)
        {
            pattern += ".*";
        }
        else if (dot == 0)
        {
            pattern = "*" + pattern;
        }
        if (!name.Contains('.'))
        {
            name += ".";
        }
        return Match(name, pattern);
    }

    private static bool Match(ReadOnlySpan<char> name, ReadOnlySpan<char> pattern)
    {
        while (true)
        {
            if (pattern.Length > 0 && pattern[0] == '*')
            {
                pattern = pattern[1..];
                for (int start = 0; start <= name.Length; start++)
                {
                    if (Match(name[start..], pattern))
                    {
                        return true;
                    }
                }
                return false;
            }
            if (pattern.Length == 0 || name.Length == 0)
            {
                return pattern.Length == 0 && name.Length == 0;
            }
            if (pattern[0] != '?' && ToUpper(pattern[0]) != ToUpper(name[0]))
            {
                return false;
            }
            name = name[1..];
            pattern = pattern[1..];
        }
    }

    public static char ToLower(char character) => character is >= 'A' and <= 'Z' ? (char)(character + 32) : character;

    private static char ToUpper(char character) => character is >= 'a' and <= 'z' ? (char)(character - 32) : character;
}
