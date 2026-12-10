using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace Liberty.Game.Runtime;

public static class CFormat
{
    public static string Sprintf(string format, params object?[] args) => Format(format, args, wide: false);

    public static string Swprintf(string format, params object?[] args) => Format(format, args, wide: true);

    private static string Format(string format, object?[] args, bool wide)
    {
        StringBuilder output = new(format.Length + 16);
        int next = 0;
        for (int index = 0; index < format.Length; index++)
        {
            char character = format[index];
            if (character != '%')
            {
                output.Append(character);
                continue;
            }

            Spec spec = default;
            spec.Precision = -1;
            index++;
            for (; index < format.Length; index++)
            {
                switch (format[index])
                {
                    case '-':
                        spec.Left = true;
                        continue;
                    case '+':
                        spec.Plus = true;
                        continue;
                    case ' ':
                        spec.Space = true;
                        continue;
                    case '#':
                        spec.Alternate = true;
                        continue;
                    case '0':
                        spec.Zero = true;
                        continue;
                }
                break;
            }
            if (At(format, index) == '*')
            {
                spec.Width = (int)Integer(Argument(args, ref next), 32, signed: true);
                if (spec.Width < 0)
                {
                    spec.Left = true;
                    spec.Width = -spec.Width;
                }
                index++;
            }
            else
            {
                while (char.IsAsciiDigit(At(format, index)))
                {
                    spec.Width = spec.Width * 10 + (format[index++] - '0');
                }
            }
            if (At(format, index) == '.')
            {
                index++;
                spec.Precision = 0;
                if (At(format, index) == '*')
                {
                    spec.Precision = (int)Integer(Argument(args, ref next), 32, signed: true);
                    if (spec.Precision < 0)
                    {
                        spec.Precision = -1;
                    }
                    index++;
                }
                else
                {
                    while (char.IsAsciiDigit(At(format, index)))
                    {
                        spec.Precision = spec.Precision * 10 + (format[index++] - '0');
                    }
                }
            }

            int bits = 32;
            int textKind = 0;
            switch (At(format, index))
            {
                case 'h':
                    index++;
                    if (At(format, index) == 'h')
                    {
                        index++;
                        bits = 8;
                    }
                    else
                    {
                        bits = 16;
                    }
                    textKind = 1;
                    break;
                case 'l':
                    index++;
                    if (At(format, index) == 'l')
                    {
                        index++;
                        bits = 64;
                    }
                    textKind = 2;
                    break;
                case 'w':
                    index++;
                    textKind = 2;
                    break;
                case 'L':
                    index++;
                    break;
                case 'j':
                    index++;
                    bits = 64;
                    break;
                case 'z':
                case 't':
                    index++;
                    bits = IntPtr.Size * 8;
                    break;
                case 'I':
                    index++;
                    if (At(format, index) == '6' && At(format, index + 1) == '4')
                    {
                        index += 2;
                        bits = 64;
                    }
                    else if (At(format, index) == '3' && At(format, index + 1) == '2')
                    {
                        index += 2;
                    }
                    else
                    {
                        bits = IntPtr.Size * 8;
                    }
                    break;
            }

            char conversion = At(format, index);
            string body;
            string prefix = "";
            bool numeric = true;
            bool finite = true;
            switch (conversion)
            {
                case '%':
                    output.Append('%');
                    continue;
                case 'd':
                case 'i':
                    {
                        long value = Integer(Argument(args, ref next), bits, signed: true);
                        body = Digits((ulong)Math.Abs((decimal)value), 10, false, spec.Precision);
                        prefix = value < 0 ? "-" : spec.Plus ? "+" : spec.Space ? " " : "";
                        break;
                    }
                case 'u':
                case 'o':
                case 'x':
                case 'X':
                    {
                        ulong value = (ulong)Integer(Argument(args, ref next), bits, signed: false);
                        int radix = conversion == 'u' ? 10 : conversion == 'o' ? 8 : 16;
                        body = Digits(value, radix, conversion == 'X', spec.Precision);
                        if (spec.Alternate && value != 0 && radix == 16)
                        {
                            prefix = conversion == 'X' ? "0X" : "0x";
                        }
                        else if (spec.Alternate && radix == 8 && !body.StartsWith('0'))
                        {
                            body = "0" + body;
                        }
                        break;
                    }
                case 'p':
                    {
                        object? argument = Argument(args, ref next);
                        ulong value = argument is null ? 0 : IsInteger(argument) ? (ulong)Integer(argument, 64, signed: false) :
                            (ulong)ObjectSerial.Of(argument);
                        body = Digits(value, 16, true, IntPtr.Size * 2);
                        spec.Precision = -1;
                        break;
                    }
                case 'c':
                case 'C':
                    {
                        object? argument = Argument(args, ref next);
                        long value = argument is char c ? c : Integer(argument, 32, signed: true);
                        bool wideCharacter = textKind == 2 || (textKind == 0 && (conversion == 'C') != wide);
                        body = wideCharacter ? ((char)value).ToString() : CRuntime.FromAnsiByte((byte)value).ToString();
                        numeric = false;
                        spec.Precision = -1;
                        break;
                    }
                case 's':
                case 'S':
                    {
                        object? argument = Argument(args, ref next);
                        string text = argument switch
                        {
                            null => "(null)",
                            string s => s,
                            char[] characters => new string(characters).Split('\0')[0],
                            _ => argument.ToString() ?? "",
                        };
                        if (spec.Precision >= 0 && text.Length > spec.Precision)
                        {
                            text = text[..spec.Precision];
                        }
                        body = text;
                        numeric = false;
                        spec.Precision = -1;
                        break;
                    }
                case 'e':
                case 'E':
                case 'f':
                case 'F':
                case 'g':
                case 'G':
                    {
                        double value = Real(Argument(args, ref next));
                        body = FormatReal(value, conversion, spec, out bool negative);
                        prefix = negative ? "-" : spec.Plus ? "+" : spec.Space ? " " : "";
                        finite = double.IsFinite(value);
                        if (!finite && spec.Alternate && spec.Precision == 0 && conversion is not ('g' or 'G'))
                        {
                            body = negative ? "." + body : body[..1] + "." + body[1..];
                        }
                        spec.Precision = -1;
                        break;
                    }
                default:
                    throw new FormatException($"printf conversion '%{conversion}' is not supported (\"{format}\")");
            }

            bool zeros = spec.Zero && !spec.Left && !(numeric && spec.Precision >= 0) && finite;
            int padding = spec.Width - prefix.Length - body.Length;
            if (padding > 0 && !spec.Left && !zeros)
            {
                output.Append(' ', padding);
            }
            output.Append(prefix);
            if (padding > 0 && zeros)
            {
                output.Append('0', padding);
            }
            output.Append(body);
            if (padding > 0 && spec.Left)
            {
                output.Append(' ', padding);
            }
        }
        return output.ToString();
    }

