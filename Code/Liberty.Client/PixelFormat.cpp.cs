
namespace Liberty.Client;
using static Liberty.Client.PixelFormat_cpp;

public partial class PixelFormatID
{
    public bool init(uint bits, uint rbits, uint gbits, uint bbits, uint abits)
    {
        for (uint i = 0; i < UNCOMPRESSED_COUNT; i++)
        {
            PixelFormatDesc desc = pixelFormats[i];

            if (desc.bits == bits && (abits != 0) == desc.has_alpha && rbits == desc.rwidth && gbits == desc.gwidth &&
                bbits == desc.bwidth && abits == desc.awidth)
            {
                pf = (global::Liberty.Graphics.PixelFormat)desc.pf;
                return true;
            }
        }
        pf = global::Liberty.Graphics.PixelFormat.Unknown;
        return false;
    }
}

public static partial class Globals
{
    public static PixelFormatDesc? pf_to_pixel_format(global::Liberty.Graphics.PixelFormat pf)
    {
        if ((uint)pf >= FORMAT_COUNT)
        {
            return pixelFormats[0];
        }
        return pixelFormats[(int)pf];
    }
}

internal static partial class PixelFormat_cpp
{
    internal static readonly PixelFormatDesc[] pixelFormats = new PixelFormatDesc[]
    {
        new PixelFormatDesc { pf = 0, bits = 0, rwidth = 0, gwidth = 0, bwidth = 0, awidth = 0, has_alpha = false },
        new PixelFormatDesc { pf = 1, bits = 8, rwidth = 0, gwidth = 0, bwidth = 0, awidth = 0, has_alpha = false },
        new PixelFormatDesc { pf = 2, bits = 24, rwidth = 8, gwidth = 8, bwidth = 8, awidth = 0, has_alpha = false },
        new PixelFormatDesc { pf = 3, bits = 16, rwidth = 5, gwidth = 6, bwidth = 5, awidth = 0, has_alpha = false },
        new PixelFormatDesc { pf = 4, bits = 16, rwidth = 5, gwidth = 5, bwidth = 5, awidth = 0, has_alpha = false },
        new PixelFormatDesc { pf = 5, bits = 16, rwidth = 4, gwidth = 4, bwidth = 4, awidth = 4, has_alpha = true },
        new PixelFormatDesc { pf = 6, bits = 16, rwidth = 5, gwidth = 5, bwidth = 5, awidth = 1, has_alpha = true },
        new PixelFormatDesc { pf = 7, bits = 32, rwidth = 8, gwidth = 8, bwidth = 8, awidth = 8, has_alpha = true },
        new PixelFormatDesc { pf = 8, bits = 32, rwidth = 8, gwidth = 8, bwidth = 8, awidth = 0, has_alpha = false },
        new PixelFormatDesc { pf = 9, bits = 0, rwidth = 0, gwidth = 0, bwidth = 0, awidth = 0, has_alpha = false },
        new PixelFormatDesc { pf = 10, bits = 0, rwidth = 0, gwidth = 0, bwidth = 0, awidth = 1, has_alpha = true },
        new PixelFormatDesc { pf = 11, bits = 0, rwidth = 0, gwidth = 0, bwidth = 0, awidth = 0, has_alpha = true },
        new PixelFormatDesc { pf = 12, bits = 0, rwidth = 0, gwidth = 0, bwidth = 0, awidth = 0, has_alpha = true },
        new PixelFormatDesc { pf = 13, bits = 0, rwidth = 0, gwidth = 0, bwidth = 0, awidth = 0, has_alpha = true },
        new PixelFormatDesc { pf = 14, bits = 0, rwidth = 0, gwidth = 0, bwidth = 0, awidth = 0, has_alpha = true },
    };
    internal const uint FORMAT_COUNT = 15;
    internal const uint UNCOMPRESSED_COUNT = 9;
}
