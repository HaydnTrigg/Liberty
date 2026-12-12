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
        Matrix4 matrix = default;
        for (int elementIndex = 0; elementIndex < 16; elementIndex++)
        {
            matrix[elementIndex >> 2, elementIndex & 3] = values[elementIndex];
        }
        return matrix;
    }

    public readonly void CopyTo(Span<float> values)
    {
        for (int elementIndex = 0; elementIndex < 16; elementIndex++)
        {
            values[elementIndex] = this[elementIndex >> 2, elementIndex & 3];
        }
    }

    public static Vector4 operator *(in Matrix4 matrix, in Vector4 vector) => new(
        vector.X * matrix.M00 + vector.Y * matrix.M01 + vector.Z * matrix.M02 + vector.W * matrix.M03,
        vector.X * matrix.M10 + vector.Y * matrix.M11 + vector.Z * matrix.M12 + vector.W * matrix.M13,
        vector.X * matrix.M20 + vector.Y * matrix.M21 + vector.Z * matrix.M22 + vector.W * matrix.M23,
        vector.X * matrix.M30 + vector.Y * matrix.M31 + vector.Z * matrix.M32 + vector.W * matrix.M33);
}
