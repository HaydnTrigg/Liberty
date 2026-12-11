
namespace Liberty.Client;

public static partial class Globals
{
    public static uint fvf_sizeof_position(global::Liberty.Graphics.VertexFormat fvf)
    {
        if ((fvf & global::Liberty.Graphics.VertexFormat.XyzB4) == global::Liberty.Graphics.VertexFormat.XyzB4)
        {
            return 28;
        }
        if ((fvf & global::Liberty.Graphics.VertexFormat.XyzRhw) == global::Liberty.Graphics.VertexFormat.XyzRhw)
        {
            return 16;
        }
        if ((fvf & global::Liberty.Graphics.VertexFormat.Xyz) == global::Liberty.Graphics.VertexFormat.Xyz)
        {
            return 12;
        }
        return 0;
    }

    public static uint fvf_sizeof_normal(global::Liberty.Graphics.VertexFormat fvf)
    {
        return (fvf & global::Liberty.Graphics.VertexFormat.Normal) != 0 ? 12u : 0u;
    }

    public static uint fvf_sizeof_color(global::Liberty.Graphics.VertexFormat fvf)
    {
        uint result = 0;
        if ((fvf & global::Liberty.Graphics.VertexFormat.Diffuse) != 0)
        {
            result += 4;
        }
        if ((fvf & global::Liberty.Graphics.VertexFormat.Specular) != 0)
        {
            result += 4;
        }
        return result;
    }

    public static uint fvf_sizeof_texcoords(global::Liberty.Graphics.VertexFormat fvf)
    {
        uint result = 0;
        int count = global::Liberty.Graphics.VertexFormatExtensions.TextureSets(fvf);

        for (int i = 0; i < count; i++)
        {
            switch (((uint)fvf >> (16 + i * 2)) & 3)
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

    public static uint fvf_sizeof(global::Liberty.Graphics.VertexFormat fvf)
    {
        return fvf_sizeof_position(fvf) + fvf_sizeof_normal(fvf) + fvf_sizeof_color(fvf) + fvf_sizeof_texcoords(fvf);
    }
}
