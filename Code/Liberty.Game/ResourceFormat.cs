using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;

namespace Liberty.Game;

public static class ResourceFormat
{
    public static string Format(string format, params object?[] arguments) => Format(format, arguments, wide: false);

    public static string FormatWide(string format, params object?[] arguments) => Format(format, arguments, wide: true);

    private const int FunctionTextKind = 0;

    private const int NarrowTextKind = 1;

    private const int WideTextKind = 2;

    private static string Format(string format, object?[] arguments, bool wide)
    {
        StringBuilder output = new(format.Length + 16);
        int argumentIndex = 0;
        for (int index = 0; index < format.Length; index++)
        {
            char character = format[index];
            if (character != '%')
            {
                output.Append(character);
                continue;
            }

            ConversionSpecification specification = default;
            specification.Precision = -1;
            index++;
            for (; index < format.Length; index++)
            {
                switch (format[index])
                {
                    case '-':
                        specification.LeftJustify = true;
                        continue;
                    case '+':
                        specification.ForceSign = true;
                        continue;
                    case ' ':
                        specification.SpaceForPositive = true;
                        continue;
                    case '#':
                        specification.AlternateForm = true;
                        continue;
                    case '0':
                        specification.ZeroPad = true;
                        continue;
                }
                break;
            }
            if (CharacterAt(format, index) == '*')
            {
                specification.Width = (int)Integer(Argument(arguments, ref argumentIndex), 32, signed: true);
                if (specification.Width < 0)
                {
                    specification.LeftJustify = true;
                    specification.Width = -specification.Width;
                }
                index++;
            }
            else
            {
                while (char.IsAsciiDigit(CharacterAt(format, index)))
                {
                    specification.Width = specification.Width * 10 + (format[index++] - '0');
                }
            }
            if (CharacterAt(format, index) == '.')
            {
                index++;
                specification.Precision = 0;
                if (CharacterAt(format, index) == '*')
                {
                    specification.Precision = (int)Integer(Argument(arguments, ref argumentIndex), 32, signed: true);
                    if (specification.Precision < 0)
                    {
                        specification.Precision = -1;
                    }
                    index++;
                }
                else
                {
                    while (char.IsAsciiDigit(CharacterAt(format, index)))
                    {
                        specification.Precision = specification.Precision * 10 + (format[index++] - '0');
                    }
                }
            }

            int integerBits = 32;
            int textKind = FunctionTextKind;
            switch (CharacterAt(format, index))
            {
                case 'h':
                    index++;
                    if (CharacterAt(format, index) == 'h')
                    {
                        index++;
                        integerBits = 8;
                    }
                    else
                    {
                        integerBits = 16;
                    }
                    textKind = NarrowTextKind;
                    break;
                case 'l':
                    index++;
                    if (CharacterAt(format, index) == 'l')
                    {
                        index++;
                        integerBits = 64;
                    }
                    textKind = WideTextKind;
                    break;
                case 'w':
                    index++;
                    textKind = WideTextKind;
                    break;
                case 'L':
                    index++;
                    break;
                case 'j':
                    index++;
                    integerBits = 64;
                    break;
                case 'z':
                case 't':
                    index++;
                    integerBits = IntPtr.Size * 8;
                    break;
                case 'I':
                    index++;
                    if (CharacterAt(format, index) == '6' && CharacterAt(format, index + 1) == '4')
                    {
                        index += 2;
                        integerBits = 64;
                    }
                    else if (CharacterAt(format, index) == '3' && CharacterAt(format, index + 1) == '2')
                    {
                        index += 2;
                    }
                    else
                    {
                        integerBits = IntPtr.Size * 8;
                    }
                    break;
            }

            char conversion = CharacterAt(format, index);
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
                        long value = Integer(Argument(arguments, ref argumentIndex), integerBits, signed: true);
                        body = Digits((ulong)Math.Abs((decimal)value), 10, false, specification.Precision);
                        prefix = value < 0 ? "-" : specification.ForceSign ? "+" : specification.SpaceForPositive ? " " : "";
                        break;
                    }
                case 'u':
                case 'o':
                case 'x':
                case 'X':
                    {
                        ulong value = (ulong)Integer(Argument(arguments, ref argumentIndex), integerBits, signed: false);
                        int radix = conversion == 'u' ? 10 : conversion == 'o' ? 8 : 16;
                        body = Digits(value, radix, conversion == 'X', specification.Precision);
                        if (specification.AlternateForm && value != 0 && radix == 16)
                        {
                            prefix = conversion == 'X' ? "0X" : "0x";
                        }
                        else if (specification.AlternateForm && radix == 8 && !body.StartsWith('0'))
                        {
                            body = "0" + body;
                        }
                        break;
                    }
                case 'p':
                    {
                        object? argument = Argument(arguments, ref argumentIndex);
                        ulong value = argument is null ? 0 : IsInteger(argument) ? (ulong)Integer(argument, 64, signed: false) :
                            (ulong)RuntimeHelpers.GetHashCode(argument);
                        body = Digits(value, 16, true, IntPtr.Size * 2);
                        specification.Precision = -1;
                        break;
                    }
                case 'c':
                case 'C':
                    {
                        object? argument = Argument(arguments, ref argumentIndex);
                        long value = argument is char characterArgument ? characterArgument : Integer(argument, 32, signed: true);
                        bool wideCharacter = textKind == WideTextKind || (textKind == FunctionTextKind && (conversion == 'C') != wide);
                        body = wideCharacter ? ((char)value).ToString() : ((char)(byte)value).ToString();
                        numeric = false;
                        specification.Precision = -1;
                        break;
                    }
                case 's':
                case 'S':
                    {
                        object? argument = Argument(arguments, ref argumentIndex);
                        string text = argument switch
                        {
                            null => "(null)",
                            string textArgument => textArgument,
                            char[] characters => new string(characters).Split('\0')[0],
                            _ => argument.ToString() ?? "",
                        };
                        if (specification.Precision >= 0 && text.Length > specification.Precision)
                        {
                            text = text[..specification.Precision];
                        }
                        body = text;
                        numeric = false;
                        specification.Precision = -1;
                        break;
                    }
                case 'e':
                case 'E':
                case 'f':
                case 'F':
                case 'g':
                case 'G':
                    {
                        double value = Real(Argument(arguments, ref argumentIndex));
                        body = FormatReal(value, conversion, specification, out bool negative);
                        prefix = negative ? "-" : specification.ForceSign ? "+" : specification.SpaceForPositive ? " " : "";
                        finite = double.IsFinite(value);
                        if (!finite && specification.AlternateForm && specification.Precision == 0 && conversion is not ('g' or 'G'))
                        {
                            body = negative ? "." + body : body[..1] + "." + body[1..];
                        }
                        specification.Precision = -1;
                        break;
                    }
                default:
                    throw new FormatException($"printf conversion '%{conversion}' is not supported (\"{format}\")");
            }

