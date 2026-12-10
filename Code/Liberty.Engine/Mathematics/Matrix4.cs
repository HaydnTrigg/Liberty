using System;

namespace Liberty.Engine.Mathematics;

public struct Matrix4
{
    public float M00, M01, M02, M03;
    public float M10, M11, M12, M13;
    public float M20, M21, M22, M23;
    public float M30, M31, M32, M33;

    public float this[int row, int column]
    {
        readonly get => (row * 4 + column) switch
        {
            0 => M00, 1 => M01, 2 => M02, 3 => M03,
            4 => M10, 5 => M11, 6 => M12, 7 => M13,
            8 => M20, 9 => M21, 10 => M22, 11 => M23,
            12 => M30, 13 => M31, 14 => M32, 15 => M33,
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };
        set
        {
            switch (row * 4 + column)
            {
                case 0: M00 = value; break;
                case 1: M01 = value; break;
                case 2: M02 = value; break;
                case 3: M03 = value; break;
                case 4: M10 = value; break;
                case 5: M11 = value; break;
                case 6: M12 = value; break;
                case 7: M13 = value; break;
                case 8: M20 = value; break;
                case 9: M21 = value; break;
                case 10: M22 = value; break;
                case 11: M23 = value; break;
                case 12: M30 = value; break;
                case 13: M31 = value; break;
                case 14: M32 = value; break;
                case 15: M33 = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(row));
            }
        }
    }

    public static Matrix4 From(ReadOnlySpan<float> values)
    {
        Matrix4 m = default;
        for (int i = 0; i < 16; i++)
        {
            m[i >> 2, i & 3] = values[i];
        }
        return m;
    }

    public readonly void CopyTo(Span<float> values)
    {
        for (int i = 0; i < 16; i++)
        {
            values[i] = this[i >> 2, i & 3];
        }
    }

    public static Vector4 operator *(in Matrix4 m, in Vector4 v) => new(
        v.X * m.M00 + v.Y * m.M01 + v.Z * m.M02 + v.W * m.M03,
        v.X * m.M10 + v.Y * m.M11 + v.Z * m.M12 + v.W * m.M13,
        v.X * m.M20 + v.Y * m.M21 + v.Z * m.M22 + v.W * m.M23,
        v.X * m.M30 + v.Y * m.M31 + v.Z * m.M32 + v.W * m.M33);
}