    private struct Spec
    {
        public bool Left;
        public bool Plus;
        public bool Space;
        public bool Alternate;
        public bool Zero;
        public int Width;
        public int Precision;
    }

    private static char At(string text, int index) => index < text.Length ? text[index] : '\0';

    private static object? Argument(object?[] args, ref int next)
    {
        if (next >= args.Length)
        {
            throw new FormatException("printf: fewer arguments than the format reads");
        }
        return args[next++];
    }

    private static bool IsInteger(object argument) =>
        argument is int or uint or long or ulong or short or ushort or byte or sbyte or char or bool or nint or nuint || argument is Enum;

    private static long Integer(object? argument, int bits, bool signed)
    {
        long raw = argument switch
        {
            null => 0,
            int value => value,
            uint value => value,
            long value => value,
            ulong value => unchecked((long)value),
            short value => value,
            ushort value => value,
            byte value => value,
            sbyte value => value,
            char value => value,
            bool value => value ? 1 : 0,
            nint value => value,
            nuint value => unchecked((long)value),
            Enum value => Convert.ToInt64(value, CultureInfo.InvariantCulture),
            _ => throw new FormatException($"printf: an integer conversion of a {argument.GetType().Name}"),
        };
        return bits switch
        {
            8 => signed ? (sbyte)raw : (byte)raw,
            16 => signed ? (short)raw : (ushort)raw,
            32 => signed ? (int)raw : (uint)raw,
            _ => raw,
        };
    }

