using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Liberty.Platform;

namespace Liberty.Files.Ini;

public static class Numbers
{
    private const int MaxHexExponent = 100000;

    private const byte HexDigitClass = 0x10;
    private const byte SpaceClass = 0x40;

    private const long PositiveNaNBits = 0x7FFFFFFFFFFFFFFF;

    private static readonly byte[] s_characterClasses = BuildCharacterClasses();

    public static ReadOnlySpan<byte> ZeroTerminated(ReadOnlySpan<byte> text)
    {
        int end = text.IndexOf((byte)0);
        return end < 0 ? text : text[..end];
    }

    public static int ParseInt(ReadOnlySpan<byte> text)
    {
        text = ZeroTerminated(text);
        int index = 0;
        while (index < text.Length && (text[index] == ' ' || text[index] is >= (byte)'\t' and <= (byte)'\r'))
        {
            index++;
        }
        byte sign = index < text.Length ? text[index] : (byte)0;
        if (sign is (byte)'-' or (byte)'+')
        {
            index++;
        }
        uint total = 0;
        while (index < text.Length && text[index] is >= (byte)'0' and <= (byte)'9')
        {
            total = unchecked(total * 10 + (uint)(text[index++] - '0'));
        }
        return unchecked((int)(sign == '-' ? 0 - total : total));
    }

    public static int TruncateToInt(double value) =>
        unchecked((int)(double.IsNaN(value) || value >= 9.2233720368547758e18 || value < -9.2233720368547758e18 ?
            long.MinValue : (long)value));

    public static double ParseDouble(ReadOnlySpan<byte> text)
    {
        text = ZeroTerminated(text);
        int index = 0;
        while (index < text.Length && (text[index] == ' ' || text[index] is >= (byte)'\t' and <= (byte)'\r'))
        {
            index++;
        }
        bool negative = false;
        if (index < text.Length && text[index] is (byte)'-' or (byte)'+')
        {
            negative = text[index] == '-';
            index++;
        }
        ReadOnlySpan<byte> rest = text[index..];
        double value;
        if (StartsWithIgnoreCase(rest, "inf"u8))
        {
            value = double.PositiveInfinity;
        }
        else if (StartsWithIgnoreCase(rest, "nan"u8))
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
                if (exponent < rest.Length && rest[exponent] is (byte)'-' or (byte)'+')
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
            value = double.Parse(Encoding.ASCII.GetString(rest[..end]), NumberStyles.Float, CultureInfo.InvariantCulture);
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

    public static ReadOnlySpan<byte> CommaSeparatedField(ReadOnlySpan<byte> text, uint index)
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
            comma = text[start..].IndexOf((byte)',');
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

    public static double ParseNumber(ReadOnlySpan<byte> text)
    {
        text = ZeroTerminated(text);
        int position = 0;
        int sign = 1;
        int numberBase = 10;
        if (ByteAt(text, position) == '+')
        {
            position++;
        }
        if (ByteAt(text, position) == '-')
        {
            sign = -1;
            position++;
        }
        if (ByteAt(text, position) == '0')
        {
            while (ByteAt(text, ++position) == '0')
            {
            }
            if ((ByteAt(text, position) | 0x20) == 'x')
            {
                position++;
                numberBase = 16;
            }
        }

        int end = position;
        if (numberBase == 16)
        {
            while (IsClass(ByteAt(text, end), HexDigitClass))
            {
                end++;
            }
            if (ByteAt(text, end) == '.')
            {
                end++;
            }
            while (IsClass(ByteAt(text, end), HexDigitClass))
            {
                end++;
            }
        }
        else if (ByteAt(text, position) == '\'')
        {
            return (sbyte)ByteAt(text, position + 1);
        }
        else if (ByteAt(text, position) != 0)
        {
            while (IsClass(ByteAt(text, end), HexDigitClass))
            {
                end++;
            }
            int length = end - position;
            if (length > 0)
            {
                int last = ByteAt(text, end - 1) | 0x20;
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
                else if (ByteAt(text, end) == 'h')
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
                byte character = text[index];
                if (character == '.')
                {
                    scale = numberBase;
                    continue;
                }
                int digit = DigitOf(character);
                if (digit >= numberBase)
                {
                    Log.Warning($"ParseNumber: illegal BASE-N digit(s) in argument! '{Encoding.Latin1.GetString(text)}'");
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

    public static bool IsNumber(ReadOnlySpan<byte> text)
    {
        text = ZeroTerminated(text);
        int index = 0;
        bool exponent = false;
        bool point = false;
        bool sign = true;
        if (ByteAt(text, index) is (byte)'-' or (byte)'+')
        {
            index++;
        }
        if (ByteAt(text, index) == '.')
        {
            index++;
            point = true;
        }
        if (ByteAt(text, index) == '\'')
        {
            index++;
            if (ToLower(ByteAt(text, index)) is >= (byte)'a' and <= (byte)'z' && ByteAt(text, index + 1) == '\'')
            {
                return true;
            }
        }
        if (ByteAt(text, index) == '0' && ToLower(ByteAt(text, index + 1)) == 'x')
        {
            for (index += 2; index < text.Length; index++)
            {
                byte character = ToLower(text[index]);
                if (!IsDigit(character) && character is < (byte)'a' or > (byte)'f')
                {
                    return false;
                }
            }
            return true;
        }
        if (!IsDigit(ByteAt(text, index)))
        {
            return false;
        }
        for (index++; index < text.Length; index++)
        {
            byte character = text[index];
            if (IsDigit(character))
            {
                continue;
            }
            if (!sign && character is (byte)'+' or (byte)'-')
            {
                sign = true;
            }
            else if (!point && character == '.')
            {
                point = true;
            }
            else if (!exponent && ToLower(character) == 'e')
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

    public static bool EqualsIgnoreCase(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        left = ZeroTerminated(left);
        right = ZeroTerminated(right);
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

    internal static float ReadFloat(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadSingleLittleEndian(bytes);

    private static byte ByteAt(ReadOnlySpan<byte> text, int index) => index < text.Length ? text[index] : (byte)0;

    private static bool IsDigit(byte character) => character is >= (byte)'0' and <= (byte)'9';

    private static bool IsHexDigit(byte character) => IsDigit(character) || (character | 0x20) is >= 'a' and <= 'f';

    private static byte ToLower(byte character) => character is >= (byte)'A' and <= (byte)'Z' ? (byte)(character + 32) : character;

    private static bool IsClass(byte character, byte mask) => (s_characterClasses[character & 0x7F] & mask) != 0;

    private static int DigitOf(byte character) => character switch
    {
        >= 0x80 => s_characterClasses[character & 0x7F],
        >= (byte)'0' and <= (byte)'9' => character - '0',
        >= (byte)'A' and <= (byte)'F' => character - 'A' + 10,
        >= (byte)'a' and <= (byte)'f' => character - 'a' + 10,
        _ => 0,
    };

    private static bool StartsWithIgnoreCase(ReadOnlySpan<byte> text, ReadOnlySpan<byte> prefix) =>
        text.Length >= prefix.Length && EqualsIgnoreCase(text[..prefix.Length], prefix);

    private static double HexFloat(ReadOnlySpan<byte> text)
    {
        double value = 0;
        int index = 0;
        int scale = 0;
        bool point = false;
        for (; index < text.Length; index++)
        {
            byte character = text[index];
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
            if (exponentIndex < text.Length && text[exponentIndex] is (byte)'-' or (byte)'+')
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
