using System;
using System.Collections.Generic;
using System.Globalization;

namespace Liberty.Files.Profile;

public sealed class ProfileSection
{
    private const string ValidUnsignedCharacters = "0123456789truefalsynoxTRUEFALSYNOX+-";
    private const string ValidFloatCharacters = "0123456789eE.+-";

    private readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines => _lines;

    public ProfileSection(string? text)
    {
        foreach (string line in (text ?? "").Split('\n'))
        {
            _lines.Add(line.TrimEnd('\r'));
        }
    }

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
        if (value.Contains('x') || value.Contains('X'))
        {
            return StringToUnsigned(value, 16);
        }
        return unchecked((uint)ParseSignedDecimal(value));
    }

    private static uint StringToUnsigned(string text, int numberBase)
    {
        int index = SkipBlanks(text, 0);
        bool negative = false;
        if (index < text.Length && text[index] is '+' or '-')
        {
            negative = text[index] == '-';
            index++;
        }
        if (numberBase == 16 && index + 1 < text.Length && text[index] == '0' && text[index + 1] is 'x' or 'X')
        {
            index += 2;
        }
        ulong result = 0;
        for (; index < text.Length && int.TryParse(text[index].ToString(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int digit) && digit < numberBase; index++)
        {
            result = Math.Min(result * (ulong)numberBase + (ulong)digit, uint.MaxValue + 1UL);
        }
        if (result > uint.MaxValue)
        {
            return uint.MaxValue;
        }
        return negative ? unchecked((uint)-(long)result) : (uint)result;
    }

    private static int ParseSignedDecimal(string text)
    {
        int index = SkipBlanks(text, 0);
        bool negative = false;
        if (index < text.Length && text[index] is '+' or '-')
        {
            negative = text[index] == '-';
            index++;
        }
        long result = 0;
        for (; index < text.Length && char.IsAsciiDigit(text[index]); index++)
        {
            result = Math.Min(result * 10 + (text[index] - '0'), int.MaxValue + 1L);
        }
        result = negative ? -result : result;
        return (int)Math.Clamp(result, int.MinValue, int.MaxValue);
    }

    private static int SkipBlanks(string text, int index)
    {
        while (index < text.Length && (text[index] == ' ' || (text[index] >= '\t' && text[index] <= '\r')))
        {
            index++;
        }
        return index;
    }
}
