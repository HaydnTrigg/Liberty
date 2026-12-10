
namespace Liberty.Client;

public partial struct GLTextureClamp : global::System.IDisposable
{
    public void Dispose() => Destruct();
}

public static partial class Globals
{
    public const uint GL_PROJECTION = 0x1701;
    public const uint GL_POINTS = 1;
    public const uint GL_LINES = 2;
    public const uint GL_LINE_STRIP = 3;
    public const uint GL_TRIANGLES = 4;
    public const uint GL_TRIANGLE_STRIP = 5;
    public const uint GL_TRIANGLE_FAN = 6;
    public const uint GL_LINE_LOOP = 7;
    public const uint GL_QUADS = 8;
    public const uint GL_POLYGON = 9;
    public const uint GL_ONE = 2;
    public const uint GL_SRC_ALPHA = 5;
    public const uint GL_ONE_MINUS_SRC_ALPHA = 6;
    public const uint GL_CULL_FACE = 0x0B44;
    public const uint GL_LIGHTING = 0x0B50;
    public const uint GL_FOG = 0x0B60;
    public const uint GL_DEPTH_TEST = 0x0B71;
    public const uint GL_VIEWPORT = 0x0BA2;
    public const uint GL_BLEND = 0x0BE2;
    public const uint GL_TEXTURE_2D = 0x0DE1;
    public const uint GL_DEPTH_BUFFER_BIT = 0x0100;
    public const uint GL_COLOR_BUFFER_BIT = 0x4000;

    public static void glVertex3fv(in Vector v)
    {
        glVertex3f(v.X, v.Y, v.Z);
    }
}
