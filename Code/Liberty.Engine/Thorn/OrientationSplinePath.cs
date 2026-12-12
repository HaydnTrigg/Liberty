using System.Collections.Generic;
using System.Text;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class OrientationSplinePath : SplinePath
{
    public override void SetControlPoints(IReadOnlyList<Vector> points)
    {
        base.SetControlPoints(points);
        Spline!.EnableOrientations();
    }

    public void SetControlPointOrientations(IReadOnlyList<Quaternion> orientations)
    {
        if (Spline == null || Spline.PointCount != orientations.Count)
        {
            return;
        }
        for (int pointIndex = 0; pointIndex < orientations.Count; pointIndex++)
        {
            Spline.SetPointOrientation((uint)pointIndex, orientations[pointIndex]);
        }
    }

    public override bool GetOrientation(float progress, ref Quaternion orientation)
    {
        if (Spline == null)
        {
            return false;
        }
        Spline.GetOrientation(progress, ref orientation);
        return true;
    }

    public override void FromString(string? text)
    {
        if (text == null)
        {
            return;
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
                for (int pointIndex = 0; pointIndex < points.Count; pointIndex++)
                {
                    orientations.Add(Quaternion.Identity);
                }
            }

            SetControlPoints(points);
            SetControlPointOrientations(orientations);
            Spline!.SetClosed(closed);
        }
    }
}
