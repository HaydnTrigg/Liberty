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

    public static Transform From(ReadOnlySpan<float> floats) => new(Matrix3.From(floats), Vector.From(floats[9..]));

    public readonly void CopyTo(Span<float> floats)
    {
        Orientation.CopyTo(floats);
        Translation.CopyTo(floats[9..]);
    }

    public readonly Transform GeneralInverse(out float w)
    {
        const float MinimumDeterminant = 1e-8f;
        ref readonly Matrix3 t = ref Orientation;
        ref readonly Vector p = ref Translation;
        float determinant = t.M00 * (t.M11 * t.M22 - t.M21 * t.M12) -
            t.M01 * (t.M10 * t.M22 - t.M20 * t.M12) +
            t.M02 * (t.M10 * t.M21 - t.M20 * t.M11);
        float dt = Math.Abs(determinant) > MinimumDeterminant ? 1.0f / determinant : 1.0f;

        Transform result;
        result.Orientation = new Matrix3(
            (t.M11 * t.M22 - t.M21 * t.M12) * dt,
            -(t.M01 * t.M22 - t.M21 * t.M02) * dt,
            (t.M01 * t.M12 - t.M11 * t.M02) * dt,
            -(t.M10 * t.M22 - t.M20 * t.M12) * dt,
            (t.M00 * t.M22 - t.M20 * t.M02) * dt,
            -(t.M00 * t.M12 - t.M10 * t.M02) * dt,
            (t.M10 * t.M21 - t.M20 * t.M11) * dt,
            -(t.M00 * t.M21 - t.M20 * t.M01) * dt,
            (t.M00 * t.M11 - t.M10 * t.M01) * dt);
        result.Translation = new Vector(
            -(t.M01 * t.M12 * p.Z + t.M11 * t.M22 * p.X + t.M21 * t.M02 * p.Y -
                t.M01 * t.M22 * p.Y - t.M11 * t.M02 * p.Z - t.M21 * t.M12 * p.X) * dt,
            (t.M00 * t.M12 * p.Z + t.M10 * t.M22 * p.X + t.M20 * t.M02 * p.Y -
                t.M00 * t.M22 * p.Y - t.M10 * t.M02 * p.Z - t.M20 * t.M12 * p.X) * dt,
            -(t.M00 * t.M11 * p.Z + t.M10 * t.M21 * p.X + t.M20 * t.M01 * p.Y -
                t.M00 * t.M21 * p.Y - t.M10 * t.M01 * p.Z - t.M20 * t.M11 * p.X) * dt);
        w = (t.M00 * t.M11 * t.M22 + t.M10 * t.M21 * t.M02 + t.M20 * t.M01 * t.M12 -
            t.M20 * t.M11 * t.M02 - t.M00 * t.M21 * t.M12 - t.M10 * t.M01 * t.M22) * dt;
        return result;
    }

    public readonly Vector InverseRotateTranslate(in Vector v)
    {
        float x = v.X - Translation.X;
        float y = v.Y - Translation.Y;
        float z = v.Z - Translation.Z;
        return new Vector(
            Orientation.M00 * x + Orientation.M10 * y + Orientation.M20 * z,
            Orientation.M01 * x + Orientation.M11 * y + Orientation.M21 * z,
            Orientation.M02 * x + Orientation.M12 * y + Orientation.M22 * z);
    }

    public readonly Transform Inverse() =>
        new(Orientation.Transpose(), -Matrix3.TransposeMultiply(Orientation, Translation));

    public readonly Vector Rotate(in Vector v) => Orientation * v;

    public readonly Vector RotateTranslate(in Vector v) => new(
        Orientation.M00 * v.X + Orientation.M01 * v.Y + Orientation.M02 * v.Z + Translation.X,
        Orientation.M10 * v.X + Orientation.M11 * v.Y + Orientation.M12 * v.Z + Translation.Y,
        Orientation.M20 * v.X + Orientation.M21 * v.Y + Orientation.M22 * v.Z + Translation.Z);

    public static Vector operator *(in Transform t, in Vector v) => t.RotateTranslate(v);

    public static Transform operator *(in Transform left, in Transform right)
    {
        ref readonly Matrix3 a = ref left.Orientation;
        ref readonly Vector translation = ref right.Translation;
        return new Transform(a * right.Orientation, new Vector(
            a.M00 * translation.X + a.M01 * translation.Y + a.M02 * translation.Z + left.Translation.X,
            a.M10 * translation.X + a.M11 * translation.Y + a.M12 * translation.Z + left.Translation.Y,
            a.M20 * translation.X + a.M21 * translation.Y + a.M22 * translation.Z + left.Translation.Z));
    }
}
