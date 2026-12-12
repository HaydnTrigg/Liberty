using System;
using System.Text;
using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public static class LeadingNumber
{
    public static int Integer(string? text)
    {
        if (text is null)
        {
            return 0;
        }
        int index = 0;
        while (index < text.Length && text[index] is ' ' or (>= '\t' and <= '\r'))
        {
            index++;
        }
        bool negative = false;
        if (index < text.Length && text[index] is '-' or '+')
        {
            negative = text[index] == '-';
            index++;
        }
        long magnitude = 0;
        while (index < text.Length && text[index] is >= '0' and <= '9')
        {
            magnitude = Math.Min(magnitude * 10 + (text[index] - '0'), 1L << 31);
            index++;
        }
        return (int)Math.Clamp(negative ? -magnitude : magnitude, int.MinValue, int.MaxValue);
    }

    public static uint Unsigned(string? text)
    {
        ReadOnlySpan<char> rest = (text ?? "").AsSpan().TrimStart(" \t\n\v\f\r");
        bool negative = rest.Length > 0 && rest[0] == '-';
        if (rest.Length > 0 && rest[0] is '-' or '+')
        {
            rest = rest[1..];
        }
        ulong value = 0;
        foreach (char digit in rest)
        {
            if (!char.IsAsciiDigit(digit))
            {
                break;
            }
            value = Math.Min(value * 10 + (ulong)(digit - '0'), 1UL << 32);
        }
        return value > uint.MaxValue ? uint.MaxValue : negative ? unchecked(0u - (uint)value) : (uint)value;
    }

    public static int WrappingInteger(string? text) => text is null ? 0 : Numbers.ParseInt(Encoding.Latin1.GetBytes(text));

    public static uint Hexadecimal(string text)
    {
        ReadOnlySpan<char> rest = text.AsSpan().TrimStart(" \t\n\v\f\r");
        if (rest.Length > 2 && rest[0] == '0' && (rest[1] | 0x20) == 'x' && char.IsAsciiHexDigit(rest[2]))
        {
            rest = rest[2..];
        }
        ulong value = 0;
        foreach (char digit in rest)
        {
            if (!char.IsAsciiHexDigit(digit))
            {
                break;
            }
            value = Math.Min(value * 16 + (uint)(char.IsAsciiDigit(digit) ? digit - '0' : (digit | 0x20) - 'a' + 10), (ulong)uint.MaxValue + 1);
        }
        return value > uint.MaxValue ? uint.MaxValue : (uint)value;
    }

    public static double Real(string? text) => text is null ? 0.0 : Numbers.ParseDouble(Encoding.Latin1.GetBytes(text));
}
