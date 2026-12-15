namespace Liberty.Client.Common;

public static class WireSphere
{
    public static void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Transform transform, float radius, int segments, int rings)
    {
        ComputePoints(s_points, radius, segments, rings);
        OpenGl.WorldTransform(camera, transform);
        DrawLines(s_points, segments, rings);
    }

    internal static Vector[] s_points = new Vector[MaxPoints];

    internal static void ComputePoints(global::System.Span<Vector> points, float radius, int segments, int rings)
    {
        global::System.Span<float> cosines = stackalloc float[MaxSegments];
        global::System.Span<float> sines = stackalloc float[MaxSegments];

        float ringStep = MathConstants.Pi / (rings - 1);
        float segmentStep = (float)((2.0 * MathConstants.Pi) / segments);

        float angle = 0.0f;
        for (int segment = 0; segment < segments; segment++)
        {
            cosines[segment] = global::System.MathF.Cos(angle);
            sines[segment] = global::System.MathF.Sin(angle);
            angle += segmentStep;
        }

        int pointIndex = 0;
        float latitude = 0.0f;
        for (int ring = 0; ring < rings; ring++)
        {
            float y = global::System.MathF.Cos(latitude) * radius;
            float ringRadius = global::System.MathF.Sin(latitude) * radius;
            for (int segment = 0; segment < segments; segment++)
            {
                points[pointIndex].X = ringRadius * cosines[segment];
                points[pointIndex].Y = y;
                points[pointIndex].Z = ringRadius * sines[segment];
                pointIndex++;
            }
            latitude += ringStep;
        }
    }

    internal static void DrawLines(global::System.ReadOnlySpan<Vector> points, int segments, int rings)
    {
        OpenGl.Disable(GlCapability.Texture2D);

        int pointIndex = segments;
        for (int ring = 1; ring < rings - 1; ring++)
        {
            OpenGl.Begin(PrimitiveMode.LineLoop);
            for (int segment = 0; segment < segments; segment++)
            {
                OpenGl.Vertex3fv(points[pointIndex]);
                pointIndex++;
            }
            OpenGl.End();
        }

        for (int segment = 0; segment < segments; segment++)
        {
            pointIndex = segment;
            OpenGl.Begin(PrimitiveMode.LineStrip);
            for (int ring = 0; ring < rings; ring++)
            {
                OpenGl.Vertex3fv(points[pointIndex]);
                pointIndex += segments;
            }
            OpenGl.End();
        }
    }

    private const int MaxPoints = 1024;

    private const int MaxSegments = 256;
}
