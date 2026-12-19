using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class StarLensGlowEntry
{
    public float X;
    public float Y;

    public float U;
    public float V;

    public float Visibility = 1.0f;

    internal static readonly float s_glowAlpha = 0.5f;

    public void Update(float hidden, float rise, float fall, float scale)
    {
        float target = (1.0f - hidden) * scale;
        if (target > Visibility)
        {
            Visibility += rise;
            if (Visibility > target)
            {
                Visibility = target;
            }
        }
        else if (target < Visibility)
        {
            Visibility -= fall;
            if (Visibility < target)
            {
                Visibility = target;
            }
        }
        if (Visibility < 0.0f)
        {
            Visibility = 0.0f;
        }
        if (Visibility > 1.0f)
        {
            Visibility = 1.0f;
        }
    }

    public void Draw(in Vector position, float size, in Vector color, float alpha)
    {
        OpenGl.Color4f(color.X, color.Y, color.Z, s_glowAlpha * Visibility * alpha);
        OpenGl.TexCoord2f(U, V);
        OpenGl.Vertex3f(size * X + position.X, size * Y + position.Y, 0.0f);
    }
}