            bool padWithZeros = specification.ZeroPad && !specification.LeftJustify && !(numeric && specification.Precision >= 0) && finite;
            int padding = specification.Width - prefix.Length - body.Length;
            if (padding > 0 && !specification.LeftJustify && !padWithZeros)
            {
                output.Append(' ', padding);
            }
            output.Append(prefix);
            if (padding > 0 && padWithZeros)
            {
                output.Append('0', padding);
            }
            output.Append(body);
            if (padding > 0 && specification.LeftJustify)
            {
                output.Append(' ', padding);
            }
        }
        return output.ToString();
    }

    private struct ConversionSpecification
    {
        public bool LeftJustify;
        public bool ForceSign;
        public bool SpaceForPositive;
        public bool AlternateForm;
        public bool ZeroPad;
        public int Width;
        public int Precision;
    }

    private static char CharacterAt(string text, int index) => index < text.Length ? text[index] : '\0';

    private static object? Argument(object?[] arguments, ref int argumentIndex)
    {
        if (argumentIndex >= arguments.Length)
        {
            throw new FormatException("printf: fewer arguments than the format reads");
        }
        return arguments[argumentIndex++];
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

    private static string FormatReal(double value, char conversion, ConversionSpecification specification, out bool negative)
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

        int precision = specification.Precision < 0 ? 6 : specification.Precision;
        (string digits, int point) = ExactDigits(Math.Abs(value));
        switch (char.ToLowerInvariant(conversion))
        {
            case 'f':
                return Fixed(digits, point, precision, specification.AlternateForm);
            case 'e':
                return Scientific(digits, point, precision, specification.AlternateForm, upper);
            default:
                {
                    int significant = precision == 0 ? 1 : precision;
                    (string rounded, int roundedPoint) = Round(digits, point, significant);
                    int exponent = rounded.Length == 0 ? 0 : roundedPoint - 1;
                    string text = significant > exponent && exponent >= -4 ?
                        Fixed(digits, point, significant - 1 - exponent, specification.AlternateForm) :
                        Scientific(digits, point, significant - 1, specification.AlternateForm, upper);
                    return specification.AlternateForm ? text : TrimFraction(text);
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
        bool roundUp;
        char firstDropped = digits[count];
        if (firstDropped != '5')
        {
            roundUp = firstDropped > '5';
        }
        else if (count + 1 < digits.Length)
        {
            roundUp = true;
        }
        else
        {
            roundUp = count > 0 && (digits[count - 1] - '0') % 2 == 1;
        }
        char[] kept = digits[..count].ToCharArray();
        if (roundUp)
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
}
