using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials;

internal static class MaterialVertexFormat
{
    public static int SizeOfTextureCoordinates(VertexFormat format)
    {
        int size = 0;
        int count = format.TextureSets();
        for (int set = 0; set < count; set++)
        {
            size += (((uint)format >> (16 + 2 * set)) & 3) switch
            {
                0 => 8,
                1 => 12,
                2 => 16,
                _ => 4,
            };
        }
        return size;
    }

    public static int SizeOf(VertexFormat format)
    {
        int size = 0;
        if ((format & VertexFormat.XyzB4) == VertexFormat.XyzB4)
        {
            size = 28;
        }
        else if ((format & VertexFormat.XyzRhw) == VertexFormat.XyzRhw)
        {
            size = 16;
        }
        else if ((format & VertexFormat.Xyz) == VertexFormat.Xyz)
        {
            size = 12;
        }
        if ((format & VertexFormat.Normal) != 0)
        {
            size += 12;
        }
        if ((format & VertexFormat.Diffuse) != 0)
        {
            size += 4;
        }
        if ((format & VertexFormat.Specular) != 0)
        {
            size += 4;
        }
        return size + SizeOfTextureCoordinates(format);
    }

    public static int ColorOffset(VertexFormat format) => SizeOf(format & (VertexFormat.PositionMask | VertexFormat.Normal));

    public static int TextureCoordinateOffset(VertexFormat format) =>
        SizeOf(format & (VertexFormat.PositionMask | VertexFormat.Normal | VertexFormat.Diffuse | VertexFormat.Specular));
}
