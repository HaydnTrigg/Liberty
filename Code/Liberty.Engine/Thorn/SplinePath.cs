using System;
using System.Collections.Generic;
using System.Text;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;

namespace Liberty.Engine.Thorn;

public class SplinePath : IMotionPath
{
    private protected CatmullRomSpline? Spline { get; private set; }

    public virtual void SetControlPoints(IReadOnlyList<Vector> points)
    {
        Spline = new CatmullRomSpline(points);
    }

    public bool SetClosed(bool closed)
    {
        if (Spline == null)
        {
            return false;
        }
        Spline.SetClosed(closed);
        return true;
    }

    public virtual bool FromString(string? text)
    {
        if (text == null)
        {
            return false;
        }

        byte[] bytes = Encoding.Latin1.GetBytes(text);
        bool closed = IsClosed(bytes);

        List<Vector> points = [];
        int next = 0;
        do
        {
            if (ParseVector(bytes, ref next, out Vector point))
            {
                points.Add(point);
            }
        }
        while (next >= 0);

        if (points.Count > 1)
        {
            SetControlPoints(points);
            Spline!.SetClosed(closed);
            return true;
        }
        return false;
    }

    public bool GetPosition(float t, ref Vector position)
    {
        if (Spline == null)
        {
            return false;
        }
        Spline.GetPosition(t, ref position);
        return true;
    }

    public virtual bool GetOrientation(float t, ref Quaternion orientation)
    {
        if (Spline == null)
        {
            return false;
        }

        Vector k = default;
        Matrix3 m = default;

        Spline.GetTangent(t, ref k);
        k.Normalize();
        k = -k;

        Vector i = Vector.Cross(new Vector(0, 1, 0), k);
        i.Normalize();

        Vector j = Vector.Cross(k, i);
        j.Normalize();

        m.SetJ(j);
        m.SetI(i);
        m.SetK(k);
        orientation = new Quaternion(m);
        return true;
    }

    public bool GetTangent(float t, ref Vector tangent)
    {
        if (Spline == null)
        {
            return false;
        }
        Spline.GetTangent(t, ref tangent);
        return true;
    }

    private protected static bool IsClosed(byte[] text) => text.AsSpan().StartsWith("CLOSED"u8);

    private protected static bool ParseVector(byte[] text, ref int next, out Vector vector)
    {
        Span<float> values = stackalloc float[3];
        bool parsed = ParseNumbers(text, ref next, values);
        vector = parsed ? new Vector(values[0], values[1], values[2]) : default;
        return parsed;
    }

    private protected static bool ParseQuaternion(byte[] text, ref int next, out Quaternion quaternion)
    {
        Span<float> values = stackalloc float[4];
        bool parsed = ParseNumbers(text, ref next, values);
        quaternion = parsed ? new Quaternion(values[0], values[1], values[2], values[3]) : default;
        return parsed;
    }

    private static bool ParseNumbers(byte[] text, ref int next, Span<float> values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            int number = text.AsSpan(next).IndexOfAny("-0123456789."u8);
            if (number < 0)
            {
                if (i == 0)
                {
                    next = -1;
                }
                return false;
            }
            number += next;

            values[i] = (float)CNumbers.Atof(text.AsSpan(number));

            next = number + text.AsSpan(number).IndexOfAnyExcept("-0123456789."u8) switch
            {
                < 0 => text.Length - number,
                int span => span,
            };

            if (next < text.Length && text[next] == '}' && i != values.Length - 1)
            {
                next = -1;
                return false;
            }

            if (next < text.Length)
            {
                next++;
            }
        }
        return true;
    }
}

public sealed class OrientationSplinePath : SplinePath
{
    public override void SetControlPoints(IReadOnlyList<Vector> points)
    {
        base.SetControlPoints(points);
        Spline!.EnableOrientations();
    }

    public bool SetControlPointOrientations(IReadOnlyList<Quaternion> orientations)
    {
        if (Spline == null || Spline.PointCount != orientations.Count)
        {
            return false;
        }
        for (int i = 0; i < orientations.Count; i++)
        {
            Spline.SetPointOrientation((uint)i, orientations[i]);
        }
        return true;
    }

    public override bool GetOrientation(float t, ref Quaternion orientation)
    {
        if (Spline == null)
        {
            return false;
        }
        Spline.GetOrientation(t, ref orientation);
        return true;
    }

    public override bool FromString(string? text)
    {
        if (text == null)
        {
            return false;
        }

        byte[] bytes = Encoding.Latin1.GetBytes(text);
        bool closed = IsClosed(bytes);

        List<Vector> points = [];
        List<Quaternion> orientations = [];
        bool readOrientations = true;
        int next = 0;
        do
        {
            if (ParseVector(bytes, ref next, out Vector point))
            {
                points.Add(point);
                if (readOrientations)
                {
                    int start = next;
                    if (ParseQuaternion(bytes, ref next, out Quaternion orientation))
                    {
                        orientations.Add(orientation);
                    }
                    else
                    {
                        next = start;
                        readOrientations = false;
                    }
                }
            }
        }
        while (next >= 0);

        if (points.Count > 1)
        {
            if (!readOrientations)
            {
                orientations.Clear();
                for (int i = 0; i < points.Count; i++)
                {
                    orientations.Add(Quaternion.Identity);
                }
            }

            SetControlPoints(points);
            SetControlPointOrientations(orientations);
            Spline!.SetClosed(closed);
            return true;
        }
        return false;
    }
}

public static class ThornPathTypes
{
    public const string SplinePathName = "CV_CRSplinePath";

    public static readonly Dictionary<string, Func<SplinePath>> Types = new(StringComparer.Ordinal)
    {
        ["CV_CROrientationSplinePath"] = () => new OrientationSplinePath(),
        [SplinePathName] = () => new SplinePath(),
    };

    public static SplinePath? Create(string? name) => name != null && Types.TryGetValue(name, out Func<SplinePath>? make) ? make() : null;
}
