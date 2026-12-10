using System;

namespace Liberty.Engine.Mathematics;

public struct Matrix3
{
    public float M00;

    public float M01;

    public float M02;

    public float M10;

    public float M11;

    public float M12;

    public float M20;

    public float M21;

    public float M22;

    public Matrix3(float m00, float m01, float m02, float m10, float m11, float m12, float m20, float m21, float m22)
    {
        M00 = m00;
        M01 = m01;
        M02 = m02;
        M10 = m10;
        M11 = m11;
        M12 = m12;
        M20 = m20;
        M21 = m21;
        M22 = m22;
    }

    public Matrix3(in Quaternion q)
    {
        float s = 2.0f / (q.W * q.W + q.X * q.X + q.Y * q.Y + q.Z * q.Z);

        float xs = q.X * s;
        float ys = q.Y * s;
        float zs = q.Z * s;

        float wx = q.W * xs;
        float wy = q.W * ys;
        float wz = q.W * zs;

        float xx = q.X * xs;
        float xy = q.X * ys;
        float xz = q.X * zs;
        float yy = q.Y * ys;
        float yz = q.Y * zs;
        float zz = q.Z * zs;

        M00 = 1.0f - (yy + zz);
        M01 = xy - wz;
        M02 = xz + wy;

        M10 = xy + wz;
        M11 = 1.0f - (xx + zz);
        M12 = yz - wx;

        M20 = xz - wy;
        M21 = yz + wx;
        M22 = 1.0f - (xx + yy);
    }

    public static Matrix3 Identity => new(1, 0, 0, 0, 1, 0, 0, 0, 1);

    public static Matrix3 From(ReadOnlySpan<float> floats) =>
        new(floats[0], floats[1], floats[2], floats[3], floats[4], floats[5], floats[6], floats[7], floats[8]);

    public readonly void CopyTo(Span<float> floats)
    {
        floats[0] = M00;
        floats[1] = M01;
        floats[2] = M02;
        floats[3] = M10;
        floats[4] = M11;
        floats[5] = M12;
        floats[6] = M20;
        floats[7] = M21;
        floats[8] = M22;
    }

