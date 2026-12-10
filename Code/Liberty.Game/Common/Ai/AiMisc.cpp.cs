
namespace Liberty.Game.Common;
using static Liberty.Game.Common.AiMisc_cpp;

public static partial class Globals
{
    public static int intersect_sphere(in Vector origin, in Vector dir, in Vector center, float radius, ref float t)
    {
        Vector diff = center - origin;
        float b = Vector.Dot(diff, dir);
        float disc = b * b - diff.MagnitudeSquared() + radius * radius;
        if (disc >= 0.0f)
        {
            float root = global::System.MathF.Sqrt(disc);
            float t0 = b - root;
            float t1 = b + root;
            if (t0 < 0.0f)
            {
                if (t1 >= 0.0f)
                {
                    if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref t))
                    {
                        t = t1;
                    }
                    return 1;
                }
            }
            else if (t1 < 0.0f)
            {
                if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref t))
                {
                    t = t0;
                }
                return 1;
            }
            else
            {
                if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref t))
                {
                    t = t0 < t1 ? t0 : t1;
                }
                return 1;
            }
        }
        return 0;
    }

    public static int intersect_box(in Vector origin, in Vector dir, in Transform xform, in BoxExtents extents, ref Vector hit, ref bool inside)
    {
        Box3 box = new Box3(xform, extents);

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref inside))
        {
            inside = false;
        }

        Vector diff = origin - box.center;
        global::System.Span<float> dir_dot_axis = stackalloc float[3];
        global::System.Span<float> abs_dir_dot_axis = stackalloc float[3];
        for (int i = 0; i < 3; i++)
        {
            dir_dot_axis[i] = Vector.Dot(dir, box.axis[i]);
            abs_dir_dot_axis[i] = global::System.MathF.Abs(dir_dot_axis[i]);
            float diff_dot_axis = Vector.Dot(diff, box.axis[i]);
            if (global::System.MathF.Abs(diff_dot_axis) > box.extent[i] && diff_dot_axis * dir_dot_axis[i] >= 0.0f)
            {
                return 0;
            }
        }

        Vector dir_x_diff = Vector.Cross(dir, diff);

        if (global::System.MathF.Abs(Vector.Dot(dir_x_diff, box.axis[0])) > box.extent[1] * abs_dir_dot_axis[2] + box.extent[2] * abs_dir_dot_axis[1])
        {
            return 0;
        }
        if (global::System.MathF.Abs(Vector.Dot(dir_x_diff, box.axis[1])) > box.extent[0] * abs_dir_dot_axis[2] + box.extent[2] * abs_dir_dot_axis[0])
        {
            return 0;
        }
        if (global::System.MathF.Abs(Vector.Dot(dir_x_diff, box.axis[2])) > box.extent[1] * abs_dir_dot_axis[0] + box.extent[0] * abs_dir_dot_axis[1])
        {
            return 0;
        }

        int quantity = 0;
        global::System.Span<Vector> points = stackalloc Vector[2];
        find_intersection(origin, dir, box, ref quantity, points);
        if (quantity == 1)
        {
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref inside))
            {
                inside = true;
            }
            hit = points[0];
            return 1;
        }

        Vector d0 = points[0] - origin;
        Vector d1 = points[1] - origin;
        hit = d0.MagnitudeSquared() < d1.MagnitudeSquared() ? points[0] : points[1];
        return 1;
    }

    public static int boxes_collide(in Transform a, in BoxExtents box_a, in Transform b, in BoxExtents box_b)
    {
        Box3 box0 = new Box3(a, box_a);
        Box3 box1 = new Box3(b, box_b);
        return test_intersection(box0, box1);
    }

    public static int intersect_capsule(in Vector origin, in Vector dir, PathfindManager.Capsule capsule, ref Vector hit)
    {
        global::System.Span<float> t = stackalloc float[2];
        int count = find(origin, dir, capsule, t);
        int quantity = 0;
        global::System.Span<Vector> points = stackalloc Vector[2];
        for (int i = 0; i < count; i++)
        {
            if (t[i] >= 0.0f)
            {
                points[quantity++] = t[i] * dir + origin;
            }
        }
        hit = points[0];
        return quantity > 0 ? 1 : 0;
    }

    public static int in_capsule(in Vector point, PathfindManager.Capsule capsule)
    {
        Vector diff = point - capsule.axis.start;
        float t = Vector.Dot(diff, capsule.axis.delta);
        if (t > 0.0f)
        {
            float sqr_length = capsule.axis.delta.MagnitudeSquared();
            if (t >= sqr_length)
            {
                diff -= capsule.axis.delta;
            }
            else
            {
                t /= sqr_length;
                diff -= t * capsule.axis.delta;
            }
        }
        return diff.MagnitudeSquared() <= capsule.radius * capsule.radius ? 1 : 0;
    }
}

