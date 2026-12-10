using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class CatmullRomSpline
{
    private const uint Samples = 16;
    private const float SampleStep = 1.0f / 16;

    private readonly Vector[] points = [];
    private readonly Quaternion[] orientations = [];
    private readonly float[] lengths = [];
    private readonly float[][] tables = [];
    private readonly uint pointCount;
    private readonly uint first;
    private float length;
    private uint last;
    private bool hasOrientations;
    private bool closed;

    public CatmullRomSpline(IReadOnlyList<Vector> controlPoints)
    {
        uint count = (uint)controlPoints.Count;
        if (count == 0)
        {
            return;
        }

        last = count;
        first = 1;

        count += 3;
        points = new Vector[count];
        lengths = new float[count];
        tables = new float[count][];
        orientations = new Quaternion[count];
        for (int i = 0; i < count; i++)
        {
            tables[i] = [];
        }

        for (uint i = first; i <= last; i++)
        {
            points[i] = controlPoints[(int)i - 1];
        }

        points[0] = Position(points[1], points[1], points[2], points[2], 0.1f);
        points[0] = points[1] - (points[0] - points[1]);

        points[last + 1] = Position(points[last - 1], points[last - 1], points[last], points[last], 0.9f);
        points[last + 1] = points[last] + (points[last] - points[last + 1]);

        pointCount = count;

        CalculateLength();
        Normalize();
    }

    public uint PointCount => last;

    public void SetClosed(bool closed)
    {
        this.closed = closed;
        if (points.Length == 0)
        {
            return;
        }

        if (closed)
        {
            last = pointCount - 2;
            points[last] = points[first];
            points[last + 1] = points[first + 1];
            points[0] = points[last - 1];
        }
        else
        {
            last = pointCount - 3;
            points[0] = points[first];
            points[last + 1] = points[last];
        }

        CalculateLength();
        Normalize();
    }

    public bool SetPointOrientation(uint index, in Quaternion orientation)
    {
        if (!hasOrientations)
        {
            return false;
        }

        uint i = index + 1;
        if (i >= pointCount)
        {
            return false;
        }

        if (closed)
        {
            if (i == last)
            {
                i = first;
            }
            orientations[i] = orientation;
            orientations[last] = orientations[first];
            orientations[last + 1] = orientations[first + 1];
            orientations[0] = orientations[last - 1];
        }
        else
        {
            orientations[i] = orientation;
            orientations[0] = orientations[1];
            orientations[last + 1] = orientations[last];
        }
        return true;
    }

    public void EnableOrientations()
    {
        uint count = PointCount;
        if (count != 0)
        {
            hasOrientations = true;
            for (uint i = 0; i < count; i++)
            {
                SetPointOrientation(i, Quaternion.Identity);
            }
        }
    }

    public void GetTangent(float t, ref Vector tangent) => TangentAt(Math.Max(FindPoint(t) - first, 1u), t, ref tangent);

    public void GetPosition(float t, ref Vector position)
    {
        if (points.Length == 0)
        {
            return;
        }
        if (0.0f >= t)
        {
            position = points[first];
            return;
        }
        if (1.0f <= t)
        {
            position = points[last];
            return;
        }
        PositionAt(FindPoint(t) - first, t, ref position);
    }

    public void GetOrientation(float t, ref Quaternion orientation)
    {
        if (!hasOrientations)
        {
            return;
        }
        if (0.0f >= t)
        {
            orientation = orientations[first];
        }
        else if (1.0f <= t)
        {
            orientation = orientations[last];
        }
        else
        {
            OrientationAt(FindPoint(t) - first, t, ref orientation);
        }
    }

    private static Vector Position(in Vector p0, in Vector p1, in Vector p2, in Vector p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return ((t3 * (-p0 + (p1 * 3) - (p2 * 3) + p3)) +
            (t2 * ((p0 * 2) - (p1 * 5) + (p2 * 4) - p3)) +
            (t * (-p0 + p2)) +
            (p1 * 2)) * 0.5f;
    }

    private static Vector Tangent(in Vector p0, in Vector p1, in Vector p2, in Vector p3, float t)
    {
        float t2 = t * t;

        Vector tangent = 0.5f * ((3 * t2 * (-p0 + (p1 * 3) - (p2 * 3) + p3)) +
            (2 * t * ((p0 * 2) - (p1 * 5) + (p2 * 4) - p3)) +
            (-p0 + p2));
        tangent.Normalize();
        return tangent;
    }

    private float CalculateSegment(uint segment, in Vector p0, in Vector p1, in Vector p2, in Vector p3, float start)
    {
        float[] table = new float[Samples + 1];
        tables[segment] = table;

        float segmentLength = 0;
        Vector previous = Position(p0, p1, p2, p3, 0);
        table[0] = start;

        for (uint i = 0; i < Samples; i++)
        {
            Vector position = Position(p0, p1, p2, p3, (i + 1) * SampleStep);
            Vector step = position - previous;
            previous = position;

            segmentLength += step.Magnitude();
            table[i + 1] = segmentLength + start;
        }
        return segmentLength;
    }

    private void Normalize()
    {
        for (uint i = 0; i < pointCount; i++)
        {
            lengths[i] /= length;
        }
    }

    private void CalculateLength()
    {
        length = 0;
        uint segment = 1;

        for (uint i = first; i < last; i++)
        {
            float segmentLength = CalculateSegment(segment, points[i - 1], points[i], points[i + 1], points[i + 2], length);
            segment++;

            length += segmentLength;
            lengths[i + 1] = length;
        }

        for (uint j = 1; j < segment; j++)
        {
            float[] table = tables[j];
            for (int sample = 0; sample < table.Length; sample++)
            {
                table[sample] = 1.0f / length * table[sample];
            }
        }

        lengths[1] = 0;
        lengths[0] = 0;
        lengths[last + 1] = 0;
    }

    private uint FindPoint(float t)
    {
        uint i;
        for (i = first; i < last; i++)
        {
            if (lengths[i] > t)
            {
                break;
            }
        }
        return i;
    }

    private bool HasSegment(uint segment) => segment >= 1 && segment + 2 < points.Length && tables[segment].Length != 0;

    private uint FindSample(uint segment, float t, out float fraction)
    {
        float[] table = tables[segment];

        int i = 0;
        int position = table.Length / 2;
        int step = position / 2;

        while (position != i)
        {
            i = position;
            if (table[position] > t)
            {
                position -= step;
            }
            else
            {
                position += step;
            }
            step = Math.Abs(i - position) / 2;
        }

        float a = table[i];
        if (a < t)
        {
            fraction = (t - a) / (table[i + 1] - a);
        }
        else
        {
            i--;
            float b = table[i];
            fraction = (t - b) / (a - b);
        }
        return (uint)i;
    }

    private void PositionAt(uint segment, float t, ref Vector position)
    {
        if (!HasSegment(segment))
        {
            return;
        }

        uint sample = FindSample(segment, t, out float fraction);

        Vector a = Position(points[segment - 1], points[segment], points[segment + 1], points[segment + 2], sample * SampleStep);
        Vector b = Position(points[segment - 1], points[segment], points[segment + 1], points[segment + 2], (sample + 1) * SampleStep);

        position = a + (b - a) * fraction;
    }

    private void TangentAt(uint segment, float t, ref Vector tangent)
    {
        if (!HasSegment(segment))
        {
            return;
        }

        uint sample = FindSample(segment, t, out float fraction);

        Vector a = Tangent(points[segment - 1], points[segment], points[segment + 1], points[segment + 2], sample * SampleStep);
        Vector b = Tangent(points[segment - 1], points[segment], points[segment + 1], points[segment + 2], (sample + 1) * SampleStep);

        tangent = a + (b - a) * fraction;
    }

    private void OrientationAt(uint segment, float t, ref Quaternion orientation)
    {
        if (!hasOrientations || !HasSegment(segment))
        {
            return;
        }

        uint sample = FindSample(segment, t, out float fraction);

        Quaternion a = Quaternion.SplineSquad(orientations[segment - 1], orientations[segment], orientations[segment + 1],
            orientations[segment + 2], sample * SampleStep);
        Quaternion b = Quaternion.SplineSquad(orientations[segment - 1], orientations[segment], orientations[segment + 1],
            orientations[segment + 2], (sample + 1) * SampleStep);

        orientation = Quaternion.Slerp(a, b, fraction);
    }
}
