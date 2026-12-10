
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
        new PixelFormatDesc { pf = 0, bits = 0, rwidth = 0, rmask = 0x0, rl = 0, rr = 0, gwidth = 0, gmask = 0x0, gl = 0, gr = 0, bwidth = 0, bmask = 0x0, bl = 0, br = 0, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = false },
        new PixelFormatDesc { pf = 1, bits = 8, rwidth = 0, rmask = 0x0, rl = 0, rr = 0, gwidth = 0, gmask = 0x0, gl = 0, gr = 0, bwidth = 0, bmask = 0x0, bl = 0, br = 0, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = false },
        new PixelFormatDesc { pf = 2, bits = 24, rwidth = 8, rmask = 0xFF0000, rl = 16, rr = 0, gwidth = 8, gmask = 0xFF00, gl = 8, gr = 0, bwidth = 8, bmask = 0xFF, bl = 0, br = 0, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = false },
        new PixelFormatDesc { pf = 3, bits = 16, rwidth = 5, rmask = 0xF800, rl = 11, rr = 3, gwidth = 6, gmask = 0x7E0, gl = 5, gr = 2, bwidth = 5, bmask = 0x1F, bl = 0, br = 3, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = false },
        new PixelFormatDesc { pf = 4, bits = 16, rwidth = 5, rmask = 0x7C00, rl = 10, rr = 3, gwidth = 5, gmask = 0x3E0, gl = 5, gr = 3, bwidth = 5, bmask = 0x1F, bl = 0, br = 3, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = false },
        new PixelFormatDesc { pf = 5, bits = 16, rwidth = 4, rmask = 0xF00, rl = 8, rr = 4, gwidth = 4, gmask = 0xF0, gl = 4, gr = 4, bwidth = 4, bmask = 0xF, bl = 0, br = 4, awidth = 4, amask = 0xF000, al = 12, ar = 4, has_alpha = true },
        new PixelFormatDesc { pf = 6, bits = 16, rwidth = 5, rmask = 0x7C00, rl = 10, rr = 3, gwidth = 5, gmask = 0x3E0, gl = 5, gr = 3, bwidth = 5, bmask = 0x1F, bl = 0, br = 3, awidth = 1, amask = 0x8000, al = 15, ar = 7, has_alpha = true },
        new PixelFormatDesc { pf = 7, bits = 32, rwidth = 8, rmask = 0xFF0000, rl = 16, rr = 0, gwidth = 8, gmask = 0xFF00, gl = 8, gr = 0, bwidth = 8, bmask = 0xFF, bl = 0, br = 0, awidth = 8, amask = 0xFF000000, al = 24, ar = 0, has_alpha = true },
        new PixelFormatDesc { pf = 8, bits = 32, rwidth = 8, rmask = 0xFF0000, rl = 16, rr = 0, gwidth = 8, gmask = 0xFF00, gl = 8, gr = 0, bwidth = 8, bmask = 0xFF, bl = 0, br = 0, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = false },
        new PixelFormatDesc { pf = 9, bits = 0, rwidth = 0, rmask = 0x0, rl = 0, rr = 0, gwidth = 0, gmask = 0x0, gl = 0, gr = 0, bwidth = 0, bmask = 0x0, bl = 0, br = 0, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = false },
        new PixelFormatDesc { pf = 10, bits = 0, rwidth = 0, rmask = 0x0, rl = 0, rr = 0, gwidth = 0, gmask = 0x0, gl = 0, gr = 0, bwidth = 0, bmask = 0x0, bl = 0, br = 0, awidth = 1, amask = 0x0, al = 0, ar = 0, has_alpha = true },
        new PixelFormatDesc { pf = 11, bits = 0, rwidth = 0, rmask = 0x0, rl = 0, rr = 0, gwidth = 0, gmask = 0x0, gl = 0, gr = 0, bwidth = 0, bmask = 0x0, bl = 0, br = 0, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = true },
        new PixelFormatDesc { pf = 12, bits = 0, rwidth = 0, rmask = 0x0, rl = 0, rr = 0, gwidth = 0, gmask = 0x0, gl = 0, gr = 0, bwidth = 0, bmask = 0x0, bl = 0, br = 0, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = true },
        new PixelFormatDesc { pf = 13, bits = 0, rwidth = 0, rmask = 0x0, rl = 0, rr = 0, gwidth = 0, gmask = 0x0, gl = 0, gr = 0, bwidth = 0, bmask = 0x0, bl = 0, br = 0, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = true },
        new PixelFormatDesc { pf = 14, bits = 0, rwidth = 0, rmask = 0x0, rl = 0, rr = 0, gwidth = 0, gmask = 0x0, gl = 0, gr = 0, bwidth = 0, bmask = 0x0, bl = 0, br = 0, awidth = 0, amask = 0x0, al = 0, ar = 0, has_alpha = true },
    };
    internal const uint FORMAT_COUNT = 15;
    internal const uint UNCOMPRESSED_COUNT = 9;
}
