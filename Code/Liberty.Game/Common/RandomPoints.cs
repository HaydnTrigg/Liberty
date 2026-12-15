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

        float phi = (float)global::System.Math.Acos(cosPhi);
        float theta = (float)(turnFraction * MathConstants.TwoPi);

        Vector point = default;
        point.X = (float)(global::System.Math.Sin(theta) * global::System.Math.Sin(phi));
        point.Y = (float)global::System.Math.Cos(phi);
        point.Z = (float)(global::System.Math.Cos(theta) * global::System.Math.Sin(phi));
        return point;
    }

    public static Vector InsideSphere(float radius)
    {
        float centerDistance = (float)(global::System.Math.Pow(GameRandom.NextSingle(), 1.0 / 3.0) * radius);
        float cosPhi = (float)(RandomUpTo(2.0) - 1.0);
        float axisDistance = (float)(global::System.Math.Sin(global::System.Math.Acos(cosPhi)) * centerDistance);
        float theta = (float)RandomUpTo(MathConstants.TwoPi);

        Vector point = default;
        point.X = (float)(global::System.Math.Sin(theta) * axisDistance);
        point.Y = cosPhi * centerDistance;
        point.Z = (float)(global::System.Math.Cos(theta) * axisDistance);
        return point;
    }

    public static Vector InsideCylinder(float radius, float height)
    {
        float axisDistance = (float)(global::System.Math.Sqrt(GameRandom.NextSingle()) * radius);
        float bottom = -height;
        double heightFraction = GameRandom.NextSingle();
        float theta = (float)RandomUpTo(MathConstants.TwoPi);

        Vector point = default;
        point.X = (float)(global::System.Math.Sin(theta) * axisDistance);
        point.Y = (float)(bottom + (height - bottom) * heightFraction);
        point.Z = (float)(global::System.Math.Cos(theta) * axisDistance);
        return point;
    }

    public static Vector InsideRing(float outerRadius, float innerRadius, float height)
    {
        float axisDistance = (float)(innerRadius + (outerRadius - innerRadius) * global::System.Math.Sqrt(GameRandom.NextSingle()));
        float bottom = -height;
        double heightFraction = GameRandom.NextSingle();
        float theta = (float)RandomUpTo(MathConstants.TwoPi);

        Vector point = default;
        point.X = (float)(global::System.Math.Sin(theta) * axisDistance);
        point.Y = (float)(bottom + (height - bottom) * heightFraction);
        point.Z = (float)(global::System.Math.Cos(theta) * axisDistance);
        return point;
    }

    public static Vector InCone(in Vector direction, float minAngle, float maxAngle)
    {
        float elevation = (float)(RandomUpTo(maxAngle - minAngle) + minAngle);
        Vector point = new Vector((float)global::System.Math.Sin(elevation), 0.0f, (float)global::System.Math.Cos(elevation));

        double spinFraction = GameRandom.NextSingle();
        Matrix3 spin = new Matrix3();
        spin.SetZRotation((float)(spinFraction * MathConstants.TwoPi));
        point = spin * point;

        Vector zAxis = new Vector(0.0f, 0.0f, 1.0f);
        float cosAngle = Vector.Dot(direction, zAxis);
        if (cosAngle < 0.998)
        {
            Quaternion turn = new Quaternion(Vector.Cross(direction, zAxis), (float)global::System.Math.Acos(cosAngle));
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
