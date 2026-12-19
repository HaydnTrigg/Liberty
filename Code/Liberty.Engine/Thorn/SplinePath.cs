using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;

namespace Liberty.Engine.Thorn;

public class SplinePath : IMotionPath
{
    private protected CatmullRomSpline? Spline { get; private set; }

    [MemberNotNull(nameof(Spline))]
    public virtual void SetControlPoints(IReadOnlyList<Vector> points)
    {
        Spline = new CatmullRomSpline(points);
    }

    public virtual void FromString(string? text)
    {
        if (text == null)
        {
            return;
        }

        bool closed = IsClosed(text);

        List<Vector> points = [];
        int next = 0;
        do
        {
            if (ParseVector(text, ref next, out Vector point))
            {
                points.Add(point);
            }
        }
        while (next >= 0);

        if (points.Count > 1)
        {
            SetControlPoints(points);
            Spline.SetClosed(closed);
        }
    }

    public bool GetPosition(float progress, ref Vector position)
    {
        if (Spline == null)
        {
            return false;
        }
        Spline.GetPosition(progress, ref position);
        return true;
    }

    public virtual bool GetOrientation(float progress, ref Quaternion orientation)
    {
        if (Spline == null)
        {
            return false;
        }

        Vector backAxis = default;
        Matrix3 basis = default;

        Spline.GetTangent(progress, ref backAxis);
        backAxis.Normalize();
        backAxis = -backAxis;

        Vector sideAxis = Vector.Cross(new Vector(0, 1, 0), backAxis);
        sideAxis.Normalize();

        Vector upAxis = Vector.Cross(backAxis, sideAxis);
        upAxis.Normalize();

        basis.SetJ(upAxis);
        basis.SetI(sideAxis);
        basis.SetK(backAxis);
        orientation = new Quaternion(basis);
        return true;
    }

    public bool GetTangent(float progress, ref Vector tangent)
    {
        if (Spline == null)
        {
            return false;
        }
        Spline.GetTangent(progress, ref tangent);
        return true;
    }

    private protected static bool IsClosed(string text) => text.StartsWith("CLOSED", StringComparison.Ordinal);

    private protected static bool ParseVector(string text, ref int next, out Vector vector)
    {
        Span<float> values = new float[Vector.FloatCount];
        bool parsed = ParseNumbers(text, ref next, values);
        vector = parsed ? new Vector(values[0], values[1], values[2]) : default;
        return parsed;
    }

    private protected static bool ParseQuaternion(string text, ref int next, out Quaternion quaternion)
    {
        Span<float> values = new float[Quaternion.FloatCount];
        bool parsed = ParseNumbers(text, ref next, values);
        quaternion = parsed ? new Quaternion(values[0], values[1], values[2], values[3]) : default;
        return parsed;
    }

    private static bool ParseNumbers(string text, ref int next, Span<float> values)
    {
        for (int valueIndex = 0; valueIndex < values.Length; valueIndex++)
        {
            int number = text.AsSpan(next).IndexOfAny("-0123456789.");
            if (number < 0)
            {
                if (valueIndex == 0)
                {
                    next = -1;
                }
                return false;
            }
            number += next;

            values[valueIndex] = (float)Numbers.ParseDouble(text.AsSpan(number));

            next = number + text.AsSpan(number).IndexOfAnyExcept("-0123456789.") switch
            {
                < 0 => text.Length - number,
                int span => span,
            };

            bool listEndsEarly = next < text.Length && text[next] == '}' && valueIndex != values.Length - 1;
            if (listEndsEarly)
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
