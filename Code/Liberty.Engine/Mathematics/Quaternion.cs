using System;

namespace Liberty.Engine.Mathematics;

public struct Quaternion
{
    private const float LogEpsilon = 1e-03f;
    private const float SlerpEpsilon = 0.00001f;

    public const int FloatCount = 4;

    public float W;

    public float X;

    public float Y;

    public float Z;

    public Quaternion(float w, float x, float y, float z)
    {
        W = w;
        X = x;
        Y = y;
        Z = z;
    }

    public Quaternion(in Vector axis, float angle)
    {
        float halfAngle = angle / 2.0f;
        W = (float)Math.Cos(halfAngle);
        Vector vectorPart = axis;
        vectorPart.Normalize();
        vectorPart = vectorPart * (float)Math.Sin(halfAngle);
        X = vectorPart.X;
        Y = vectorPart.Y;
        Z = vectorPart.Z;
    }

    public Quaternion(in Matrix3 rotation)
    {
        float trace = rotation.M00 + rotation.M11 + rotation.M22;
        if (trace > 0.0f)
        {
            float scale = (float)Math.Sqrt(trace + 1.0f);
            W = scale * 0.5f;
            scale = 0.5f / scale;
            X = (rotation.M21 - rotation.M12) * scale;
            Y = (rotation.M02 - rotation.M20) * scale;
            Z = (rotation.M10 - rotation.M01) * scale;
        }
        else
        {
            int majorAxis = 0;
            if (rotation.M11 > rotation.M00)
            {
                majorAxis = 1;
            }
            if (rotation.M22 > rotation[majorAxis, majorAxis])
            {
                majorAxis = 2;
            }
            int nextAxis = (majorAxis + 1) % 3;
            int lastAxis = (nextAxis + 1) % 3;

            float scale = (float)Math.Sqrt(rotation[majorAxis, majorAxis] - (rotation[nextAxis, nextAxis] + rotation[lastAxis, lastAxis]) + 1.0f);
            this[majorAxis + 1] = scale * 0.5f;
            scale = 0.5f / scale;
            W = (rotation[lastAxis, nextAxis] - rotation[nextAxis, lastAxis]) * scale;
            this[nextAxis + 1] = (rotation[nextAxis, majorAxis] + rotation[majorAxis, nextAxis]) * scale;
            this[lastAxis + 1] = (rotation[lastAxis, majorAxis] + rotation[majorAxis, lastAxis]) * scale;
        }
    }

    public static Quaternion Identity => new(1, 0, 0, 0);

    public static Quaternion From(ReadOnlySpan<float> floats) => new(floats[0], floats[1], floats[2], floats[3]);

    public readonly void CopyTo(Span<float> floats)
    {
        floats[0] = W;
        floats[1] = X;
        floats[2] = Y;
        floats[3] = Z;
    }