    private static double Real(object? argument) => argument switch
    {
        double value => value,
        float value => value,
        _ => throw new FormatException($"printf: a floating point conversion of {(argument is null ? "null" : "a " + argument.GetType().Name)}"),
    };

    private static string Digits(ulong value, int radix, bool upper, int precision)
    {
        string digits = radix switch
        {
            10 => value.ToString(CultureInfo.InvariantCulture),
            16 => value.ToString(upper ? "X" : "x", CultureInfo.InvariantCulture),
            _ => Convert.ToString(unchecked((long)value), 8),
        };
        if (precision == 0 && value == 0)
        {
            return "";
        }
        return precision > digits.Length ? new string('0', precision - digits.Length) + digits : digits;
    }

    private static string FormatReal(double value, char conversion, Spec spec, out bool negative)
    {
        negative = double.IsNegative(value);
        bool upper = char.IsUpper(conversion);
        if (double.IsNaN(value))
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            bool quiet = (bits & 0x0008000000000000) != 0;
            string text = negative && quiet && (bits & 0x0007FFFFFFFFFFFF) == 0 ? "nan(ind)" : quiet ? "nan" : "nan(snan)";
            return upper ? text.ToUpperInvariant() : text;
        }
        if (double.IsInfinity(value))
        {
            return upper ? "INF" : "inf";
        }

