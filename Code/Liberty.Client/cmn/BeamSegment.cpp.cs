
namespace Liberty.Client;
using static Liberty.Client.BeamSegment_cpp;

public static partial class Globals
{
    internal static Vector[] DrawWireSphere_points = new Vector[1024];

    public static void DrawWireSphere(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Transform transform, float radius, int segments, int rings)
    {
        SpherePoints(DrawWireSphere_points, radius, segments, rings);
        glWorldTransform(camera, transform);
        DrawSphereLines(DrawWireSphere_points, segments, rings);
    }

    public static void Beam_Draw(BeamSegment? beam)
    {
        if (beam.bulb)
        {
            Beam_DrawBulb(beam);
            return;
        }

        Vector dir = beam.end - beam.start;
        float length = dir.Magnitude();
        int count = DoubleToInt(global::System.Math.Floor(length / beam.segment) + 1.0);
        float step = length / count;
        Vector delta = dir;
        delta.Resize(step);
        glColor3f(beam.color.X, beam.color.Y, beam.color.Z);
        float width = beam.width * beam.segment;

        if (beam.texture != 0)
        {
            uint texture = BeginTexturedPieces(beam.texture);
            Vector prev = beam.start;
            for (int i = 1; i <= count; i++)
            {
                Vector next = (i == count) ? beam.end : beam.start + delta * i + RandomVector(width);
                DrawPiece(texture, prev, next, beam.eye, 0.5f, 1.25f, 1.25f * beam.thickness);
                prev = next;
            }
        }
        else
        {
            glDisable(GL_TEXTURE_2D);
            glDisable(GL_BLEND);
            glBegin(GL_LINE_STRIP);
            glVertex3fv(beam.start);
            for (int i = 1; i < count; i++)
            {
                glVertex3fv(beam.start + delta * i + RandomVector(width));
            }
            glVertex3fv(beam.end);
            glEnd();
        }
    }
}

internal static partial class BeamSegment_cpp
{
    internal static void SpherePoints(global::System.Span<Vector> points, float radius, int segments, int rings)
    {
        global::System.Span<float> cosines = stackalloc float[256];
        global::System.Span<float> sines = stackalloc float[256];

        float ring_step = MathConstants.Pi / (rings - 1);
        float segment_step = (float)((2.0 * MathConstants.Pi) / segments);

        float angle = 0.0f;
        for (int i = 0; i < segments; i++)
        {
            cosines[i] = global::System.MathF.Cos(angle);
            sines[i] = global::System.MathF.Sin(angle);
            angle += segment_step;
        }

        int p = 0;
        float latitude = 0.0f;
        for (int j = 0; j < rings; j++)
        {
            float y = global::System.MathF.Cos(latitude) * radius;
            float r = global::System.MathF.Sin(latitude) * radius;
            for (int i = 0; i < segments; i++)
            {
                points[p].X = r * cosines[i];
                points[p].Y = y;
                points[p].Z = r * sines[i];
                p++;
            }
            latitude += ring_step;
        }
    }

    internal static void DrawSphereLines(global::System.ReadOnlySpan<Vector> points, int segments, int rings)
    {
        glDisable(GL_TEXTURE_2D);

        int p = segments;
        for (int j = 1; j < rings - 1; j++)
        {
            glBegin(GL_LINE_LOOP);
            for (int i = 0; i < segments; i++)
            {
                glVertex3fv(points[p]);
                p++;
            }
            glEnd();
        }

        for (int i = 0; i < segments; i++)
        {
            p = i;
            glBegin(GL_LINE_STRIP);
            for (int j = 0; j < rings; j++)
            {
                glVertex3fv(points[p]);
                p += segments;
            }
            glEnd();
        }
    }

    internal static uint BeginTexturedPieces(uint texture)
    {
        global::Liberty.Graphics.Textures.TextureFrame frame;
        ClientDALib.TextureLib!.GetFrame(texture, 0, out frame);
        glEnable(GL_BLEND);
        glBlendFunc(GL_ONE, GL_ONE);
        return frame.Texture;
    }

    internal static void DrawPiece(uint texture, in Vector prev, in Vector next, in Vector eye, float side_scale, float length, float width)
    {
        Vector side = Vector.Cross(next - prev, eye - prev);
        Vector mid = prev + (next - prev) * 0.5f;
        side.Resize((mid - prev).Magnitude() * side_scale);
        Vector along = (prev - mid) * length;
        Vector across = side * width;

        glBindTexture(texture);
        glBegin(GL_QUADS);
        glTexCoord2f(0.0f, 0.0f);
        glVertex3fv(mid + along);
        glTexCoord2f(1.0f, 0.0f);
        glVertex3fv(mid + across);
        glTexCoord2f(1.0f, 1.0f);
        glVertex3fv(mid - along);
        glTexCoord2f(0.0f, 1.0f);
        glVertex3fv(mid - across);
        glEnd();
    }

    internal static float ClampCosine(float c)
    {
        if (c < -1.0f)
        {
            return -1.0f;
        }
        if (c > 1.0f)
        {
            return 1.0f;
        }
        return c;
    }

    internal static void Beam_DrawBulb(BeamSegment? beam)
    {
        Vector a = beam.start - beam.center;
        Vector b = beam.end - beam.center;

        float radius = a.Magnitude();
        if (radius < 0.001 || b.Magnitude() < 0.001)
        {
            return;
        }

        float width = beam.width * beam.segment;
        b.Resize(radius);

        float r2 = radius * radius;
        float angle = global::System.MathF.Acos(ClampCosine(Vector.Dot(a, b) / r2));
        float piece = global::System.MathF.Acos(ClampCosine(1.0f - beam.segment * beam.segment / (2.0f * r2)));
        int count = DoubleToInt(global::System.Math.Floor(angle / piece) + 1.0);
        float step = angle / count;

        Vector axis = Vector.Cross(a, b);

        global::System.Func<int, Vector> point = (int i) =>
        {
            return beam.center + new Matrix3(new Quaternion(axis, i * step)) * a + RandomVector(width);
        };

        if (beam.texture != 0)
        {
            uint texture = BeginTexturedPieces(beam.texture);
            Vector prev = beam.start;
            for (int i = 1; i <= count; i++)
            {
                Vector next = (i == count) ? beam.center + b : point(i);
                DrawPiece(texture, prev, next, beam.eye, 1.0f, 1.2f, 1.2f);
                prev = next;
            }
        }
        else
        {
            glDisable(GL_TEXTURE_2D);
            glDisable(GL_BLEND);
            glColor3f(beam.color.X, beam.color.Y, beam.color.Z);
            glBegin(GL_LINE_STRIP);
            glVertex3fv(beam.start);
            for (int i = 1; i < count; i++)
            {
                glVertex3fv(point(i));
            }
            glVertex3fv(beam.center + b);
            glEnd();
        }
    }
}
