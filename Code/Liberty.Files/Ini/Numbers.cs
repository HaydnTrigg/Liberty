using System;
using System.Globalization;
using Liberty.Files.Text;
using Liberty.Platform;

namespace Liberty.Files.Ini;

public static class Numbers
{
    private const int MaxHexExponent = 100000;

    private const byte HexDigitClass = 0x10;
    private const byte SpaceClass = 0x40;

    private const long PositiveNaNBits = 0x7FFFFFFFFFFFFFFF;

    private const string Blanks = " \t\n\v\f\r";

    private static readonly byte[] s_characterClasses = BuildCharacterClasses();

    public static ReadOnlySpan<char> ZeroTerminated(ReadOnlySpan<char> text)
    {
        int end = text.IndexOf('\0');
        return end < 0 ? text : text[..end];
    }

    public static int ParseInt(ReadOnlySpan<char> text)
    {
        text = ZeroTerminated(text);
        int index = 0;
        while (index < text.Length && (text[index] == ' ' || text[index] is >= '\t' and <= '\r'))
        {
            index++;
        }
        char sign = index < text.Length ? text[index] : '\0';
        if (sign is '-' or '+')
        {
            index++;
        }
        uint total = 0;
        while (index < text.Length && text[index] is >= '0' and <= '9')
        {
            total = unchecked(total * 10 + (uint)(text[index++] - '0'));
        }
        return unchecked((int)(sign == '-' ? 0 - total : total));
    }

    public static int ParseClampedInt(ReadOnlySpan<char> text)
    {
        long magnitude = (long)Digits(Signed(text, out bool negative), 10, 1UL << 31);
        return (int)Math.Clamp(negative ? -magnitude : magnitude, int.MinValue, int.MaxValue);
    }

    public static uint ParseClampedUnsigned(ReadOnlySpan<char> text) => ClampedUnsigned(Signed(text, out bool negative), 10, negative);

    public static uint ParseClampedHexadecimal(ReadOnlySpan<char> text, bool allowSign)
    {
        bool negative = false;
        ReadOnlySpan<char> rest = allowSign ? Signed(text, out negative) : text.TrimStart(Blanks);
        if (rest.Length > 2 && rest[0] == '0' && (rest[1] | 0x20) == 'x' && IsHexDigit(rest[2]))
        {
            rest = rest[2..];
        }
        return ClampedUnsigned(rest, 16, negative);
    }

    public static int TruncateToInt(double value) =>
        unchecked((int)(double.IsNaN(value) || value >= 9.2233720368547758e18 || value < -9.2233720368547758e18 ?
            long.MinValue : (long)value));