    public float this[int row, int column]
    {
        readonly get => (row * 3 + column) switch
        {
            0 => M00,
            1 => M01,
            2 => M02,
            3 => M10,
            4 => M11,
            5 => M12,
            6 => M20,
            7 => M21,
            8 => M22,
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };
        set
        {
            switch (row * 3 + column)
            {
                case 0: M00 = value; break;
                case 1: M01 = value; break;
                case 2: M02 = value; break;
                case 3: M10 = value; break;
                case 4: M11 = value; break;
                case 5: M12 = value; break;
                case 6: M20 = value; break;
                case 7: M21 = value; break;
                case 8: M22 = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(row));
            }
        }
    }

    public readonly Vector GetI() => new(M00, M10, M20);

    public readonly Vector GetJ() => new(M01, M11, M21);

    public readonly Vector GetK() => new(M02, M12, M22);

    public void SetI(in Vector i)
    {
        M00 = i.X;
        M10 = i.Y;
        M20 = i.Z;
    }

    public void SetJ(in Vector j)
    {
        M01 = j.X;
        M11 = j.Y;
        M21 = j.Z;
    }

    public void SetK(in Vector k)
    {
        M02 = k.X;
        M12 = k.Y;
        M22 = k.Z;
    }

    public readonly Matrix3 Transpose() => new(M00, M10, M20, M01, M11, M21, M02, M12, M22);

    public void SetXRotation(float angle)
    {
        float cosine = (float)Math.Cos(angle);
        float sine = (float)Math.Sin(angle);
        this = new Matrix3(1.0f, 0.0f, 0.0f, 0.0f, cosine, -sine, 0.0f, sine, cosine);
    }

    public void SetYRotation(float angle)
    {
        float cosine = (float)Math.Cos(angle);
        float sine = (float)Math.Sin(angle);
        this = new Matrix3(cosine, 0.0f, sine, 0.0f, 1.0f, 0.0f, -sine, 0.0f, cosine);
    }

    public void SetZRotation(float angle)
    {
        float cosine = (float)Math.Cos(angle);
        float sine = (float)Math.Sin(angle);
        this = new Matrix3(cosine, -sine, 0.0f, sine, cosine, 0.0f, 0.0f, 0.0f, 1.0f);
    }

    public void ComposeRotation(uint axis, float angleDegrees)
    {
        switch (axis)
        {
            case 0:
                SetXRotation(angleDegrees * MathConstants.DegreesToRadians);
                break;
            case 1:
                SetYRotation(angleDegrees * MathConstants.DegreesToRadians);
                break;
            case 2:
                SetZRotation(angleDegrees * MathConstants.DegreesToRadians);
                break;
        }
    }

    public void SetOrientation(float pitchDegrees, float rollDegrees, float yawDegrees)
    {
        SetYRotation(yawDegrees * MathConstants.DegreesToRadians);
        XRotateLeft(pitchDegrees * MathConstants.DegreesToRadians);
        ZRotateLeft(rollDegrees * MathConstants.DegreesToRadians);
    }

    public void XRotateLeft(float angle)
    {
        float cosine = (float)Math.Cos(angle);
        float sine = (float)Math.Sin(angle);
        for (int column = 0; column < 3; column++)
        {
            float row1 = this[1, column];
            this[1, column] = row1 * cosine - this[2, column] * sine;
            this[2, column] = row1 * sine + this[2, column] * cosine;
        }
    }

    public void YRotateLeft(float angle)
    {
        float cosine = (float)Math.Cos(angle);
        float sine = (float)Math.Sin(angle);
        for (int column = 0; column < 3; column++)
        {
            float row0 = this[0, column];
            this[0, column] = row0 * cosine + this[2, column] * sine;
            this[2, column] = this[2, column] * cosine - row0 * sine;
        }
    }

    public void ZRotateLeft(float angle)
    {
        float cosine = (float)Math.Cos(angle);
        float sine = (float)Math.Sin(angle);
        for (int column = 0; column < 3; column++)
        {
            float row0 = this[0, column];
            this[0, column] = row0 * cosine - this[1, column] * sine;
            this[1, column] = row0 * sine + this[1, column] * cosine;
        }
    }

    public void XRotateRight(float angle)
    {
        float cosine = (float)Math.Cos(angle);
        float sine = (float)Math.Sin(angle);
        for (int row = 0; row < 3; row++)
        {
            float column1 = this[row, 1];
            this[row, 1] = this[row, 2] * sine + column1 * cosine;
            this[row, 2] = this[row, 2] * cosine - column1 * sine;
        }
    }

    public void YRotateRight(float angle)
    {
        float cosine = (float)Math.Cos(angle);
        float sine = (float)Math.Sin(angle);
        for (int row = 0; row < 3; row++)
        {
            float column0 = this[row, 0];
            this[row, 0] = column0 * cosine - this[row, 2] * sine;
            this[row, 2] = column0 * sine + this[row, 2] * cosine;
        }
    }

    public void ZRotateRight(float angle)
    {
        float cosine = (float)Math.Cos(angle);
        float sine = (float)Math.Sin(angle);
        for (int row = 0; row < 3; row++)
        {
            float column0 = this[row, 0];
            this[row, 0] = this[row, 1] * sine + column0 * cosine;
            this[row, 1] = this[row, 1] * cosine - column0 * sine;
        }
    }

    public void Scale(float s)
    {
        M00 *= s;
        M01 *= s;
        M02 *= s;
        M10 *= s;
        M11 *= s;
        M12 *= s;
        M20 *= s;
        M21 *= s;
        M22 *= s;
    }

    public static Vector TransposeMultiply(in Matrix3 m, in Vector v) => new(
        m.M00 * v.X + m.M10 * v.Y + m.M20 * v.Z,
        m.M01 * v.X + m.M11 * v.Y + m.M21 * v.Z,
        m.M02 * v.X + m.M12 * v.Y + m.M22 * v.Z);

    public static Matrix3 operator *(in Matrix3 left, in Matrix3 right) => new(
        left.M00 * right.M00 + left.M01 * right.M10 + left.M02 * right.M20,
        left.M00 * right.M01 + left.M01 * right.M11 + left.M02 * right.M21,
        left.M00 * right.M02 + left.M01 * right.M12 + left.M02 * right.M22,
        left.M10 * right.M00 + left.M11 * right.M10 + left.M12 * right.M20,
        left.M10 * right.M01 + left.M11 * right.M11 + left.M12 * right.M21,
        left.M10 * right.M02 + left.M11 * right.M12 + left.M12 * right.M22,
        left.M20 * right.M00 + left.M21 * right.M10 + left.M22 * right.M20,
        left.M20 * right.M01 + left.M21 * right.M11 + left.M22 * right.M21,
        left.M20 * right.M02 + left.M21 * right.M12 + left.M22 * right.M22);

    public static Vector operator *(in Matrix3 m, in Vector v) => new(
        m.M00 * v.X + m.M01 * v.Y + m.M02 * v.Z,
        m.M10 * v.X + m.M11 * v.Y + m.M12 * v.Z,
        m.M20 * v.X + m.M21 * v.Y + m.M22 * v.Z);
}
