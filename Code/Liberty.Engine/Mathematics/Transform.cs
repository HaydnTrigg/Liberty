using System;

namespace Liberty.Engine.Mathematics;

public struct Transform
{
    public Matrix3 Orientation;

    public Vector Translation;

    public Transform(in Matrix3 orientation, in Vector translation)
    {
        Orientation = orientation;
        Translation = translation;
    }

    public Transform(in Vector translation)
    {
        Orientation = Matrix3.Identity;
        Translation = translation;
    }

    public static Transform Identity => new(Matrix3.Identity, default);

    public const int FloatCount = 12;

    public static Transform From(ReadOnlySpan<float> floats) => new(Matrix3.From(floats), Vector.From(floats[Matrix3.FloatCount..]));

    public readonly void CopyTo(Span<float> floats)
    {
        Orientation.CopyTo(floats);
        Translation.CopyTo(floats[Matrix3.FloatCount..]);
    }

    public readonly Transform GeneralInverse()
    {
        const float MinimumDeterminant = 1e-8f;
        ref readonly Matrix3 orientation = ref Orientation;
        ref readonly Vector translation = ref Translation;
        float determinant = orientation.M00 * (orientation.M11 * orientation.M22 - orientation.M21 * orientation.M12) -
            orientation.M01 * (orientation.M10 * orientation.M22 - orientation.M20 * orientation.M12) +
            orientation.M02 * (orientation.M10 * orientation.M21 - orientation.M20 * orientation.M11);
        float inverseDeterminant = Math.Abs(determinant) > MinimumDeterminant ? 1.0f / determinant : 1.0f;

        Transform result;
        result.Orientation = new Matrix3(
            (orientation.M11 * orientation.M22 - orientation.M21 * orientation.M12) * inverseDeterminant,
            -(orientation.M01 * orientation.M22 - orientation.M21 * orientation.M02) * inverseDeterminant,
            (orientation.M01 * orientation.M12 - orientation.M11 * orientation.M02) * inverseDeterminant,
            -(orientation.M10 * orientation.M22 - orientation.M20 * orientation.M12) * inverseDeterminant,
            (orientation.M00 * orientation.M22 - orientation.M20 * orientation.M02) * inverseDeterminant,
            -(orientation.M00 * orientation.M12 - orientation.M10 * orientation.M02) * inverseDeterminant,
            (orientation.M10 * orientation.M21 - orientation.M20 * orientation.M11) * inverseDeterminant,
            -(orientation.M00 * orientation.M21 - orientation.M20 * orientation.M01) * inverseDeterminant,
            (orientation.M00 * orientation.M11 - orientation.M10 * orientation.M01) * inverseDeterminant);
        result.Translation = new Vector(
            -(orientation.M01 * orientation.M12 * translation.Z + orientation.M11 * orientation.M22 * translation.X + orientation.M21 * orientation.M02 * translation.Y -
                orientation.M01 * orientation.M22 * translation.Y - orientation.M11 * orientation.M02 * translation.Z - orientation.M21 * orientation.M12 * translation.X) * inverseDeterminant,
            (orientation.M00 * orientation.M12 * translation.Z + orientation.M10 * orientation.M22 * translation.X + orientation.M20 * orientation.M02 * translation.Y -
                orientation.M00 * orientation.M22 * translation.Y - orientation.M10 * orientation.M02 * translation.Z - orientation.M20 * orientation.M12 * translation.X) * inverseDeterminant,
            -(orientation.M00 * orientation.M11 * translation.Z + orientation.M10 * orientation.M21 * translation.X + orientation.M20 * orientation.M01 * translation.Y -
                orientation.M00 * orientation.M21 * translation.Y - orientation.M10 * orientation.M01 * translation.Z - orientation.M20 * orientation.M11 * translation.X) * inverseDeterminant);
        return result;
    }

    public readonly Vector InverseRotateTranslate(in Vector point)
    {
        float x = point.X - Translation.X;
        float y = point.Y - Translation.Y;
        float z = point.Z - Translation.Z;
        return new Vector(
            Orientation.M00 * x + Orientation.M10 * y + Orientation.M20 * z,
            Orientation.M01 * x + Orientation.M11 * y + Orientation.M21 * z,
            Orientation.M02 * x + Orientation.M12 * y + Orientation.M22 * z);
    }

    public readonly Transform Inverse() =>
        new(Orientation.Transpose(), -Matrix3.TransposeMultiply(Orientation, Translation));

    public readonly Vector Rotate(in Vector direction) => Orientation * direction;

    public readonly Vector RotateTranslate(in Vector point) => new(
        Orientation.M00 * point.X + Orientation.M01 * point.Y + Orientation.M02 * point.Z + Translation.X,
        Orientation.M10 * point.X + Orientation.M11 * point.Y + Orientation.M12 * point.Z + Translation.Y,
        Orientation.M20 * point.X + Orientation.M21 * point.Y + Orientation.M22 * point.Z + Translation.Z);

    public static Vector operator *(in Transform transform, in Vector point) => transform.RotateTranslate(point);

    public static Transform operator *(in Transform left, in Transform right)
    {
        ref readonly Matrix3 leftOrientation = ref left.Orientation;
        ref readonly Vector translation = ref right.Translation;
        return new Transform(leftOrientation * right.Orientation, new Vector(
            leftOrientation.M00 * translation.X + leftOrientation.M01 * translation.Y + leftOrientation.M02 * translation.Z + left.Translation.X,
            leftOrientation.M10 * translation.X + leftOrientation.M11 * translation.Y + leftOrientation.M12 * translation.Z + left.Translation.Y,
            leftOrientation.M20 * translation.X + leftOrientation.M21 * translation.Y + leftOrientation.M22 * translation.Z + left.Translation.Z));
    }
}
