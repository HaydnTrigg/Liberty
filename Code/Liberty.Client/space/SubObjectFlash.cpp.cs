
namespace Liberty.Client;
using static Liberty.Client.SubObjectFlash_cpp;

public partial class SubObjectFlash
{
    public SubObjectFlash()
    {
        subObj = SUBOBJ_ID_NONE;
        time = 0;
        duration = 0.6f;
        baseSize = 16.0f;
        unknown10 = 32.0f;
        cornerSize = 2.5f / 11.0f;
        triangleWidth = 3.0f / 11.0f;
        triangleDepth = 4.0f / 11.0f;
        color = new RGBA(255, 0, 0, 255);
    }

    public RGBA get_color(float factor)
    {
        return ScaleColor(color, factor);
    }

    public void update(float dt, ushort id)
    {
        if (id != subObj)
        {
            subObj = id;
            time = duration;
            if (id != SUBOBJ_ID_NONE)
            {
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SUBTARGET);
            }
        }
        if (time > 0)
        {
            time -= dt;
            if (time < 0)
            {
                time = 0;
            }
        }
    }

    public void draw_ring(in Vector position, float size)
    {
        float corner = size * cornerSize * 2.0f;
        float half = size * triangleWidth;
        float depth = size * triangleDepth * 2.0f;
        float left = position.X - size;
        float right = position.X + size;
        float bottom = position.Y - size;
        float top = position.Y + size;

        glBegin(GL_LINES);

        FrameVertex(left, bottom);
        FrameVertex(left + corner, bottom);
        FrameVertex(left + corner, bottom);
        FrameVertex(left + corner, bottom + corner);
        FrameVertex(left + corner, bottom + corner);
        FrameVertex(left, bottom + corner);
        FrameVertex(left, bottom + corner);
        FrameVertex(left, bottom);

        FrameVertex(position.X, bottom + depth);
        FrameVertex(position.X - half, bottom);
        FrameVertex(position.X - half, bottom);
        FrameVertex(position.X + half, bottom);
        FrameVertex(position.X + half, bottom);
        FrameVertex(position.X, bottom + depth);

        FrameVertex(right, bottom);
        FrameVertex(right - corner, bottom);
        FrameVertex(right - corner, bottom);
        FrameVertex(right - corner, bottom + corner);
        FrameVertex(right - corner, bottom + corner);
        FrameVertex(right, bottom + corner);
        FrameVertex(right, bottom + corner);
        FrameVertex(right, bottom);

        FrameVertex(right - depth, position.Y);
        FrameVertex(right, position.Y - half);
        FrameVertex(right, position.Y - half);
        FrameVertex(right, position.Y + half);
        FrameVertex(right, position.Y + half);
        FrameVertex(right - depth, position.Y);

        FrameVertex(right, top);
        FrameVertex(right - corner, top);
        FrameVertex(right - corner, top);
        FrameVertex(right - corner, top - corner);
        FrameVertex(right - corner, top - corner);
        FrameVertex(right, top - corner);
        FrameVertex(right, top - corner);
        FrameVertex(right, top);

        FrameVertex(position.X, top - depth);
        FrameVertex(position.X + half, top);
        FrameVertex(position.X + half, top);
        FrameVertex(position.X - half, top);
        FrameVertex(position.X - half, top);
        FrameVertex(position.X, top - depth);

        FrameVertex(left, top);
        FrameVertex(left + corner, top);
        FrameVertex(left + corner, top);
        FrameVertex(left + corner, top - corner);
        FrameVertex(left + corner, top - corner);
        FrameVertex(left, top - corner);
        FrameVertex(left, top - corner);
        FrameVertex(left, top);

        FrameVertex(left + depth, position.Y);
        FrameVertex(left, position.Y + half);
        FrameVertex(left, position.Y + half);
        FrameVertex(left, position.Y - half);
        FrameVertex(left, position.Y - half);
        FrameVertex(left + depth, position.Y);

        glEnd();
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ref Vector position)
    {
        glDisable(GL_TEXTURE_2D);
        glDisable(GL_DEPTH_TEST);
        glOrthoCamera(camera);
        glEnable(GL_BLEND);
        glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendOne, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);

        position.X = (float)DoubleToInt(position.X + 0.5);
        position.Y = (float)DoubleToInt(position.Y + 0.5);
        float size = (float)global::System.Math.Pow(2.0, 7.0f / duration * time) * baseSize;
        if (time > 0.0f)
        {
            RGBA dim = get_color(0.25f);
            glColor3ubv(stackalloc byte[] { dim.r, dim.g, dim.b });
            draw_ring(position, (float)(size * 1.4));
            dim = get_color(0.5f);
            glColor3ubv(stackalloc byte[] { dim.r, dim.g, dim.b });
            draw_ring(position, (float)(size * 1.2));
        }
        glColor3ubv(stackalloc byte[] { color.r, color.g, color.b });
        draw_ring(position, size);
        glCamera(camera);
    }
}

internal static partial class SubObjectFlash_cpp
{
    internal static void FrameVertex(float x, float y)
    {
        glVertex3f(x, y, 0.0f);
    }
}