        int precision = spec.Precision < 0 ? 6 : spec.Precision;
        (string digits, int point) = ExactDigits(Math.Abs(value));
        switch (char.ToLowerInvariant(conversion))
        {
            case 'f':
                return Fixed(digits, point, precision, spec.Alternate);
            case 'e':
                return Scientific(digits, point, precision, spec.Alternate, upper);
            default:
                {
                    int significant = precision == 0 ? 1 : precision;
                    (string rounded, int roundedPoint) = Round(digits, point, significant);
                    int exponent = rounded.Length == 0 ? 0 : roundedPoint - 1;
                    string text = significant > exponent && exponent >= -4 ?
                        Fixed(digits, point, significant - 1 - exponent, spec.Alternate) :
                        Scientific(digits, point, significant - 1, spec.Alternate, upper);
                    return spec.Alternate ? text : TrimFraction(text);
                }
        }
    }

    private static string Fixed(string digits, int point, int precision, bool alternate)
    {
        (string rounded, int roundedPoint) = Round(digits, point, point + precision);
        StringBuilder text = new();
        if (roundedPoint <= 0)
        {
            text.Append('0');
        }
        else
        {
            for (int index = 0; index < roundedPoint; index++)
            {
                text.Append(index < rounded.Length ? rounded[index] : '0');
            }
        }
        if (precision > 0 || alternate)
        {
            text.Append('.');
        }
        for (int index = 0; index < precision; index++)
        {
            int digit = roundedPoint + index;
            text.Append(digit >= 0 && digit < rounded.Length ? rounded[digit] : '0');
        }
        return text.ToString();
    }

    private static string Scientific(string digits, int point, int precision, bool alternate, bool upper)
    {
        (string rounded, int roundedPoint) = Round(digits, point, precision + 1);
        int exponent = rounded.Length == 0 ? 0 : roundedPoint - 1;
        StringBuilder text = new();
        text.Append(rounded.Length > 0 ? rounded[0] : '0');
        if (precision > 0 || alternate)
        {
            text.Append('.');
        }
        for (int index = 1; index <= precision; index++)
        {
            text.Append(index < rounded.Length ? rounded[index] : '0');
        }
        text.Append(upper ? 'E' : 'e');
        text.Append(exponent < 0 ? '-' : '+');
        text.Append(Math.Abs(exponent).ToString("00", CultureInfo.InvariantCulture));
        return text.ToString();
    }

    private static string TrimFraction(string text)
    {
        int exponent = text.IndexOfAny(['e', 'E']);
        string mantissa = exponent < 0 ? text : text[..exponent];
        string suffix = exponent < 0 ? "" : text[exponent..];
        if (mantissa.Contains('.'))
        {
            mantissa = mantissa.TrimEnd('0').TrimEnd('.');
        }
        return mantissa + suffix;
    }

    private static (string Digits, int Point) ExactDigits(double value)
    {
        if (value == 0)
        {
            return ("", 0);
        }
        long bits = BitConverter.DoubleToInt64Bits(value);
        int exponent = (int)((bits >> 52) & 0x7FF);
        ulong mantissa = (ulong)bits & 0xFFFFFFFFFFFFF;
        if (exponent == 0)
        {
            exponent = 1;
        }
        else
        {
            mantissa |= 1UL << 52;
        }
        exponent -= 1075;
        string digits;
        int point;
        if (exponent >= 0)
        {
            digits = (new BigInteger(mantissa) << exponent).ToString(CultureInfo.InvariantCulture);
            point = digits.Length;
        }
        else
        {
            digits = (new BigInteger(mantissa) * BigInteger.Pow(5, -exponent)).ToString(CultureInfo.InvariantCulture);
            point = digits.Length + exponent;
        }
        int end = digits.Length;
        while (end > 0 && digits[end - 1] == '0')
        {
            end--;
        }
        return (digits[..end], point);
    }

    private static (string Digits, int Point) Round(string digits, int point, int count)
    {
        if (count >= digits.Length)
        {
            return (digits, point);
        }
        if (count < 0)
        {
            return ("", point);
        }
        bool up;
        char first = digits[count];
        if (first != '5')
        {
            up = first > '5';
        }
        else if (count + 1 < digits.Length)
        {
            up = true;
        }
        else
        {
            up = count > 0 && (digits[count - 1] - '0') % 2 == 1;
        }
        char[] kept = digits[..count].ToCharArray();
        if (up)
        {
            int index = count - 1;
            while (index >= 0 && kept[index] == '9')
            {
                kept[index--] = '0';
            }
            if (index < 0)
            {
                return (("1" + new string(kept)).TrimEnd('0'), point + 1);
            }
            kept[index]++;
        }
        return (new string(kept).TrimEnd('0'), point);
    }

    public static int Sscanf(string text, string format, out ScanValues values)
    {
        List<object> found = [];
        values = new ScanValues(found);
        int position = 0;
        int assigned = 0;
        for (int index = 0; index < format.Length; index++)
        {
            char character = format[index];
            if (CRuntime.isspace(character))
            {
                while (position < text.Length && CRuntime.isspace(text[position]))
                {
                    position++;
                }
                continue;
            }
            if (character != '%' || At(format, index + 1) == '%')
            {
                if (character == '%')
                {
                    index++;
                    while (position < text.Length && CRuntime.isspace(text[position]))
                    {
                        position++;
                    }
                }
                if (position >= text.Length)
                {
                    return assigned == 0 && found.Count == 0 ? -1 : assigned;
                }
                if (text[position] != format[index])
                {
                    return assigned;
                }
                position++;
                continue;
            }

            index++;
            bool skip = false;
            if (At(format, index) == '*')
            {
                skip = true;
                index++;
            }
            int width = 0;
            while (char.IsAsciiDigit(At(format, index)))
            {
                width = width * 10 + (format[index++] - '0');
            }
            while (At(format, index) is 'h' or 'l' or 'L' or 'w' or 'I' or '6' or '4' or '3' or '2' or 'z' or 'j' or 't')
            {
                index++;
            }
            char conversion = At(format, index);
            if (conversion == 'n')
            {
                if (!skip)
                {
                    found.Add(position);
                }
                continue;
            }
            if (conversion is not ('c' or '['))
            {
                while (position < text.Length && CRuntime.isspace(text[position]))
                {
                    position++;
                }
            }
            if (position >= text.Length)
            {
                return assigned == 0 ? -1 : assigned;
            }
            int limit = width > 0 ? Math.Min(text.Length, position + width) : text.Length;
            object? value;
            switch (conversion)
            {
                case 'd':
                case 'i':
                case 'u':
                case 'x':
                case 'X':
                case 'o':
                    {
                        int radix = conversion switch { 'd' or 'u' => 10, 'i' => 0, 'o' => 8, _ => 16 };
                        string field = text[position..limit];
                        int end;
                        long number = conversion is 'd' or 'i' ? CRuntime.strtol(field, out end, radix) :
                            CRuntime.strtoul(field, out end, radix);
                        if (end == 0)
                        {
                            return assigned;
                        }
                        position += end;
                        value = conversion is 'd' or 'i' ? (int)number : (object)(uint)number;
                        break;
                    }
                case 'f':
                case 'e':
                case 'E':
                case 'g':
                case 'G':
                case 'a':
                    {
                        int end = RealLength(text, position, limit);
                        if (end == position)
                        {
                            return assigned;
                        }
                        value = (float)CRuntime.atof(text[position..end]);
                        position = end;
                        break;
                    }
                case 's':
                    {
                        int end = position;
                        while (end < limit && !CRuntime.isspace(text[end]))
                        {
                            end++;
                        }
                        value = text[position..end];
                        position = end;
                        break;
                    }
                case 'c':
                    {
                        int end = Math.Min(text.Length, position + Math.Max(width, 1));
                        value = text[position..end];
                        position = end;
                        break;
                    }
                case '[':
                    {
                        index++;
                        bool negate = At(format, index) == '^';
                        if (negate)
                        {
                            index++;
                        }
                        int setStart = index;
                        if (At(format, index) == ']')
                        {
                            index++;
                        }
                        while (index < format.Length && format[index] != ']')
                        {
                            index++;
                        }
                        string set = format[setStart..index];
                        int end = position;
                        while (end < limit && InSet(set, text[end]) != negate)
                        {
                            end++;
                        }
                        if (end == position)
                        {
                            return assigned;
                        }
                        value = text[position..end];
                        position = end;
                        break;
                    }
                default:
                    throw new FormatException($"scanf conversion '%{conversion}' is not supported (\"{format}\")");
            }
            if (!skip)
            {
                found.Add(value);
                assigned++;
            }
        }
        return assigned;
    }

    public static int Swscanf(string text, string format, out ScanValues values) => Sscanf(text, format, out values);

    private static bool InSet(string set, char character)
    {
        for (int index = 0; index < set.Length; index++)
        {
            if (index + 2 < set.Length && set[index + 1] == '-')
            {
                if (character >= set[index] && character <= set[index + 2])
                {
                    return true;
                }
                index += 2;
            }
            else if (set[index] == character)
            {
                return true;
            }
        }
        return false;
    }

    private static int RealLength(string text, int position, int limit)
    {
        int end = position;
        if (end < limit && text[end] is '+' or '-')
        {
            end++;
        }
        int digits = 0;
        while (end < limit && char.IsAsciiDigit(text[end]))
        {
            end++;
            digits++;
        }
        if (end < limit && text[end] == '.')
        {
            end++;
            while (end < limit && char.IsAsciiDigit(text[end]))
            {
                end++;
                digits++;
            }
        }
        if (digits == 0)
        {
            return position;
        }
        if (end < limit && (text[end] | 0x20) == 'e')
        {
            int exponent = end + 1;
            if (exponent < limit && text[exponent] is '+' or '-')
            {
                exponent++;
            }
            if (exponent < limit && char.IsAsciiDigit(text[exponent]))
            {
                while (exponent < limit && char.IsAsciiDigit(text[exponent]))
                {
                    exponent++;
                }
                end = exponent;
            }
        }
        return end;
    }
}

public sealed class ScanValues
{
    private readonly List<object> values;

    internal ScanValues(List<object> values)
    {
        this.values = values;
    }

    public int Count => values.Count;

    public bool Has(int index) => index < values.Count;

    public int Int(int index) => values[index] is uint value ? unchecked((int)value) : (int)values[index];

    public uint UInt(int index) => values[index] is int value ? unchecked((uint)value) : (uint)values[index];

    public float Float(int index) => (float)values[index];

    public string String(int index) => (string)values[index];

    public void Assign(int index, ref int target)
    {
        if (Has(index))
        {
            target = Int(index);
        }
    }

    public void Assign(int index, ref uint target)
    {
        if (Has(index))
        {
            target = UInt(index);
        }
    }

    public void Assign(int index, ref float target)
    {
        if (Has(index))
        {
            target = Float(index);
        }
    }

    public void Assign(int index, ref string target)
    {
        if (Has(index))
        {
            target = String(index);
        }
    }
}
