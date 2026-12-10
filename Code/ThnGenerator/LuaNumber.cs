using System;

namespace Liberty.ThnGenerator;

internal static class LuaNumber
{
    public static double ParseConstant(string text)
    {
        bool negative = text.StartsWith('-');
        double value = Parse(text.AsSpan(negative ? 1 : 0));
        if (value < 0)
        {
            throw new FormatException($"cannot convert number '{text}'");
        }
        return negative ? -value : value;
    }

    public static double Parse(ReadOnlySpan<char> text)
    {
        double value = 0.0;
        int point = 0;
        int index = 0;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            value = 10.0 * value + (text[index++] - '0');
        }
        if (index < text.Length && text[index] == '.')
        {
            index++;
            while (index < text.Length && char.IsAsciiDigit(text[index]))
            {
                value = 10.0 * value + (text[index++] - '0');
                point++;
            }
        }
        if (index < text.Length && char.ToUpperInvariant(text[index]) == 'E')
        {
            int exponent = 0;
            int sign = 1;
            index++;
            if (index < text.Length && text[index] == '-')
            {
                index++;
                sign = -1;
            }
            else if (index < text.Length && text[index] == '+')
            {
                index++;
            }
            if (index >= text.Length || !char.IsAsciiDigit(text[index]))
            {
                return -1;
            }
            do
            {
                exponent = 10 * exponent + (text[index++] - '0');
            }
            while (index < text.Length && char.IsAsciiDigit(text[index]));
            point -= sign * exponent;
        }
        while (index < text.Length && IsSpace(text[index]))
        {
            index++;
        }
        if (index != text.Length)
        {
            return -1;
        }
        if (point > 0)
        {
            value /= PowerOfTen((uint)point);
        }
        else if (point < 0)
        {
            value *= PowerOfTen((uint)-point);
        }
        return value;
    }

    private static double PowerOfTen(uint exponent)
    {
        double power = 10.0;
        double result = 1.0;
        for (; exponent != 0; exponent >>= 1)
        {
            if ((exponent & 1) != 0)
            {
                result *= power;
            }
            power *= power;
        }
        return result;
    }

    private static bool IsSpace(char character) => character is ' ' or '\t' or '\n' or '\v' or '\f' or '\r';
}
