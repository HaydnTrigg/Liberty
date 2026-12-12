using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Liberty.Game.Common;

public static class TextConversions
{
    public static void ToHex(string? text, ref string hex)
    {
        StringBuilder result = new();
        foreach (char character in text!)
        {
            if (character == '\0')
            {
                break;
            }
            result.Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
        }
        hex = result.ToString();
    }

    public static void FromHex(string? hex, ref string text)
    {
        if (!hex!.All(char.IsAsciiHexDigit))
        {
            text = hex;
            return;
        }

        StringBuilder result = new();
        for (int offset = 0; offset < hex.Length; offset += 4)
        {
            char character = (char)Convert.ToUInt16(hex.Substring(offset, Math.Min(4, hex.Length - offset)), 16);
            if (character == '\0')
            {
                break;
            }
            result.Append(character);
        }
        text = result.ToString();
    }

    public static string FileTimeToText(long fileTime)
    {
        if (fileTime == 0)
        {
            return "";
        }
        DateTime time = DateTime.FromFileTimeUtc(fileTime);
        CultureInfo user = global::Liberty.Platform.Platform.UserCulture;
        string clock = user.DateTimeFormat.ShortTimePattern.Replace('h', 'H').Replace("t", "").Trim();
        return time.ToString(user.DateTimeFormat.ShortDatePattern, user) + " " + time.ToString(clock, user);
    }

    public static uint SelectOption(string text, OptionSpec[] specs)
    {
        int end = text.IndexOfAny([',', ';', '/', ' ']);
        string token = end < 0 ? text : text[..end];
        foreach (OptionSpec spec in specs)
        {
            if (string.Equals(token, spec.Name, StringComparison.OrdinalIgnoreCase))
            {
                return spec.Value;
            }
        }
        return unchecked((uint)(-1));
    }

    public static void CopyTruncated(ref string buffer, uint size, string? text)
    {
        uint length = 0;
        if (text != null)
        {
            length = (uint)text.Length;
            if (length >= size)
            {
                length = size - 1;
            }
            buffer = text.Substring(0, (int)length);
        }
    }
}
