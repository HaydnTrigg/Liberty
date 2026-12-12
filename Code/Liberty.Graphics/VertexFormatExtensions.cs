namespace Liberty.Graphics;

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