internal static partial class AiMisc_cpp
{
    public partial class Box3
    {
        public Box3(in Transform xform, in BoxExtents extents)
        {
            center = xform.Translation;
            axis[0] = xform.Orientation.GetI();
            axis[1] = xform.Orientation.GetJ();
            axis[2] = xform.Orientation.GetK();
            extent[0] = global::System.MathF.Abs(extents.x1 - extents.x0) * 0.5f;
            extent[1] = global::System.MathF.Abs(extents.y1 - extents.y0) * 0.5f;
            extent[2] = global::System.MathF.Abs(extents.z1 - extents.z0) * 0.5f;
            Vector lo = new Vector(extents.x0, extents.y0, extents.z0);
            center = xform.RotateTranslate(lo + new Vector(extent[0], extent[1], extent[2]));
        }

        public Vector center;
        public Vector[] axis = new Vector[3];
        public float[] extent = new float[3];
    }

    internal static bool clip(float denom, float numer, ref float t0, ref float t1)
    {
        if (denom > 0.0f)
        {
            if (numer > denom * t1)
            {
                return false;
            }
            if (numer > denom * t0)
            {
                t0 = numer / denom;
            }
            return true;
        }
        if (denom < 0.0f)
        {
            if (numer > denom * t0)
            {
                return false;
            }
            if (numer > denom * t1)
            {
                t1 = numer / denom;
            }
            return true;
        }
        return numer <= 0.0f;
    }

    internal static bool find_intersection(in Vector origin, in Vector dir, global::System.ReadOnlySpan<float> extent, ref float t0, ref float t1)
    {
        float save_t0 = t0;
        float save_t1 = t1;

        bool not_entirely_clipped =
            clip(+dir.X, -origin.X - extent[0], ref t0, ref t1) &&
            clip(-dir.X, +origin.X - extent[0], ref t0, ref t1) &&
            clip(+dir.Y, -origin.Y - extent[1], ref t0, ref t1) &&
            clip(-dir.Y, +origin.Y - extent[1], ref t0, ref t1) &&
            clip(+dir.Z, -origin.Z - extent[2], ref t0, ref t1) &&
            clip(-dir.Z, +origin.Z - extent[2], ref t0, ref t1);

        return not_entirely_clipped && (t0 != save_t0 || t1 != save_t1);
    }

    internal static bool find_intersection(in Vector origin, in Vector dir, Box3 box, ref int quantity, global::System.Span<Vector> points)
    {
        Vector diff = origin - box.center;
        Vector box_origin = new Vector(Vector.Dot(diff, box.axis[0]), Vector.Dot(diff, box.axis[1]),
            Vector.Dot(diff, box.axis[2]));
        Vector box_dir = new Vector(Vector.Dot(dir, box.axis[0]), Vector.Dot(dir, box.axis[1]), Vector.Dot(dir, box.axis[2]));

        float t0 = 0.0f;
        float t1 = float.MaxValue;
        bool intersects = find_intersection(box_origin, box_dir, box.extent, ref t0, ref t1);

        if (intersects)
        {
            if (t0 > 0.0f)
            {
                quantity = 2;
                points[0] = t0 * dir + origin;
                points[1] = t1 * dir + origin;
            }
            else
            {
                quantity = 1;
                points[0] = t1 * dir + origin;
            }
        }
        else
        {
            quantity = 0;
        }
        return intersects;
    }

