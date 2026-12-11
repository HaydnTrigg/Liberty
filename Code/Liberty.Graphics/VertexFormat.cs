namespace Liberty.Graphics;

[System.Flags]
public enum VertexFormat : uint
{
    None = 0,
    Xyz = 0x002,
    XyzRhw = 0x004,
    XyzB1 = 0x006,
    XyzB2 = 0x008,
    XyzB3 = 0x00A,
    XyzB4 = 0x00C,
    XyzB5 = 0x00E,
    PositionKindMask = 0x00E,
    PositionMask = 0x400E,
    Normal = 0x010,
    PointSize = 0x020,
    Diffuse = 0x040,
    Specular = 0x080,
    Texture1 = 0x100,
    Texture2 = 0x200,
    TextureCountMask = 0xF00,
}

public static class VertexFormatExtensions
{
    private const int TextureCountShift = 8;

    public static int BlendValues(this VertexFormat format) => (format & VertexFormat.PositionKindMask) switch
    {
        VertexFormat.XyzB1 => 1,
        VertexFormat.XyzB2 => 2,
        VertexFormat.XyzB3 => 3,
        VertexFormat.XyzB4 => 4,
        VertexFormat.XyzB5 => 5,
        _ => 0,
    };

    public static int PositionSize(this VertexFormat format) => (format & VertexFormat.PositionKindMask) switch
    {
        VertexFormat.None => 0,
        VertexFormat.Xyz => 12,
        VertexFormat.XyzRhw => 16,
        _ => 12 + format.BlendValues() * 4,
    };

    public static int TextureSets(this VertexFormat format) => (int)((uint)(format & VertexFormat.TextureCountMask) >> TextureCountShift);

    public static int TextureSetSize(this VertexFormat format, int set) => (((uint)format >> (set * 2 + 16)) & 3) switch
    {
        0 => 2,
        1 => 3,
        2 => 4,
        _ => 1,
    };

    public static int Size(this VertexFormat format)
    {
        int size = format.PositionSize();
        if ((format & VertexFormat.Normal) != 0)
        {
            size += 12;
        }
        if ((format & VertexFormat.PointSize) != 0)
        {
            size += 4;
        }
        if ((format & VertexFormat.Diffuse) != 0)
        {
            size += 4;
        }
        if ((format & VertexFormat.Specular) != 0)
        {
            size += 4;
        }
        for (int set = 0; set < format.TextureSets(); set++)
        {
            size += format.TextureSetSize(set) * 4;
        }
        return size;
    }
}
