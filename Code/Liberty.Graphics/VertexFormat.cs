namespace Liberty.Graphics;

public static class VertexFormat
{
    public const uint PositionMask = 0x400E;
    public const uint Xyz = 0x002;
    public const uint XyzRhw = 0x004;
    public const uint XyzB1 = 0x006;
    public const uint XyzB2 = 0x008;
    public const uint XyzB3 = 0x00A;
    public const uint XyzB4 = 0x00C;
    public const uint XyzB5 = 0x00E;
    public const uint Normal = 0x010;
    public const uint PointSize = 0x020;
    public const uint Diffuse = 0x040;
    public const uint Specular = 0x080;
    public const uint TextureCountMask = 0xF00;
    public const int TextureCountShift = 8;
    public const uint LastBetaUByte4 = 0x1000;

    public static int BlendValues(uint format) => (format & 0xE) switch
    {
        XyzB1 => 1,
        XyzB2 => 2,
        XyzB3 => 3,
        XyzB4 => 4,
        XyzB5 => 5,
        _ => 0,
    };

    public static int PositionSize(uint format) => (format & 0xE) switch
    {
        0 => 0,
        Xyz => 12,
        XyzRhw => 16,
        _ => 12 + BlendValues(format) * 4,
    };

    public static int TextureSets(uint format) => (int)((format & TextureCountMask) >> TextureCountShift);

    public static int TextureSetSize(uint format, int set) => ((format >> (set * 2 + 16)) & 3) switch
    {
        0 => 2,
        1 => 3,
        2 => 4,
        _ => 1,
    };

    public static int Size(uint format)
    {
        int size = PositionSize(format);
        if ((format & Normal) != 0)
        {
            size += 12;
        }
        if ((format & PointSize) != 0)
        {
            size += 4;
        }
        if ((format & Diffuse) != 0)
        {
            size += 4;
        }
        if ((format & Specular) != 0)
        {
            size += 4;
        }
        for (int set = 0; set < TextureSets(format); set++)
        {
            size += TextureSetSize(format, set) * 4;
        }
        return size;
    }
}
