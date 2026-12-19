using System;

namespace Liberty.Game.Common;

public static class RandomPoints
{
    public static Vector OnUnitSphere()
    {
        float heightFraction = GameRandom.NextSingle();
        float turnFraction = GameRandom.NextSingle();
        float cosPhi = (float)(heightFraction * 2.0 - 1.0);
        if (cosPhi < -1.0)
        {
            cosPhi = -1.0f;
        }
        if (cosPhi > 1.0)
        {
            cosPhi = 1.0f;
        }

        float phi = (float)Math.Acos(cosPhi);
        float theta = (float)(turnFraction * MathConstants.TwoPi);

        Vector point = default;
        point.X = (float)(Math.Sin(theta) * Math.Sin(phi));
        point.Y = (float)Math.Cos(phi);
        point.Z = (float)(Math.Cos(theta) * Math.Sin(phi));
        return point;
    }

    public static Vector InsideSphere(float radius)
    {
        float centerDistance = (float)(Math.Pow(GameRandom.NextSingle(), 1.0 / 3.0) * radius);
        float cosPhi = (float)(RandomUpTo(2.0) - 1.0);
        float axisDistance = (float)(Math.Sin(Math.Acos(cosPhi)) * centerDistance);
        float theta = (float)RandomUpTo(MathConstants.TwoPi);

        Vector point = default;
        point.X = (float)(Math.Sin(theta) * axisDistance);
        point.Y = cosPhi * centerDistance;
        point.Z = (float)(Math.Cos(theta) * axisDistance);
        return point;
    }

    public static Vector InsideCylinder(float radius, float height)
    {
        float axisDistance = (float)(Math.Sqrt(GameRandom.NextSingle()) * radius);
        float bottom = -height;
        double heightFraction = GameRandom.NextSingle();
        float theta = (float)RandomUpTo(MathConstants.TwoPi);

        Vector point = default;
        point.X = (float)(Math.Sin(theta) * axisDistance);
        point.Y = (float)(bottom + (height - bottom) * heightFraction);
        point.Z = (float)(Math.Cos(theta) * axisDistance);
        return point;
    }

    public static Vector InsideRing(float outerRadius, float innerRadius, float height)
    {
        float axisDistance = (float)(innerRadius + (outerRadius - innerRadius) * Math.Sqrt(GameRandom.NextSingle()));
        float bottom = -height;
        double heightFraction = GameRandom.NextSingle();
        float theta = (float)RandomUpTo(MathConstants.TwoPi);

        Vector point = default;
        point.X = (float)(Math.Sin(theta) * axisDistance);
        point.Y = (float)(bottom + (height - bottom) * heightFraction);
        point.Z = (float)(Math.Cos(theta) * axisDistance);
        return point;
    }

    public static Vector InCone(in Vector direction, float minAngle, float maxAngle)
    {
        float elevation = (float)(RandomUpTo(maxAngle - minAngle) + minAngle);
        Vector point = new Vector((float)Math.Sin(elevation), 0.0f, (float)Math.Cos(elevation));

        double spinFraction = GameRandom.NextSingle();
        Matrix3 spin = new Matrix3();
        spin.SetZRotation((float)(spinFraction * MathConstants.TwoPi));
        point = spin * point;

        Vector zAxis = new Vector(0.0f, 0.0f, 1.0f);
        float cosAngle = Vector.Dot(direction, zAxis);
        if (cosAngle < 0.998)
        {
            Quaternion turn = new Quaternion(Vector.Cross(direction, zAxis), (float)Math.Acos(cosAngle));
            return Matrix3.TransposeMultiply(new Matrix3(turn), point);
        }
        return point;
    }

    internal static double RandomUpTo(double scale)
    {
        return GameRandom.NextSingle() * scale;
    }

    public static Vector VectorOfLength(float length)
    {
        Vector direction = default;
        direction.X = GameRandom.NextSingle(-1.0f, 1.0f);
        direction.Y = GameRandom.NextSingle(-1.0f, 1.0f);
        direction.Z = GameRandom.NextSingle(-1.0f, 1.0f);
        direction *= length / direction.Magnitude();
        return direction;
    }
}
