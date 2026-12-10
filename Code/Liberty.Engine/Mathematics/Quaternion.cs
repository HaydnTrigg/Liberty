using System;

namespace Liberty.Engine.Mathematics;

public struct Quaternion
{
    private const float LogEpsilon = 1e-03f;
    private const float SlerpEpsilon = 0.00001f;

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
        Vector v = axis;
        v.Normalize();
        v = v * (float)Math.Sin(halfAngle);
        X = v.X;
        Y = v.Y;
        Z = v.Z;
    }

    public Quaternion(in Matrix3 m)
    {
        float trace = m.M00 + m.M11 + m.M22;
        if (trace > 0.0f)
        {
            float st = (float)Math.Sqrt(trace + 1.0f);
            W = st * 0.5f;
            st = 0.5f / st;
            X = (m.M21 - m.M12) * st;
            Y = (m.M02 - m.M20) * st;
            Z = (m.M10 - m.M01) * st;
        }
        else
        {
            int i = 0;
            if (m.M11 > m.M00)
            {
                i = 1;
            }
            if (m.M22 > m[i, i])
            {
                i = 2;
            }
            int j = (i + 1) % 3;
            int k = (j + 1) % 3;

            float st = (float)Math.Sqrt(m[i, i] - (m[j, j] + m[k, k]) + 1.0f);
            this[i + 1] = st * 0.5f;
            st = 0.5f / st;
            W = (m[k, j] - m[j, k]) * st;
            this[j + 1] = (m[j, i] + m[i, j]) * st;
            this[k + 1] = (m[k, i] + m[i, k]) * st;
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

    public readonly float Norm() => W * W + (X * X + Y * Y + Z * Z);

    public void Normalize()
    {
        float m = 1.0f / (float)Math.Sqrt(Norm());
        W *= m;
        X *= m;
        Y *= m;
        Z *= m;
    }

    public readonly Quaternion Conjugate() => new(W, -X, -Y, -Z);

    public readonly Quaternion Inverse() => Conjugate() * (1.0f / Norm());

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
        Vector v1 = new(left.X, left.Y, left.Z);
        Vector v2 = new(right.X, right.Y, right.Z);
        Vector v = v1 * right.W + v2 * left.W + Vector.Cross(v1, v2);
        return new Quaternion(left.W * right.W - Vector.Dot(v1, v2), v.X, v.Y, v.Z);
    }

    public static Quaternion operator *(in Quaternion q, float scale) => new(q.W * scale, q.X * scale, q.Y * scale, q.Z * scale);

    public static Quaternion Slerp(in Quaternion q1, in Quaternion q2, float t)
    {
        Quaternion sum = new(q1.W + q2.W, q1.X + q2.X, q1.Y + q2.Y, q1.Z + q2.Z);
        Quaternion difference = new(q1.W - q2.W, q1.X - q2.X, q1.Y - q2.Y, q1.Z - q2.Z);

        float s1 = difference.W * difference.W + difference.X * difference.X + difference.Y * difference.Y +
            difference.Z * difference.Z;
        float s2 = sum.W * sum.W + sum.X * sum.X + sum.Y * sum.Y + sum.Z * sum.Z;

        Quaternion qs = s1 > s2 ? new Quaternion(-q2.W, -q2.X, -q2.Y, -q2.Z) : q2;

        float cosOmega = q1.W * qs.W + q1.X * qs.X + q1.Y * qs.Y + q1.Z * qs.Z;

        Quaternion result;
        if (1.0f + cosOmega > SlerpEpsilon)
        {
            if (1.0f - cosOmega > SlerpEpsilon)
            {
                float omega = (float)Math.Acos(cosOmega);
                float sinOmega = (float)Math.Sin(omega);

                s1 = (float)(Math.Sin((1.0f - t) * omega) / sinOmega);
                s2 = (float)(Math.Sin(t * omega) / sinOmega);
            }
            else
            {
                s1 = 1.0f - t;
                s2 = t;
            }

            result.W = s1 * q1.W + s2 * qs.W;
            result.X = s1 * q1.X + s2 * qs.X;
            result.Y = s1 * q1.Y + s2 * qs.Y;
            result.Z = s1 * q1.Z + s2 * qs.Z;
        }
        else
        {
            result.W = q1.Z;
            result.X = -q1.Y;
            result.Y = q1.X;
            result.Z = -q1.W;

            const float HalfPi = MathConstants.Pi / 2.0f;

            s1 = (float)Math.Sin((1.0f - t) * HalfPi);
            s2 = (float)Math.Sin(t * HalfPi);

            result.X = s1 * q1.X + s2 * result.X;
            result.Y = s1 * q1.Y + s2 * result.Y;
            result.Z = s1 * q1.Z + s2 * result.Z;
        }
        return result;
    }

    public static Quaternion Squad(in Quaternion q0, in Quaternion q1, in Quaternion q2, in Quaternion q3, float t) =>
        Slerp(Slerp(q0, q3, t), Slerp(q1, q2, t), 2.0f * t * (1.0f - t));

    public static Quaternion SplineSquad(in Quaternion q0, in Quaternion q1, in Quaternion q2, in Quaternion q3, float t)
    {
        Quaternion q1Inverse = q1.Inverse();
        Quaternion q2Inverse = q2.Inverse();

        Quaternion a1 = q1 * (((q1Inverse * q2).Log() + (q1Inverse * q0).Log()) * -0.25f).Exp();
        Quaternion a2 = q2 * (((q2Inverse * q3).Log() + (q2Inverse * q1).Log()) * -0.25f).Exp();

        return Squad(q1, a1, a2, q2, t);
    }
}
