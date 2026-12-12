using System;
using System.Collections.Generic;
using System.Numerics;
using Liberty.Graphics.Resources;

namespace Liberty.Graphics.Textures;

internal sealed class FormatMaps
{
    private readonly List<FormatMap> _maps = [];

    public FormatMaps(string? profileLines)
    {
        Add(8, 8, 8, 8, -1, 0, PixelFormat.DaOp);
        Add(-1, -1, -1, -1, 1, 0, PixelFormat.DaA1);
        Add(-1, -1, -1, -1, 4, 0, PixelFormat.DaA4);
        Add(-1, -1, -1, -1, 8, 0, PixelFormat.DaA8);
        Add(-1, -1, -1, -1, -1, 0, PixelFormat.DaOt);
        Add(-1, -1, -1, -1, -1, 1, PixelFormat.DaA1);
        Add(-1, -1, -1, -1, -1, 4, PixelFormat.DaA4);
        Add(-1, -1, -1, -1, -1, -1, PixelFormat.DaA8);

        foreach (string line in (profileLines ?? "").Split('\n'))
        {
            ReadLine(line.TrimEnd('\r'));
        }
    }

    public bool Choose(PixelFormat source, out PixelFormat format)
    {
        format = PixelFormat.Unknown;
        if (source is >= PixelFormat.Dxt1 and <= PixelFormat.Dxt5)
        {
            format = source;
            return true;
        }
        if (source == PixelFormat.Unknown || source >= PixelFormat.MaxUncompressed)
        {
            return false;
        }

        PixelLayout layout = SurfaceFormats.Layout(SurfaceFormats.FromPixelFormat(source));
        uint[] widths = layout.Indexed ? [8, 8, 8, 8, 0] :
            [(uint)layout.Bits, Width(layout.RedMask), Width(layout.GreenMask), Width(layout.BlueMask), Width(layout.AlphaMask)];
        uint alphaUsed = layout.Indexed ? 0 : widths[4];
        foreach (FormatMap map in _maps)
        {
            if (map.Matches(widths, alphaUsed))
            {
                format = map.Format;
                return true;
            }
        }
        return false;
    }

    private static uint Width(uint mask) => (uint)BitOperations.PopCount(mask);

    private void Add(int bits, int red, int green, int blue, int alpha, int alphaUsed, PixelFormat format) =>
        _maps.Add(new FormatMap([bits, red, green, blue, alpha, alphaUsed], format));

    private void ReadLine(string line)
    {
        int comment = line.IndexOf(';');
        string text = (comment >= 0 ? line[..comment] : line).TrimStart(' ', '\t');
        if (text.StartsWith("cle", StringComparison.OrdinalIgnoreCase))
        {
            _maps.Clear();
            return;
        }
        int equals = text.IndexOf('=');
        string mask = equals >= 0 ? text[..equals] : text;
        string fourCC = equals >= 0 ? text[(equals + 1)..].TrimStart(' ', '\t') : "";
        if (fourCC.Length == 0)
        {
            return;
        }

        int[] fields = new int[6];
        int position = 0;
        for (int field = 0; field < fields.Length; field++)
        {
            int start = position;
            while (position < mask.Length && (mask[position] is ' ' or '\t' || (field > 0 && mask[position] == ':')))
            {
                position++;
            }
            while (position < mask.Length && (char.IsAsciiDigit(mask[position]) || mask[position] == '*'))
            {
                position++;
            }
            string value = start < mask.Length ? mask[start..position] : "";
            fields[field] = value.Contains('*') ? -1 : ParseInteger(value);
            position++;
        }
        _maps.Add(new FormatMap(fields, FromFourCC(fourCC)));
    }

    private static int ParseInteger(string text)
    {
        ReadOnlySpan<char> rest = text.AsSpan().TrimStart(" \t\r\n\v\f");
        bool negative = rest.Length > 0 && rest[0] == '-';
        if (rest.Length > 0 && rest[0] is '+' or '-')
        {
            rest = rest[1..];
        }
        int result = 0;
        for (int index = 0; index < rest.Length && char.IsAsciiDigit(rest[index]); index++)
        {
            result = unchecked(result * 10 + (rest[index] - '0'));
        }
        return negative ? -result : result;
    }

    private static PixelFormat FromFourCC(string fourCC) => (fourCC.Length >= 4 ? fourCC[..4] : fourCC) switch
    {
        "DAOP" => PixelFormat.DaOp,
        "DAOT" => PixelFormat.DaOt,
        "DAAA" => PixelFormat.DaAa,
        "DAAL" => PixelFormat.DaAl,
        "DAA1" => PixelFormat.DaA1,
        "DAA4" => PixelFormat.DaA4,
        "DAA8" => PixelFormat.DaA8,
        "DXT1" => PixelFormat.Dxt1,
        "DXT2" => PixelFormat.Dxt2,
        "DXT3" => PixelFormat.Dxt3,
        "DXT4" => PixelFormat.Dxt4,
        "DXT5" => PixelFormat.Dxt5,
        _ => PixelFormat.Unknown,
    };

    private readonly record struct FormatMap(int[] Values, PixelFormat Format)
    {
        public bool Matches(ReadOnlySpan<uint> widths, uint alphaUsed)
        {
            for (int index = 0; index < widths.Length; index++)
            {
                if (Values[index] >= 0 && widths[index] != (uint)Values[index])
                {
                    return false;
                }
            }
            return Values[5] < 0 || alphaUsed == (uint)Values[5];
        }
    }
}
