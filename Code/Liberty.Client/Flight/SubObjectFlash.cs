using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class SubObjectFlash
{
    public ushort SubObject;
    public float TimeLeft;
    public float Duration;
    public float BaseSize;
    public float CornerSize;
    public float TriangleWidth;
    public float TriangleDepth;
    public Rgba Color = new();

    internal static void FrameVertex(float x, float y)
    {
        OpenGl.Vertex3f(x, y, 0.0f);
    }

    public SubObjectFlash()
    {
        SubObject = SubObjectIds.None;
        TimeLeft = 0;
        Duration = 0.6f;
        BaseSize = 16.0f;
        CornerSize = 2.5f / 11.0f;
        TriangleWidth = 3.0f / 11.0f;
        TriangleDepth = 4.0f / 11.0f;
        Color = new Rgba(255, 0, 0, 255);
    }

    public Rgba GetColor(float factor)
    {
        return Rgba.Scale(Color, factor);
    }

    public void Update(float seconds, ushort subObject)
    {
        if (subObject != SubObject)
        {
            SubObject = subObject;
            TimeLeft = Duration;
            if (subObject != SubObjectIds.None)
            {
                InterfaceSound.PlayOrRestart(InterfaceSoundId.Subtarget);
            }
        }
        if (TimeLeft > 0)
        {
            TimeLeft -= seconds;
            if (TimeLeft < 0)
            {
                TimeLeft = 0;
            }
        }
    }

    public void DrawRing(in Vector position, float size)
    {
        float cornerSide = size * CornerSize * 2.0f;
        float triangleHalfBase = size * TriangleWidth;
        float triangleDepth = size * TriangleDepth * 2.0f;
        float left = position.X - size;
        float right = position.X + size;
        float bottom = position.Y - size;
        float top = position.Y + size;

        OpenGl.Begin(PrimitiveMode.Lines);

        FrameVertex(left, bottom);
        FrameVertex(left + cornerSide, bottom);
        FrameVertex(left + cornerSide, bottom);
        FrameVertex(left + cornerSide, bottom + cornerSide);
        FrameVertex(left + cornerSide, bottom + cornerSide);
        FrameVertex(left, bottom + cornerSide);
        FrameVertex(left, bottom + cornerSide);
        FrameVertex(left, bottom);

        FrameVertex(position.X, bottom + triangleDepth);
        FrameVertex(position.X - triangleHalfBase, bottom);
        FrameVertex(position.X - triangleHalfBase, bottom);
        FrameVertex(position.X + triangleHalfBase, bottom);
        FrameVertex(position.X + triangleHalfBase, bottom);
        FrameVertex(position.X, bottom + triangleDepth);

        FrameVertex(right, bottom);
        FrameVertex(right - cornerSide, bottom);
        FrameVertex(right - cornerSide, bottom);
        FrameVertex(right - cornerSide, bottom + cornerSide);
        FrameVertex(right - cornerSide, bottom + cornerSide);
        FrameVertex(right, bottom + cornerSide);
        FrameVertex(right, bottom + cornerSide);
        FrameVertex(right, bottom);

        FrameVertex(right - triangleDepth, position.Y);
        FrameVertex(right, position.Y - triangleHalfBase);
        FrameVertex(right, position.Y - triangleHalfBase);
        FrameVertex(right, position.Y + triangleHalfBase);
        FrameVertex(right, position.Y + triangleHalfBase);
        FrameVertex(right - triangleDepth, position.Y);

        FrameVertex(right, top);
        FrameVertex(right - cornerSide, top);
        FrameVertex(right - cornerSide, top);
        FrameVertex(right - cornerSide, top - cornerSide);
        FrameVertex(right - cornerSide, top - cornerSide);
        FrameVertex(right, top - cornerSide);
        FrameVertex(right, top - cornerSide);
        FrameVertex(right, top);

        FrameVertex(position.X, top - triangleDepth);
        FrameVertex(position.X + triangleHalfBase, top);
        FrameVertex(position.X + triangleHalfBase, top);
        FrameVertex(position.X - triangleHalfBase, top);
        FrameVertex(position.X - triangleHalfBase, top);
        FrameVertex(position.X, top - triangleDepth);

        FrameVertex(left, top);
        FrameVertex(left + cornerSide, top);
        FrameVertex(left + cornerSide, top);
        FrameVertex(left + cornerSide, top - cornerSide);
        FrameVertex(left + cornerSide, top - cornerSide);
        FrameVertex(left, top - cornerSide);
        FrameVertex(left, top - cornerSide);
        FrameVertex(left, top);

        FrameVertex(left + triangleDepth, position.Y);
        FrameVertex(left, position.Y + triangleHalfBase);
        FrameVertex(left, position.Y + triangleHalfBase);
        FrameVertex(left, position.Y - triangleHalfBase);
        FrameVertex(left, position.Y - triangleHalfBase);
        FrameVertex(left + triangleDepth, position.Y);

        OpenGl.End();
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ref Vector position)
    {
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.OrthoCamera(camera);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.InverseSourceColor);

        position.X = (float)DoubleToInt(position.X + 0.5);
        position.Y = (float)DoubleToInt(position.Y + 0.5);
        float size = (float)global::System.Math.Pow(2.0, 7.0f / Duration * TimeLeft) * BaseSize;
        if (TimeLeft > 0.0f)
        {
            Rgba dimColor = GetColor(0.25f);
            OpenGl.Color3ubv(stackalloc byte[] { dimColor.R, dimColor.G, dimColor.B });
            DrawRing(position, (float)(size * 1.4));
            dimColor = GetColor(0.5f);
            OpenGl.Color3ubv(stackalloc byte[] { dimColor.R, dimColor.G, dimColor.B });
            DrawRing(position, (float)(size * 1.2));
        }
        OpenGl.Color3ubv(stackalloc byte[] { Color.R, Color.G, Color.B });
        DrawRing(position, size);
        OpenGl.SetCamera(camera);
    }
}
