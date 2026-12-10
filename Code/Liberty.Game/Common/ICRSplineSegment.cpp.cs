using static Liberty.Game.Common.ICRSplineSegment_cpp;

namespace Liberty.Game.Common;

public partial class ICRSplineSegment
{
    public ICRSplineSegment()
    {
        steps = 20;
    }

    public Vector calculate_spline_vector(float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * ((-points[0] + 3.0f * points[1] - 3.0f * points[2] + points[3]) * t3
            + (2.0f * points[0] - 5.0f * points[1] + 4.0f * points[2] - points[3]) * t2
            + (-points[0] + points[2]) * t
            + 2.0f * points[1]);
    }

    public Vector calculate_spline_tangent(float t)
    {
        Vector before = calculate_spline_vector(t - 0.001f);
        Vector after = calculate_spline_vector(t + 0.001f);
        Vector tangent = after - before;
        tangent.Normalize();
        return tangent;
    }

    public void calculate_arclength()
    {
        length = 0.0f;
        Vector last = points[0];
        float step = 1.0f / steps;

        for (uint i = 1; i <= steps; i++)
        {
            Vector point = calculate_spline_vector(i * step);
            length += (point - last).Magnitude() * step;
            last = point;
        }
    }

    public float get_spline_length()
    {
        float result = 0.0f;
        Vector last = points[1];

        for (uint i = 1; i <= steps; i++)
        {
            Vector point = calculate_spline_vector((float)i / steps);
            result += (point - last).Magnitude();
            last = point;
        }
        return result;
    }

    public float get_t_from_point(in Vector point, float t, float step)
    {
        float result = t;
        float best = (calculate_spline_vector(t) - point).MagnitudeSquared();

        while (true)
        {
            float next = result + step;
            float distance = (calculate_spline_vector(next) - point).MagnitudeSquared();
            if (distance > best)
            {
                break;
            }
            result = next;
            best = distance;
        }
        return result;
    }
}

internal static partial class ICRSplineSegment_cpp
{
}
