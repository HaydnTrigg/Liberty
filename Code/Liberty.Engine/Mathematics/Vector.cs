using System;

namespace Liberty.Engine.Mathematics;

public struct Vector : IEquatable<Vector>
{
    public const int FloatCount = 3;

    public float X;

    public float Y;

    public float Z;

    public Vector(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public static Vector From(ReadOnlySpan<float> floats) => new(floats[0], floats[1], floats[2]);

    public readonly void CopyTo(Span<float> floats)
    {
        floats[0] = X;
        floats[1] = Y;
        floats[2] = Z;
    }

    public readonly float MagnitudeSquared() => X * X + Y * Y + Z * Z;

    public readonly float Magnitude() => (float)Math.Sqrt(X * X + Y * Y + Z * Z);

    public void Normalize()
    {
        float inverse = 1.0f / Magnitude();
        X *= inverse;
        Y *= inverse;
        Z *= inverse;
    }

    public void Resize(float size)
    {
        float inverse = size / Magnitude();
        X *= inverse;
        Y *= inverse;
        Z *= inverse;
    }

    public static float Dot(in Vector left, in Vector right) => left.X * right.X + left.Y * right.Y + left.Z * right.Z;

    public static Vector Cross(in Vector left, in Vector right) => new(
        left.Y * right.Z - left.Z * right.Y,
        left.Z * right.X - left.X * right.Z,
        left.X * right.Y - left.Y * right.X);

    public static Vector operator -(in Vector vector) => new(-vector.X, -vector.Y, -vector.Z);

    public static Vector operator +(in Vector left, in Vector right) =>
        new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);

    public static Vector operator -(in Vector left, in Vector right) =>
        new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

    public static Vector operator *(in Vector vector, float scale) => new(vector.X * scale, vector.Y * scale, vector.Z * scale);

    public static Vector operator *(float scale, in Vector vector) => new(vector.X * scale, vector.Y * scale, vector.Z * scale);

    public static Vector operator /(in Vector vector, float divisor)
    {
        float inverse = 1.0f / divisor;
        return new Vector(vector.X * inverse, vector.Y * inverse, vector.Z * inverse);
    }

    public static bool operator ==(in Vector left, in Vector right) =>
        left.X == right.X && left.Y == right.Y && left.Z == right.Z;

    public static bool operator !=(in Vector left, in Vector right) => !(left == right);

    public readonly bool Equals(Vector other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);

    public readonly override bool Equals(object? obj) => obj is Vector other && Equals(other);

    public readonly override int GetHashCode() => (X.GetHashCode() * 397 ^ Y.GetHashCode()) * 397 ^ Z.GetHashCode();

    public readonly bool Equal(in Vector other, float tolerance)
    {
        float squared = tolerance * tolerance;
        float x = X - other.X;
        float y = Y - other.Y;
        float z = Z - other.Z;
        return x * x <= squared && y * y <= squared && z * z <= squared;
    }

    public static Vector Lerp(in Vector start, in Vector end, float fraction) =>
        new(start.X + (end.X - start.X) * fraction, start.Y + (end.Y - start.Y) * fraction, start.Z + (end.Z - start.Z) * fraction);

    public static Vector Reflection(in Vector normal, in Vector direction) => normal * (Dot(normal, direction) * 2.0f) - direction;
}
