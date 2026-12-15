namespace Liberty.Client.Common;

public class BeamSegment
{
    public bool Bulb;

    public uint Texture;
    public Vector Start;
    public Vector End;

    public Vector Center;

    public Vector Eye;

    public Vector Color;
    public float PieceLength;

    public float Wander;

    public float Thickness;

    public static void Draw(BeamSegment beam)
    {
        if (beam.Bulb)
        {
            DrawBulb(beam);
            return;
        }

        Vector direction = beam.End - beam.Start;
        float length = direction.Magnitude();
        int count = DoubleToInt(global::System.Math.Floor(length / beam.PieceLength) + 1.0);
        float step = length / count;
        Vector delta = direction;
        delta.Resize(step);
        OpenGl.Color3f(beam.Color.X, beam.Color.Y, beam.Color.Z);
        float width = beam.Wander * beam.PieceLength;

        if (beam.Texture != 0)
        {
            uint texture = BeginTexturedPieces(beam.Texture);
            Vector previous = beam.Start;
            for (int piece = 1; piece <= count; piece++)
            {
                Vector next = (piece == count) ? beam.End : beam.Start + delta * piece + RandomPoints.VectorOfLength(width);
                DrawPiece(texture, previous, next, beam.Eye, 0.5f, 1.25f, 1.25f * beam.Thickness);
                previous = next;
            }
        }
        else
        {
            OpenGl.Disable(GlCapability.Texture2D);
            OpenGl.Disable(GlCapability.Blend);
            OpenGl.Begin(PrimitiveMode.LineStrip);
            OpenGl.Vertex3fv(beam.Start);
            for (int piece = 1; piece < count; piece++)
            {
                OpenGl.Vertex3fv(beam.Start + delta * piece + RandomPoints.VectorOfLength(width));
            }
            OpenGl.Vertex3fv(beam.End);
            OpenGl.End();
        }
    }

    internal static void DrawBulb(BeamSegment beam)
    {
        Vector startOffset = beam.Start - beam.Center;
        Vector endOffset = beam.End - beam.Center;

        float radius = startOffset.Magnitude();
        if (radius < 0.001 || endOffset.Magnitude() < 0.001)
        {
            return;
        }

        float width = beam.Wander * beam.PieceLength;
        endOffset.Resize(radius);

        float radiusSquared = radius * radius;
        float angle = global::System.MathF.Acos(ClampCosine(Vector.Dot(startOffset, endOffset) / radiusSquared));
        float pieceAngle = global::System.MathF.Acos(ClampCosine(1.0f - beam.PieceLength * beam.PieceLength / (2.0f * radiusSquared)));
        int count = DoubleToInt(global::System.Math.Floor(angle / pieceAngle) + 1.0);
        float step = angle / count;

        Vector axis = Vector.Cross(startOffset, endOffset);

        global::System.Func<int, Vector> point = (int piece) =>
        {
            return beam.Center + new Matrix3(new Quaternion(axis, piece * step)) * startOffset + RandomPoints.VectorOfLength(width);
        };

        if (beam.Texture != 0)
        {
            uint texture = BeginTexturedPieces(beam.Texture);
            Vector previous = beam.Start;
            for (int piece = 1; piece <= count; piece++)
            {
                Vector next = (piece == count) ? beam.Center + endOffset : point(piece);
                DrawPiece(texture, previous, next, beam.Eye, 1.0f, 1.2f, 1.2f);
                previous = next;
            }
        }
        else
        {
            OpenGl.Disable(GlCapability.Texture2D);
            OpenGl.Disable(GlCapability.Blend);
            OpenGl.Color3f(beam.Color.X, beam.Color.Y, beam.Color.Z);
            OpenGl.Begin(PrimitiveMode.LineStrip);
            OpenGl.Vertex3fv(beam.Start);
            for (int piece = 1; piece < count; piece++)
            {
                OpenGl.Vertex3fv(point(piece));
            }
            OpenGl.Vertex3fv(beam.Center + endOffset);
            OpenGl.End();
        }
    }

    internal static float ClampCosine(float cosine)
    {
        if (cosine < -1.0f)
        {
            return -1.0f;
        }
        if (cosine > 1.0f)
        {
            return 1.0f;
        }
        return cosine;
    }

    internal static uint BeginTexturedPieces(uint texture)
    {
        global::Liberty.Graphics.Textures.TextureFrame frame;
        RenderHost.Textures.GetFrame(texture, 0, out frame);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.One);
        return frame.Texture;
    }

    internal static void DrawPiece(uint texture, in Vector previous, in Vector next, in Vector eye, float sideScale, float alongScale, float acrossScale)
    {
        Vector side = Vector.Cross(next - previous, eye - previous);
        Vector middle = previous + (next - previous) * 0.5f;
        side.Resize((middle - previous).Magnitude() * sideScale);
        Vector along = (previous - middle) * alongScale;
        Vector across = side * acrossScale;

        OpenGl.BindTexture(texture);
        OpenGl.Begin(PrimitiveMode.Quads);
        OpenGl.TexCoord2f(0.0f, 0.0f);
        OpenGl.Vertex3fv(middle + along);
        OpenGl.TexCoord2f(1.0f, 0.0f);
        OpenGl.Vertex3fv(middle + across);
        OpenGl.TexCoord2f(1.0f, 1.0f);
        OpenGl.Vertex3fv(middle - along);
        OpenGl.TexCoord2f(0.0f, 1.0f);
        OpenGl.Vertex3fv(middle - across);
        OpenGl.End();
    }
}