    public static double ParseDouble(ReadOnlySpan<char> text)
    {
        text = ZeroTerminated(text);
        int index = 0;
        while (index < text.Length && (text[index] == ' ' || text[index] is >= '\t' and <= '\r'))
        {
            index++;
        }
        bool negative = false;
        if (index < text.Length && text[index] is '-' or '+')
        {
            negative = text[index] == '-';
            index++;
        }
        ReadOnlySpan<char> rest = text[index..];
        double value;
        if (StartsWithIgnoreCase(rest, "inf"))
        {
            value = double.PositiveInfinity;
        }
        else if (StartsWithIgnoreCase(rest, "nan"))
        {
            value = BitConverter.Int64BitsToDouble(PositiveNaNBits);
        }
        else if (rest.Length > 2 && rest[0] == '0' && (rest[1] | 0x20) == 'x' && IsHexDigit(rest[2]) ||
            rest.Length > 3 && rest[0] == '0' && (rest[1] | 0x20) == 'x' && rest[2] == '.' && IsHexDigit(rest[3]))
        {
            value = HexFloat(rest[2..]);
        }
        else
        {
            int end = 0;
            while (end < rest.Length && IsDigit(rest[end]))
            {
                end++;
            }
            int digits = end;
            if (end < rest.Length && rest[end] == '.')
            {
                end++;
                while (end < rest.Length && IsDigit(rest[end]))
                {
                    end++;
                    digits++;
                }
            }
            if (digits == 0)
            {
                return 0.0;
            }
            if (end < rest.Length && (rest[end] | 0x20) == 'e')
            {
                int exponent = end + 1;
                if (exponent < rest.Length && rest[exponent] is '-' or '+')
                {
                    exponent++;
                }
                if (exponent < rest.Length && IsDigit(rest[exponent]))
                {
                    while (exponent < rest.Length && IsDigit(rest[exponent]))
                    {
                        exponent++;
                    }
                    end = exponent;
                }
            }
            value = double.Parse(rest[..end], NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        return negative ? -value : value;
    }

    public static string FormatG(double value) => FormatG(value, 6, 3);

    public static string FormatG(double value, int precision, int exponentDigits)
    {
        if (double.IsNaN(value))
        {
            return double.IsNegative(value) ? "-nan(ind)" : "nan";
        }
        string sign = double.IsNegative(value) ? "-" : "";
        if (double.IsInfinity(value))
        {
            return sign + "inf";
        }
        double magnitude = Math.Abs(value);
        if (magnitude == 0)
        {
            return sign + "0";
        }
        precision = Math.Max(precision, 1);
        string scientific = magnitude.ToString("E" + (precision - 1), CultureInfo.InvariantCulture);
        int exponentMark = scientific.IndexOf('E');
        int exponent = int.Parse(scientific.AsSpan(exponentMark + 1), CultureInfo.InvariantCulture);
        if (exponent >= -4 && exponent < precision)
        {
            return sign + TrimZeros(magnitude.ToString("F" + (precision - 1 - exponent), CultureInfo.InvariantCulture));
        }
        string digits = Math.Abs(exponent).ToString(CultureInfo.InvariantCulture).PadLeft(exponentDigits, '0');
        return $"{sign}{TrimZeros(scientific[..exponentMark])}e{(exponent < 0 ? '-' : '+')}{digits}";
    }

    public static ReadOnlySpan<char> CommaSeparatedField(ReadOnlySpan<char> text, uint index)
    {
        text = ZeroTerminated(text);
        int start = 0;
        int comma;
        while (true)
        {
            while (start < text.Length && IsClass(text[start], SpaceClass))
            {
                start++;
            }
            comma = text[start..].IndexOf(',');
            if (index == 0)
            {
                break;
            }
            if (comma < 0)
            {
                return [];
            }
            start += comma + 1;
            index--;
        }
        int end = comma < 0 ? text.Length : start + comma;
        while (end > start && IsClass(text[end - 1], SpaceClass))
        {
            end--;
        }
        return text[start..end];
    }

    public static double ParseNumber(ReadOnlySpan<char> text)
    {
        text = ZeroTerminated(text);
        int position = 0;
        int sign = 1;
        int numberBase = 10;
        if (CharAt(text, position) == '+')
        {
            position++;
        }
        if (CharAt(text, position) == '-')
        {
            sign = -1;
            position++;
        }
        if (CharAt(text, position) == '0')
        {
            while (CharAt(text, ++position) == '0')
            {
            }
            if ((CharAt(text, position) | 0x20) == 'x')
            {
                position++;
                numberBase = 16;
            }
        }

        int end = position;
        if (numberBase == 16)
        {
            while (IsClass(CharAt(text, end), HexDigitClass))
            {
                end++;
            }
            if (CharAt(text, end) == '.')
            {
                end++;
            }
            while (IsClass(CharAt(text, end), HexDigitClass))
            {
                end++;
            }
        }
        else if (CharAt(text, position) == '\'')
        {
            return (sbyte)CharAt(text, position + 1);
        }
        else if (CharAt(text, position) != 0)
        {
            while (IsClass(CharAt(text, end), HexDigitClass))
            {
                end++;
            }
            int length = end - position;
            if (length > 0)
            {
                int last = CharAt(text, end - 1) | 0x20;
                if (length > 1)
                {
                    if (last == 'd')
                    {
                        end--;
                        numberBase = 10;
                    }
                    else if (last == 'b')
                    {
                        end--;
                        numberBase = 2;
                    }
                }
                else if (CharAt(text, end) == 'h')
                {
                    numberBase = 16;
                }
            }
        }

        double value = 0.0;
        if (numberBase == 10)
        {
            value = ParseDouble(text[position..]);
        }
        else
        {
            double scale = 0.0;
            for (int index = position; index < end; index++)
            {
                char character = text[index];
                if (character == '.')
                {
                    scale = numberBase;
                    continue;
                }
                int digit = DigitOf(character);
                if (digit >= numberBase)
                {
                    Log.Warning($"ParseNumber: illegal BASE-N digit(s) in argument! '{text}'");
                    break;
                }
                if (scale > 0.0)
                {
                    value += digit / scale;
                    scale *= numberBase;
                }
                else
                {
                    value = value * numberBase + digit;
                }
            }
        }
        return sign < 0 ? -value : value;
    }

    public static bool IsNumber(ReadOnlySpan<char> text)
    {
        text = ZeroTerminated(text);
        int index = 0;
        bool exponent = false;
        bool point = false;
        bool sign = true;
        if (CharAt(text, index) is '-' or '+')
        {
            index++;
        }
        if (CharAt(text, index) == '.')
        {
            index++;
            point = true;
        }
        if (CharAt(text, index) == '\'')
        {
            index++;
            if (AsciiCase.ToLower(CharAt(text, index)) is >= 'a' and <= 'z' && CharAt(text, index + 1) == '\'')
            {
                return true;
            }
        }
        if (CharAt(text, index) == '0' && AsciiCase.ToLower(CharAt(text, index + 1)) == 'x')
        {
            for (index += 2; index < text.Length; index++)
            {
                char character = AsciiCase.ToLower(text[index]);
                if (!IsDigit(character) && character is < 'a' or > 'f')
                {
                    return false;
                }
            }
            return true;
        }
        if (!IsDigit(CharAt(text, index)))
        {
            return false;
        }
        for (index++; index < text.Length; index++)
        {
            char character = text[index];
            if (IsDigit(character))
            {
                continue;
            }
            if (!sign && character is '+' or '-')
            {
                sign = true;
            }
            else if (!point && character == '.')
            {
                point = true;
            }
            else if (!exponent && AsciiCase.ToLower(character) == 'e')
            {
                exponent = true;
                sign = false;
            }
            else
            {
                return false;
            }
        }
        return true;
    }

    private static char CharAt(ReadOnlySpan<char> text, int index) => index < text.Length ? text[index] : '\0';

    private static bool IsDigit(char character) => character is >= '0' and <= '9';

    private static bool IsHexDigit(char character) => IsDigit(character) || (character | 0x20) is >= 'a' and <= 'f';

    private static bool IsClass(char character, byte mask) => (s_characterClasses[character & 0x7F] & mask) != 0;

    private static int DigitOf(char character) => character switch
    {
        >= (char)0x80 => s_characterClasses[character & 0x7F],
        >= '0' and <= '9' => character - '0',
        >= 'A' and <= 'F' => character - 'A' + 10,
        >= 'a' and <= 'f' => character - 'a' + 10,
        _ => 0,
    };

    private static ReadOnlySpan<char> Signed(ReadOnlySpan<char> text, out bool negative)
    {
        text = text.TrimStart(Blanks);
        negative = text.Length > 0 && text[0] == '-';
        return text.Length > 0 && text[0] is '-' or '+' ? text[1..] : text;
    }

    private static uint ClampedUnsigned(ReadOnlySpan<char> digits, int numberBase, bool negative)
    {
        ulong value = Digits(digits, numberBase, 1UL << 32);
        return value > uint.MaxValue ? uint.MaxValue : negative ? unchecked(0u - (uint)value) : (uint)value;
    }

    private static ulong Digits(ReadOnlySpan<char> text, int numberBase, ulong limit)
    {
        ulong value = 0;
        foreach (char character in text)
        {
            int digit = IsHexDigit(character) ? DigitOf(character) : numberBase;
            if (digit >= numberBase)
            {
                break;
            }
            value = Math.Min(value * (ulong)numberBase + (ulong)digit, limit);
        }
        return value;
    }

    private static bool StartsWithIgnoreCase(ReadOnlySpan<char> text, ReadOnlySpan<char> prefix) =>
        text.Length >= prefix.Length && AsciiCase.EqualsIgnoreCase(text[..prefix.Length], prefix);

    private static double HexFloat(ReadOnlySpan<char> text)
    {
        double value = 0;
        int index = 0;
        int scale = 0;
        bool point = false;
        for (; index < text.Length; index++)
        {
            char character = text[index];
            if (character == '.' && !point)
            {
                point = true;
                continue;
            }
            if (!IsHexDigit(character))
            {
                break;
            }
            value = value * 16 + DigitOf(character);
            if (point)
            {
                scale -= 4;
            }
        }
        if (index < text.Length && (text[index] | 0x20) == 'p')
        {
            int exponentIndex = index + 1;
            bool negative = false;
            if (exponentIndex < text.Length && text[exponentIndex] is '-' or '+')
            {
                negative = text[exponentIndex] == '-';
                exponentIndex++;
            }
            if (exponentIndex < text.Length && IsDigit(text[exponentIndex]))
            {
                int exponent = 0;
                while (exponentIndex < text.Length && IsDigit(text[exponentIndex]))
                {
                    exponent = Math.Min(exponent * 10 + text[exponentIndex++] - '0', MaxHexExponent);
                }
                scale += negative ? -exponent : exponent;
            }
        }
        return Math.ScaleB(value, scale);
    }

    private static string TrimZeros(string number)
    {
        if (!number.Contains('.'))
        {
            return number;
        }
        number = number.TrimEnd('0');
        return number.EndsWith('.') ? number[..^1] : number;
    }

    private static byte[] BuildCharacterClasses()
    {
        const byte Space = 0x40, Operator = 0x80, Name = 0x20, Digit = 0x38;
        const byte UpperHex = 0x33, Upper = 0x23, LowerHex = 0x35, Lower = 0x25;
        byte[] classes = new byte[0x80];
        classes[0x09] = classes[0x0A] = classes[0x0D] = classes[0x20] = Space;
        foreach (char character in "!&*+-/<=>^|~")
        {
            classes[character] = Operator;
        }
        classes['#'] = classes['_'] = Name;
        for (int character = '0'; character <= '9'; character++)
        {
            classes[character] = Digit;
        }
        for (int character = 'A'; character <= 'Z'; character++)
        {
            classes[character] = character <= 'F' ? UpperHex : Upper;
            classes[character + 32] = character <= 'F' ? LowerHex : Lower;
        }
        return classes;
    }
}