    public float this[int index]
    {
        readonly get => index switch
        {
            0 => W,
            1 => X,
            2 => Y,
            3 => Z,
            _ => throw new ArgumentOutOfRangeException(nameof(index)),
        };
        set
        {
            switch (index)
            {
                case 0: W = value; break;
                case 1: X = value; break;
                case 2: Y = value; break;
                case 3: Z = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }
    }

    public readonly float MagnitudeSquared() => W * W + (X * X + Y * Y + Z * Z);

    public void Normalize()
    {
        float inverseMagnitude = 1.0f / (float)Math.Sqrt(MagnitudeSquared());
        W *= inverseMagnitude;
        X *= inverseMagnitude;
        Y *= inverseMagnitude;
        Z *= inverseMagnitude;
    }

    public readonly Quaternion Conjugate() => new(W, -X, -Y, -Z);

    public readonly Quaternion Inverse() => Conjugate() * (1.0f / MagnitudeSquared());

    public readonly Quaternion Log()
    {
        if (Math.Abs((double)W) < 1.0f)
        {
            float angle = (float)Math.Acos(W);
            float sine = (float)Math.Sin(angle);
            if (sine >= LogEpsilon)
            {
                float scale = angle / sine;
                return new Quaternion(0.0f, X * scale, Y * scale, Z * scale);
            }
        }
        return new Quaternion(0.0f, X, Y, Z);
    }

    public readonly Quaternion Exp()
    {
        float angle = new Vector(X, Y, Z).Magnitude();
        float sine = (float)Math.Sin(angle);
        if (sine >= LogEpsilon)
        {
            float scale = sine / angle;
            return new Quaternion((float)Math.Cos(angle), X * scale, Y * scale, Z * scale);
        }
        return new Quaternion((float)Math.Cos(angle), X, Y, Z);
    }

    public static Quaternion operator +(in Quaternion left, in Quaternion right) =>
        new(left.W + right.W, left.X + right.X, left.Y + right.Y, left.Z + right.Z);

    public static Quaternion operator -(in Quaternion left, in Quaternion right) =>
        new(left.W - right.W, left.X - right.X, left.Y - right.Y, left.Z - right.Z);

    public static Quaternion operator *(in Quaternion left, in Quaternion right)
    {
        Vector leftVector = new(left.X, left.Y, left.Z);
        Vector rightVector = new(right.X, right.Y, right.Z);
        Vector vectorPart = leftVector * right.W + rightVector * left.W + Vector.Cross(leftVector, rightVector);
        return new Quaternion(left.W * right.W - Vector.Dot(leftVector, rightVector), vectorPart.X, vectorPart.Y, vectorPart.Z);
    }

    public static Quaternion operator *(in Quaternion quaternion, float scale) => new(quaternion.W * scale, quaternion.X * scale, quaternion.Y * scale, quaternion.Z * scale);

    public static Quaternion Slerp(in Quaternion start, in Quaternion end, float fraction)
    {
        Quaternion sum = new(start.W + end.W, start.X + end.X, start.Y + end.Y, start.Z + end.Z);
        Quaternion difference = new(start.W - end.W, start.X - end.X, start.Y - end.Y, start.Z - end.Z);

        float startWeight = difference.W * difference.W + difference.X * difference.X + difference.Y * difference.Y +
            difference.Z * difference.Z;
        float endWeight = sum.W * sum.W + sum.X * sum.X + sum.Y * sum.Y + sum.Z * sum.Z;

        Quaternion nearEnd = startWeight > endWeight ? new Quaternion(-end.W, -end.X, -end.Y, -end.Z) : end;

        float cosOmega = start.W * nearEnd.W + start.X * nearEnd.X + start.Y * nearEnd.Y + start.Z * nearEnd.Z;

        Quaternion result;
        bool farFromOpposite = 1.0f + cosOmega > SlerpEpsilon;
        if (farFromOpposite)
        {
            bool farFromEqual = 1.0f - cosOmega > SlerpEpsilon;
            if (farFromEqual)
            {
                float omega = (float)Math.Acos(cosOmega);
                float sinOmega = (float)Math.Sin(omega);

                startWeight = (float)(Math.Sin((1.0f - fraction) * omega) / sinOmega);
                endWeight = (float)(Math.Sin(fraction * omega) / sinOmega);
            }
            else
            {
                startWeight = 1.0f - fraction;
                endWeight = fraction;
            }

            result.W = startWeight * start.W + endWeight * nearEnd.W;
            result.X = startWeight * start.X + endWeight * nearEnd.X;
            result.Y = startWeight * start.Y + endWeight * nearEnd.Y;
            result.Z = startWeight * start.Z + endWeight * nearEnd.Z;
        }
        else
        {
            result.W = start.Z;
            result.X = -start.Y;
            result.Y = start.X;
            result.Z = -start.W;

            startWeight = (float)Math.Sin((1.0f - fraction) * MathConstants.HalfPi);
            endWeight = (float)Math.Sin(fraction * MathConstants.HalfPi);

            result.X = startWeight * start.X + endWeight * result.X;
            result.Y = startWeight * start.Y + endWeight * result.Y;
            result.Z = startWeight * start.Z + endWeight * result.Z;
        }
        return result;
    }

    public static Quaternion Squad(in Quaternion start, in Quaternion startControl, in Quaternion endControl, in Quaternion end, float fraction) =>
        Slerp(Slerp(start, end, fraction), Slerp(startControl, endControl, fraction), 2.0f * fraction * (1.0f - fraction));

    public static Quaternion SplineSquad(in Quaternion previous, in Quaternion start, in Quaternion end, in Quaternion next, float fraction)
    {
        Quaternion startInverse = start.Inverse();
        Quaternion endInverse = end.Inverse();

        Quaternion startControl = start * (((startInverse * end).Log() + (startInverse * previous).Log()) * -0.25f).Exp();
        Quaternion endControl = end * (((endInverse * next).Log() + (endInverse * start).Log()) * -0.25f).Exp();

        return Squad(start, startControl, endControl, end, fraction);
    }
}
