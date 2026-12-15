using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public struct JointInfo
{
    public const int FloatCount = 22;

    public JointType Type;

    public Vector ParentPoint;

    public Vector ChildPoint;

    public Matrix3 RelativeOrientation;

    public Vector Axis;

    public float Min0;

    public float Max0;

    public float Min1;

    public float Max1;

    public float Min2
    {
        readonly get => Axis.X;
        set => Axis.X = value;
    }

    public float Max2
    {
        readonly get => Axis.Y;
        set => Axis.Y = value;
    }

    public readonly int StateVectorSize => GetStateVectorSize(Type);

    public static int GetStateVectorSize(JointType type) => type switch
    {
        JointType.Revolute => 1,
        JointType.Prismatic => 1,
        JointType.Cylindrical => 2,
        JointType.Translational => Vector.FloatCount,
        JointType.Spherical => Quaternion.FloatCount,
        JointType.Loose => Pose.FloatCount,
        _ => 0,
    };

    public static JointType GetTypeFromName(string name)
    {
        if (NamesMatch(name, "Fix"))
        {
            return JointType.Fixed;
        }
        if (NamesMatch(name, "Pris"))
        {
            return JointType.Prismatic;
        }
        if (NamesMatch(name, "Rev"))
        {
            return JointType.Revolute;
        }
        if (NamesMatch(name, "Cyl"))
        {
            return JointType.Cylindrical;
        }
        if (NamesMatch(name, "Sphere"))
        {
            return JointType.Spherical;
        }
        if (NamesMatch(name, "Trans"))
        {
            return JointType.Translational;
        }
        if (NamesMatch(name, "Loose"))
        {
            return JointType.Loose;
        }
        return JointType.None;
    }

    public readonly void CopyTo(Span<float> floats)
    {
        ParentPoint.CopyTo(floats);
        ChildPoint.CopyTo(floats[3..]);
        RelativeOrientation.CopyTo(floats[6..]);
        Axis.CopyTo(floats[15..]);
        floats[18] = Min0;
        floats[19] = Max0;
        floats[20] = Min1;
        floats[21] = Max1;
    }

    private static bool NamesMatch(string name, string typeName) => string.Equals(name, typeName, StringComparison.OrdinalIgnoreCase);
}
