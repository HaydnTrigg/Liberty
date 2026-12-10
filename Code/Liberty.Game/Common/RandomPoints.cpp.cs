using static Liberty.Game.Common.RandomPoints_cpp;

namespace Liberty.Game.Common;

public static partial class Globals
{
    public static Vector random_on_unit_sphere()
    {
        float u = RandomPoints_cpp.RandomFraction();
        float v = RandomPoints_cpp.RandomFraction();
        float cosPhi = (float)(u * 2.0 - 1.0);
        if (cosPhi < -1.0)
        {
            cosPhi = -1.0f;
        }
        if (cosPhi > 1.0)
        {
            cosPhi = 1.0f;
        }

        float phi = (float)global::System.Math.Acos(cosPhi);
        float theta = (float)(v * TWO_PI);

        Vector point = default;
        point.X = (float)(global::System.Math.Sin(theta) * global::System.Math.Sin(phi));
        point.Y = (float)global::System.Math.Cos(phi);
        point.Z = (float)(global::System.Math.Cos(theta) * global::System.Math.Sin(phi));
        return point;
    }

    public static Vector random_inside_sphere(float radius)
    {
        float r = (float)(global::System.Math.Pow(RandomPoints_cpp.RandomFraction(), 1.0 / 3.0) * radius);
        float cosPhi = (float)(RandomUpTo(2.0) - 1.0);
        float sinPhiR = (float)(global::System.Math.Sin(global::System.Math.Acos(cosPhi)) * r);
        float theta = (float)RandomUpTo(TWO_PI);

        Vector point = default;
        point.X = (float)(global::System.Math.Sin(theta) * sinPhiR);
        point.Y = cosPhi * r;
        point.Z = (float)(global::System.Math.Cos(theta) * sinPhiR);
        return point;
    }

    public static Vector random_inside_cylinder(float radius, float height)
    {
        float r = (float)(global::System.Math.Sqrt(RandomPoints_cpp.RandomFraction()) * radius);
        float bottom = -height;
        double t = RandomPoints_cpp.RandomFraction();
        float theta = (float)RandomUpTo(TWO_PI);

        Vector point = default;
        point.X = (float)(global::System.Math.Sin(theta) * r);
        point.Y = (float)(bottom + (height - bottom) * t);
        point.Z = (float)(global::System.Math.Cos(theta) * r);
        return point;
    }

    public static Vector random_inside_ring(float outer_radius, float inner_radius, float height)
    {
        float r = (float)(inner_radius + (outer_radius - inner_radius) * global::System.Math.Sqrt(RandomPoints_cpp.RandomFraction()));
        float bottom = -height;
        double t = RandomPoints_cpp.RandomFraction();
        float theta = (float)RandomUpTo(TWO_PI);

        Vector point = default;
        point.X = (float)(global::System.Math.Sin(theta) * r);
        point.Y = (float)(bottom + (height - bottom) * t);
        point.Z = (float)(global::System.Math.Cos(theta) * r);
        return point;
    }

    public static Vector random_inside_box(float x, float y, float z)
    {
        Vector point = default;
        point.X = CRuntime.rand() * x / 32768.0f;
        point.Y = CRuntime.rand() * y / 32768.0f;
        point.Z = CRuntime.rand() * z / 32768.0f;
        return point;
    }

    public static Vector random_inside_ellipsoid(float x, float y, float z)
    {
        float rx = (float)(global::System.Math.Pow(RandomPoints_cpp.RandomFraction(), 1.0 / 3.0) * x);
        float ry = (float)(global::System.Math.Pow(RandomPoints_cpp.RandomFraction(), 1.0 / 3.0) * y);
        float rz = (float)(global::System.Math.Pow(RandomPoints_cpp.RandomFraction(), 1.0 / 3.0) * z);
        float cosPhi = (float)(RandomUpTo(2.0) - 1.0);
        float sinPhi = (float)global::System.Math.Sin(global::System.Math.Acos(cosPhi));
        float theta = (float)RandomUpTo(TWO_PI);

        Vector point = default;
        point.X = (float)(global::System.Math.Sin(theta) * (sinPhi * rx));
        point.Y = cosPhi * ry;
        point.Z = (float)(global::System.Math.Cos(theta) * (sinPhi * rz));
        return point;
    }

    public static Vector random_sphere_constrained(in Vector direction, float angle)
    {
        Vector up = new Vector(0.0f, 0.0f, 1.0f);
        float q_angle = (float)global::System.Math.Acos(Vector.Dot(direction, up));
        Vector q_axis = Vector.Cross(direction, up);
        Quaternion q = new Quaternion(q_axis, q_angle);
        float minZ = (float)(-global::System.Math.Sin(angle));
        float z = (float)(RandomUpTo(1.0f - minZ) + minZ);
        float theta = (float)RandomUpTo(TWO_PI);
        float latitude = (float)global::System.Math.Asin(z);
        Vector point = new Vector((float)(global::System.Math.Cos(theta) * global::System.Math.Cos(latitude)), (float)(global::System.Math.Sin(theta) * global::System.Math.Cos(latitude)), z);
        return Matrix3.TransposeMultiply(new Matrix3(q), point);
    }

    public static Vector random_sphere_constrained_2(in Vector direction, float min_angle, float max_angle)
    {
        float elevation = (float)(RandomUpTo(max_angle - min_angle) + min_angle);
        Vector point = new Vector((float)global::System.Math.Sin(elevation), 0.0f, (float)global::System.Math.Cos(elevation));

        double t = RandomPoints_cpp.RandomFraction();
        Matrix3 spin = new Matrix3();
        spin.SetZRotation((float)(t * TWO_PI));
        point = spin * point;

        Vector up = new Vector(0.0f, 0.0f, 1.0f);
        float cosAngle = Vector.Dot(direction, up);
        if (cosAngle < 0.998)
        {
            Quaternion q = new Quaternion(Vector.Cross(direction, up), (float)global::System.Math.Acos(cosAngle));
            return Matrix3.TransposeMultiply(new Matrix3(q), point);
        }
        return point;
    }
}

internal static partial class RandomPoints_cpp
{
    internal static float RandomFraction()
    {
        return CRuntime.rand() / 32768.0f;
    }

    internal static double RandomUpTo(double scale)
    {
        return RandomFraction() * scale;
    }

    internal const double TWO_PI = 2.0 * MathConstants.Pi;
}
