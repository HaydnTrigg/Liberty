
namespace Liberty.Client;

public partial class PixelFormatDesc
{
    public uint pf;
    public uint bits;
    public uint rwidth;
    public uint rmask;
    public uint rl;
    public uint rr;
    public uint gwidth;
    public uint gmask;
    public uint gl;
    public uint gr;
    public uint bwidth;
    public uint bmask;
    public uint bl;
    public uint br;
    public uint awidth;
    public uint amask;
    public uint al;
    public uint ar;
    public bool has_alpha;
}

public partial class PixelFormatID
{
    public PixelFormatID()
    {
        pf = global::Liberty.Graphics.PixelFormat.Unknown;
    }

    public PixelFormatID(uint bits, uint rbits, uint gbits, uint bbits, uint abits)
    {
        init(bits, rbits, gbits, bbits, abits);
    }

    public uint get_bits()
    {
        return pf_to_pixel_format(pf).bits;
    }

    public bool has_alpha()
    {
        return pf_to_pixel_format(pf).has_alpha;
    }

    public bool is_compressed()
    {
        return pf >= global::Liberty.Graphics.PixelFormat.Dxt1 && pf <= global::Liberty.Graphics.PixelFormat.Dxt5;
    }

    public global::Liberty.Graphics.PixelFormat pf;
}
