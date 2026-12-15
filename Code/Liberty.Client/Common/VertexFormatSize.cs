namespace Liberty.Client.Common;

public static class VertexFormatSize
{
    public static uint Position(global::Liberty.Platform.VertexFormat format)
    {
        if ((format & global::Liberty.Platform.VertexFormat.XyzB4) == global::Liberty.Platform.VertexFormat.XyzB4)
        {
            return 28;
        }
        if ((format & global::Liberty.Platform.VertexFormat.XyzRhw) == global::Liberty.Platform.VertexFormat.XyzRhw)
        {
            return 16;
        }
        if ((format & global::Liberty.Platform.VertexFormat.Xyz) == global::Liberty.Platform.VertexFormat.Xyz)
        {
            return 12;
        }
        return 0;
    }

    public static uint Normal(global::Liberty.Platform.VertexFormat format)
    {
        return (format & global::Liberty.Platform.VertexFormat.Normal) != 0 ? 12u : 0u;
    }

    public static uint Colors(global::Liberty.Platform.VertexFormat format)
    {
        uint result = 0;
        if ((format & global::Liberty.Platform.VertexFormat.Diffuse) != 0)
        {
            result += 4;
        }
        if ((format & global::Liberty.Platform.VertexFormat.Specular) != 0)
        {
            result += 4;
        }
        return result;
    }

    public static uint TextureCoordinates(global::Liberty.Platform.VertexFormat format)
    {
        uint result = 0;
        int count = global::Liberty.Platform.VertexFormatExtensions.TextureSets(format);

        for (int setIndex = 0; setIndex < count; setIndex++)
        {
            switch (((uint)format >> (16 + setIndex * 2)) & 3)
            {
                case 3:
                    result += 4;
                    break;
                case 0:
                    result += 8;
                    break;
                case 1:
                    result += 12;
                    break;
                case 2:
                    result += 16;
                    break;
            }
        }

        return result;
    }

    public static uint Of(global::Liberty.Platform.VertexFormat format)
    {
        return Position(format) + Normal(format) + Colors(format) + TextureCoordinates(format);
    }
}