    internal static int test_intersection(Box3 box0, Box3 box1)
    {
        Vector[] a = box0.axis;
        Vector[] b = box1.axis;
        float[] ea = box0.extent;
        float[] eb = box1.extent;

        Vector d = box1.center - box0.center;

        float[][] c = Arrays.Jagged<float>(3, 3);
        float[][] abs_c = Arrays.Jagged<float>(3, 3);
        global::System.Span<float> ad = stackalloc float[3];
        float r0, r1, r;

        for (int i = 0; i < 3; i++)
        {
            c[i][0] = Vector.Dot(a[i], b[0]);
            c[i][1] = Vector.Dot(a[i], b[1]);
            c[i][2] = Vector.Dot(a[i], b[2]);
            ad[i] = Vector.Dot(a[i], d);
            abs_c[i][0] = global::System.MathF.Abs(c[i][0]);
            abs_c[i][1] = global::System.MathF.Abs(c[i][1]);
            abs_c[i][2] = global::System.MathF.Abs(c[i][2]);
            r = global::System.MathF.Abs(ad[i]);
            r1 = eb[0] * abs_c[i][0] + eb[1] * abs_c[i][1] + eb[2] * abs_c[i][2];
            if (r > ea[i] + r1)
            {
                return 0;
            }
        }

        for (int j = 0; j < 3; j++)
        {
            r = global::System.MathF.Abs(Vector.Dot(b[j], d));
            r0 = ea[0] * abs_c[0][j] + ea[1] * abs_c[1][j] + ea[2] * abs_c[2][j];
            if (r > r0 + eb[j])
            {
                return 0;
            }
        }

        r = global::System.MathF.Abs(ad[2] * c[1][0] - ad[1] * c[2][0]);
        r0 = ea[1] * abs_c[2][0] + ea[2] * abs_c[1][0];
        r1 = eb[1] * abs_c[0][2] + eb[2] * abs_c[0][1];
        if (r > r0 + r1)
        {
            return 0;
        }

        r = global::System.MathF.Abs(ad[2] * c[1][1] - ad[1] * c[2][1]);
        r0 = ea[1] * abs_c[2][1] + ea[2] * abs_c[1][1];
        r1 = eb[0] * abs_c[0][2] + eb[2] * abs_c[0][0];
        if (r > r0 + r1)
        {
            return 0;
        }

        r = global::System.MathF.Abs(ad[2] * c[1][2] - ad[1] * c[2][2]);
        r0 = ea[1] * abs_c[2][2] + ea[2] * abs_c[1][2];
        r1 = eb[0] * abs_c[0][1] + eb[1] * abs_c[0][0];
        if (r > r0 + r1)
        {
            return 0;
        }

        r = global::System.MathF.Abs(ad[0] * c[2][0] - ad[2] * c[0][0]);
        r0 = ea[0] * abs_c[2][0] + ea[2] * abs_c[0][0];
        r1 = eb[1] * abs_c[1][2] + eb[2] * abs_c[1][1];
        if (r > r0 + r1)
        {
            return 0;
        }

        r = global::System.MathF.Abs(ad[0] * c[2][1] - ad[2] * c[0][1]);
        r0 = ea[0] * abs_c[2][1] + ea[2] * abs_c[0][1];
        r1 = eb[0] * abs_c[1][2] + eb[2] * abs_c[1][0];
        if (r > r0 + r1)
        {
            return 0;
        }

        r = global::System.MathF.Abs(ad[0] * c[2][2] - ad[2] * c[0][2]);
        r0 = ea[0] * abs_c[2][2] + ea[2] * abs_c[0][2];
        r1 = eb[0] * abs_c[1][1] + eb[1] * abs_c[1][0];
        if (r > r0 + r1)
        {
            return 0;
        }

        r = global::System.MathF.Abs(ad[1] * c[0][0] - ad[0] * c[1][0]);
        r0 = ea[0] * abs_c[1][0] + ea[1] * abs_c[0][0];
        r1 = eb[1] * abs_c[2][2] + eb[2] * abs_c[2][1];
        if (r > r0 + r1)
        {
            return 0;
        }

        r = global::System.MathF.Abs(ad[1] * c[0][1] - ad[0] * c[1][1]);
        r0 = ea[0] * abs_c[1][1] + ea[1] * abs_c[0][1];
        r1 = eb[0] * abs_c[2][2] + eb[2] * abs_c[2][0];
        if (r > r0 + r1)
        {
            return 0;
        }

        r = global::System.MathF.Abs(ad[1] * c[0][2] - ad[0] * c[1][2]);
        r0 = ea[0] * abs_c[1][2] + ea[1] * abs_c[0][2];
        r1 = eb[0] * abs_c[2][1] + eb[1] * abs_c[2][0];
        if (r > r0 + r1)
        {
            return 0;
        }

        return 1;
    }

    internal static void generate_orthonormal_basis(ref Vector u, ref Vector v, ref Vector w, bool unit_length_w)
    {
        if (!unit_length_w)
        {
            w.Normalize();
        }

        if (global::System.MathF.Abs(w.X) >= global::System.MathF.Abs(w.Y))
        {
            float inv_length = fast_inv_sqrt(w.X * w.X + w.Z * w.Z);
            u.X = -w.Z * inv_length;
            u.Y = 0.0f;
            u.Z = +w.X * inv_length;
        }
        else
        {
            float inv_length = fast_inv_sqrt(w.Y * w.Y + w.Z * w.Z);
            u.X = 0.0f;
            u.Y = +w.Z * inv_length;
            u.Z = -w.Y * inv_length;
        }

        v = Vector.Cross(w, u);
    }

