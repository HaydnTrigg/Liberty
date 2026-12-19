using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Files.Ini;

namespace Liberty.Files.Profile;

public sealed class ProfileSection
{
    private const string ValidUnsignedCharacters = "0123456789truefalsynoxTRUEFALSYNOX+-";
    private const string ValidFloatCharacters = "0123456789eE.+-";

    public static readonly ProfileSection None = new([]);

    private readonly List<string> _lines;

    public IReadOnlyList<string> Lines => _lines;

    internal ProfileSection(List<string> lines) => _lines = lines;

    public string? GetValue(string key)
    {
        foreach (string rawLine in _lines)
        {
            string line = rawLine.TrimStart(' ', '\t');
            if (line.Length < key.Length || !line.StartsWith(key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (line.Length > key.Length && (char.IsAsciiLetterOrDigit(line[key.Length]) || line[key.Length] == '_'))
            {
                continue;
            }
            int equals = line.IndexOf('=', key.Length);
            if (equals >= 0)
            {
                return line[(equals + 1)..].TrimStart(' ');
            }
        }
        return null;
    }

    public uint GetUnsigned(string key, uint defaultValue)
    {
        string? value = GetValue(key);
        return value == null ? defaultValue : ParseUnsigned(value);
    }

    public bool GetBool(string key, bool defaultValue) => GetUnsigned(key, defaultValue ? 1u : 0u) != 0;

    public float GetFloat(string key, float defaultValue)
    {
        string? value = GetValue(key);
        return value == null ? defaultValue : ParseFloat(value);
    }

    public static float ParseFloat(string value)
    {
        int length = 0;
        while (length < value.Length && ValidFloatCharacters.Contains(value[length]))
        {
            length++;
        }
        if (length > 0)
        {
            value = value[..length];
        }
        for (int end = value.Length; end > 0; end--)
        {
            if (double.TryParse(value.AsSpan(0, end), NumberStyles.Float, CultureInfo.InvariantCulture, out double result))
            {
                return (float)result;
            }
        }
        return 0;
    }

    public static uint ParseUnsigned(string value)
    {
        int length = 0;
        while (length < value.Length && ValidUnsignedCharacters.Contains(value[length]))
        {
            length++;
        }
        if (length > 0)
        {
            value = value[..length];
        }

        if (value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }
        if (value.Equals("false", StringComparison.OrdinalIgnoreCase) || value.Equals("no", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }
        return value.Contains('x') || value.Contains('X') ?
            Numbers.ParseClampedHexadecimal(value, allowSign: true) : unchecked((uint)Numbers.ParseClampedInt(value));
    }
}