    internal static int find(in Vector origin, in Vector dir, PathfindManager.Capsule capsule, global::System.Span<float> t)
    {
        Vector u = default, v = default;
        Vector w = capsule.axis.delta;
        float w_length2 = w.MagnitudeSquared();
        float w_length = w_length2 * fast_inv_sqrt(w_length2);
        w.Normalize();
        generate_orthonormal_basis(ref u, ref v, ref w, true);
        Vector d = new Vector(Vector.Dot(u, dir), Vector.Dot(v, dir), Vector.Dot(w, dir));
        float d_length2 = d.MagnitudeSquared();
        float inv_d_length = 1.0f / (d_length2 * fast_inv_sqrt(d_length2));
        Vector diff = origin - capsule.axis.start;
        Vector p = new Vector(Vector.Dot(u, diff), Vector.Dot(v, diff), Vector.Dot(w, diff));
        float radius_sqr = capsule.radius * capsule.radius;

        float root, tt, tmp;

        if (global::System.MathF.Abs(d.Z) >= 0.999999999999)
        {
            tmp = radius_sqr - p.X * p.X - p.Y * p.Y;
            if (tmp >= 0.0f)
            {
                root = global::System.MathF.Sqrt(tmp);
                t[0] = -(p.Z + root) * inv_d_length;
                t[1] = (w_length - p.Z + root) * inv_d_length;
                return 2;
            }
            return 0;
        }

        float a = d.X * d.X + d.Y * d.Y;
        float b = p.X * d.X + p.Y * d.Y;
        float c = p.X * p.X + p.Y * p.Y - radius_sqr;
        float discr = b * b - a * c;
        if (discr < 0.0f)
        {
            return 0;
        }

        int quantity = 0;

        if (discr > 0.0f)
        {
            root = global::System.MathF.Sqrt(discr);
            float inv = 1.0f / a;
            tt = (-b - root) * inv;
            tmp = p.Z + tt * d.Z;
            if (0.0f <= tmp && tmp <= w_length)
            {
                t[quantity++] = tt * inv_d_length;
            }

            tt = (-b + root) * inv;
            tmp = p.Z + tt * d.Z;
            if (0.0f <= tmp && tmp <= w_length)
            {
                t[quantity++] = tt * inv_d_length;
            }

            if (quantity == 2)
            {
                return 2;
            }
        }
        else
        {
            tt = -b / a;
            tmp = p.Z + tt * d.Z;
            if (0.0f <= tmp && tmp <= w_length)
            {
                t[0] = tt * inv_d_length;
                return 1;
            }
        }

        b += p.Z * d.Z;
        c += p.Z * p.Z;
        discr = b * b - c;
        if (discr > 0.0f)
        {
            root = global::System.MathF.Sqrt(discr);
            tt = -b - root;
            tmp = p.Z + tt * d.Z;
            if (tmp <= 0.0f)
            {
                t[quantity++] = tt * inv_d_length;
                if (quantity == 2)
                {
                    return 2;
                }
            }

            tt = -b + root;
            tmp = p.Z + tt * d.Z;
            if (tmp <= 0.0f)
            {
                t[quantity++] = tt * inv_d_length;
                if (quantity == 2)
                {
                    return 2;
                }
            }
        }
        else if (discr == 0.0f)
        {
            tt = -b;
            tmp = p.Z + tt * d.Z;
            if (tmp <= 0.0f)
            {
                t[quantity++] = tt * inv_d_length;
                if (quantity == 2)
                {
                    return 2;
                }
            }
        }

        b -= d.Z * w_length;
        c += w_length * (w_length - 2.0f * p.Z);
        discr = b * b - c;
        if (discr > 0.0f)
        {
            root = global::System.MathF.Sqrt(discr);
            tt = -b - root;
            tmp = p.Z + tt * d.Z;
            if (tmp >= w_length)
            {
                t[quantity++] = tt * inv_d_length;
                if (quantity == 2)
                {
                    return 2;
                }
            }

            tt = -b + root;
            tmp = p.Z + tt * d.Z;
            if (tmp >= w_length)
            {
                t[quantity++] = tt * inv_d_length;
                if (quantity == 2)
                {
                    return 2;
                }
            }
        }
        else if (discr == 0.0f)
        {
            tt = -b;
            tmp = p.Z + tt * d.Z;
            if (tmp >= w_length)
            {
                t[quantity++] = tt * inv_d_length;
                if (quantity == 2)
                {
                    return 2;
                }
            }
        }

        return quantity;
    }
}
