
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Systems_cpp;

public static partial class Universe
{
    public static bool Startup(string? file_name)
    {
        if (StartupCount == 0)
        {
            TheUniverse.clear();
            if (UniverseFileSystem != null)
            {
                UniverseFileSystem.Release();
                UniverseFileSystem = null;
            }

            string path = "";
            string drive;
            string dir;
            string directory;
            GetFileSysPath(ref path, file_name, DALib.Data);
            CRuntime._splitpath(path, out drive, out dir, out _, out _);
            drive = Text.Fit(drive, 4 - 1);
            dir = Text.Fit(dir, CRuntime.MAX_PATH - 1);
            directory = CRuntime._makepath(drive, dir, null, null);
            UniverseFileSystem = OpenFileSystem(directory);

            if (TheUniverse.create(path) == 0)
            {
                COMMON_ERROR("Common/Systems.cpp", 2502, "could not create universe '%s'\n", path);
            }
        }
        StartupCount++;
        return UniverseFileSystem != null;
    }

    public static void Shutdown()
    {
        if (--StartupCount == 0)
        {
            TheUniverse.clear();
            if (UniverseFileSystem != null)
            {
                UniverseFileSystem.Release();
                UniverseFileSystem = null;
            }
        }
    }

    public static void get_filename(ref string path, string? file_name)
    {
        if (UniverseFileSystem != null)
        {
            string dir = Text.Fit(UniverseFileSystem.GetFileName(), CRuntime.MAX_PATH - 1);
            path = CRuntime._makepath(null, dir, file_name, null);
        }
        else
        {
            path = Text.Fit(file_name, CRuntime.MAX_PATH - 1);
        }
    }

    public static uint num_systems()
    {
        return (uint)TheUniverse.systems.size();
    }

    public static Universe.ISystem? get_system(uint id)
    {
        return TheUniverse.get_system(id);
    }

    public static uint get_system_id(string? nickname)
    {
        return TheUniverse.get_system_id(nickname);
    }

    public static Universe.ISystem? GetFirstSystem()
    {
        SystemIterator = TheUniverse.systems.begin();
        return GetNextSystem();
    }

    public static Universe.ISystem? GetNextSystem()
    {
        if (SystemIterator == TheUniverse.systems.end())
        {
            return null;
        }
        Universe.ISystem system = SystemIterator.Value.second;
        ++SystemIterator;
        return system;
    }

    public static uint num_bases()
    {
        return (uint)TheUniverse.bases.size();
    }

    public static Universe.IBase? get_base(uint id)
    {
        return TheUniverse.get_base(id);
    }

    public static uint get_base_id(string? nickname)
    {
        return TheUniverse.get_base_id(nickname);
    }

    public static Universe.IBase? GetFirstBase()
    {
        BaseIterator = TheUniverse.bases.begin();
        return GetNextBase();
    }

    public static Universe.IBase? GetNextBase()
    {
        if (BaseIterator == TheUniverse.bases.end())
        {
            return null;
        }
        Universe.IBase @base = BaseIterator.Value.second;
        ++BaseIterator;
        return @base;
    }

    public static uint get_gate_system(uint gate)
    {
        StdMap<uint, uint>.Iterator it = TheUniverse.gates.find(gate);
        if (it == TheUniverse.gates.end())
        {
            COMMON_WARNING("Common/Systems.cpp", 2605, "get_gate_system(%d) failed", gate);
            return 0;
        }
        return it.Value.second;
    }

    public static Universe.IZone? get_zone(uint id)
    {
        StdMap<uint, ZONE>.Iterator it = TheUniverse.zones.find(id);
        if (it == TheUniverse.zones.end())
        {
            COMMON_WARNING("Common/Systems.cpp", 2616, "get_zone(%d) failed", id);
            return null;
        }
        return it.Value.second;
    }

    public static Universe.IZone? get_zone(uint arg0, string? nickname)
    {
        StdMap<uint, ZONE>.Iterator it = TheUniverse.zones.find(CreateID(nickname));
        if (it == TheUniverse.zones.end())
        {
            COMMON_WARNING("Common/Systems.cpp", 2628, "get_zone(%s) failed", nickname);
            return null;
        }
        return it.Value.second;
    }

    public static Universe.IZone? get_non_const_zone(uint arg0, uint id)
    {
        StdMap<uint, ZONE>.Iterator it = TheUniverse.zones.find(id);
        if (it == TheUniverse.zones.end())
        {
            COMMON_WARNING("Common/Systems.cpp", 2639, "get_non_const_zone(%d) failed", id);
            return null;
        }
        return it.Value.second;
    }

    public static Universe.IZone? get_non_const_zone(uint arg0, string? nickname)
    {
        StdMap<uint, ZONE>.Iterator it = TheUniverse.zones.find(CreateID(nickname));
        if (it == TheUniverse.zones.end())
        {
            COMMON_WARNING("Common/Systems.cpp", 2650, "get_non_const_zone(%s) failed", nickname);
            return null;
        }
        return it.Value.second;
    }

    public static Universe.IZone? first_zone(uint system)
    {
        StdMap<uint, SYSTEM>.Iterator it = TheUniverse.systems.find(system);
        if (it == TheUniverse.systems.end() || it.Value.second.zones.empty())
        {
            return null;
        }
        return it.Value.second.zones.front().zone;
    }

    public static Universe.IZone? next_zone(Universe.IZone? zone)
    {
        if (zone == null)
        {
            return null;
        }
        StdMap<uint, SYSTEM>.Iterator it = TheUniverse.systems.find(zone.get_system());
        if (it == TheUniverse.systems.end())
        {
            return null;
        }

        StdList<ISystem.Zone> zones = it.Value.second.zones;
        for (StdList<ISystem.Zone>.Iterator entry = zones.begin(); entry != zones.end(); ++entry)
        {
            if (entry.Value.zone != null && entry.Value.zone.get_id() == zone.get_id())
            {
                ++entry;
                return entry != zones.end() ? entry.Value.zone : null;
            }
        }
        return null;
    }
}

public static partial class Geometry
{
    public partial class Frustum
    {
        public Geometry.Plane get_plane(int side)
        {
            Vector point = default;
            Vector normal = default;
            switch (side)
            {
                case 0:
                    point = transform.Translation;
                    normal = -transform.Orientation.GetK();
                    break;

                case 1:
                    point = transform.Translation - transform.Orientation.GetK() * farDistance;
                    normal = transform.Orientation.GetK();
                    break;

                case 2:
                    point = transform.Translation;
                    normal = Rotate(-transform.Orientation.GetK(), transform.Orientation.GetJ(), horizontalFov * 0.5f - MathConstants.Pi / 2);
                    break;

                case 3:
                    point = transform.Translation;
                    normal = Rotate(-transform.Orientation.GetK(), transform.Orientation.GetJ(), MathConstants.Pi / 2 - horizontalFov * 0.5f);
                    break;

                case 4:
                    point = transform.Translation;
                    normal = Rotate(-transform.Orientation.GetK(), transform.Orientation.GetI(), verticalFov * 0.5f - MathConstants.Pi / 2);
                    break;

                case 5:
                    point = transform.Translation;
                    normal = Rotate(-transform.Orientation.GetK(), transform.Orientation.GetI(), MathConstants.Pi / 2 - verticalFov * 0.5f);
                    break;

                default:
                    point = normal = new Vector(0.0f, 0.0f, 0.0f);
                    break;
            }

            Plane plane = new();
            plane.set(point, normal);
            return plane;
        }
    }
}

public static partial class Globals
{
    public static bool FrustumCull(Geometry.Frustum frustum, Universe.IZone? zone)
    {
        if (zone == null)
        {
            return false;
        }
        if (zone.get_shape() == ZS_ELLIPSOID)
        {
            return FrustumCullEllipsoid(frustum, new ScaledEllipsoid(zone.get_transform(), zone.get_size()));
        }
        return FrustumCullSphere(frustum, new Geometry.Sphere(zone.get_position(), zone.get_radius()));
    }

    public static bool SphereCull(Geometry.Sphere sphere, Universe.IZone? zone)
    {
        if (zone == null)
        {
            return false;
        }

        switch (zone.get_shape())
        {
            case ZS_ELLIPSOID:
                return !(new ScaledEllipsoid(zone.get_transform(), zone.get_size()).GetDistance(sphere.center) < sphere.radius);

            case ZS_BOX:
                return !(new OrientedBox(zone.get_transform(), zone.get_size() * 0.5f).GetDistanceSquared(sphere.center) <
                    sphere.radius * sphere.radius);

            case ZS_CYLINDER:
                {
                    Vector size = zone.get_size();
                    Vector extent = new(size.X, (float)(size.Y * 0.5), size.X);
                    return !(new OrientedBox(zone.get_transform(), extent).GetDistanceSquared(sphere.center) < sphere.radius * sphere.radius);
                }

            default:
                {
                    ref readonly Vector center = ref zone.get_position();
                    float dx = sphere.center.X - center.X;
                    float dy = sphere.center.Y - center.Y;
                    float dz = sphere.center.Z - center.Z;
                    float reach = zone.get_radius() + sphere.radius;
                    return !(dx * dx + dz * dz + dy * dy < reach * reach);
                }
        }
    }
}

internal static partial class Systems_cpp
{
    internal const uint ZONE_DENSITY = 0x7FC0;
    internal const uint ZONE_FOG = 0x18000;
    internal const uint ZONE_DAMAGE = 0x40000;
    internal const uint ZONE_DRAG = 0x80000;
    internal const uint ZONE_INTERFERENCE = 0x100000;
    internal const uint ZONE_SPACEDUST = 0x200000;
    internal const uint ZONE_MUSIC = 0x400000;
    internal const uint TYPE_JUMP_GATE = 0x40;
    internal const uint TYPE_AIRLOCK_GATE = 0x400;
    internal const uint TYPE_JUMP_HOLE = 0x800;
    internal const uint ID_MASK = 0x3FFFFFFF;
    internal const float EPSILON = 0.0001f;
    internal const float FAR_AWAY = 1e10f;
    internal const int EDGE_STEPS = 5;
    internal static readonly string? ZONE_UNSUPPORTED = "PCI - zone type not supported!\n";

    public partial class Segment
    {
        public Segment(in Vector segmentStart, in Vector segmentEnd)
        {
            start = segmentStart;
            end = segmentEnd;
        }

        public Vector start;
        public Vector end;
    }

    public partial class Ellipsoid
    {
        public Transform xform = Transform.Identity;
        public Vector radii;
    }

    public partial class Box
    {
        public Transform xform = Transform.Identity;
        public Vector size;
    }

    public partial class Cylinder
    {
        public Transform xform = Transform.Identity;
        public float radius;
        public float height;
    }

    public partial class Ring
    {
        public Transform xform = Transform.Identity;
        public float outer;
        public float inner;
        public float height;
    }

    public partial class OrientedBox
    {
        public OrientedBox(in Transform boxTransform, in Vector boxExtent)
        {
            xform = boxTransform;
            extent = boxExtent;
        }

        public bool ClosestPoint(in Vector point, ref Vector closest)
        {
            bool outside = false;

            float dx = global::System.MathF.Abs(point.X) - extent.X;
            if (dx >= 0.0f)
            {
                closest.X = (float)global::System.Math.CopySign((double)extent.X, (double)point.X);
                outside = true;
            }
            else
            {
                closest.X = point.X;
            }

            float dy = global::System.MathF.Abs(point.Y) - extent.Y;
            if (dy >= 0.0f)
            {
                closest.Y = (float)global::System.Math.CopySign((double)extent.Y, (double)point.Y);
                outside = true;
            }
            else
            {
                closest.Y = point.Y;
            }

            float dz = global::System.MathF.Abs(point.Z) - extent.Z;
            if (dz >= 0.0f)
            {
                closest.Z = (float)global::System.Math.CopySign((double)extent.Z, (double)point.Z);
                outside = true;
            }
            else
            {
                closest.Z = point.Z;
            }

            if (!outside)
            {
                if (dx >= dy)
                {
                    if (dx >= dz)
                    {
                        closest.X = (float)global::System.Math.CopySign((double)extent.X, (double)point.X);
                    }
                    else
                    {
                        closest.Z = (float)global::System.Math.CopySign((double)extent.Z, (double)point.Z);
                    }
                }
                else if (dy >= dz)
                {
                    closest.Y = (float)global::System.Math.CopySign((double)extent.Y, (double)point.Y);
                }
                else
                {
                    closest.Z = (float)global::System.Math.CopySign((double)extent.Z, (double)point.Z);
                }
            }
            return outside;
        }

        public Vector GetClosestPoint(in Vector point)
        {
            Vector local = Matrix3.TransposeMultiply(xform.Orientation, point - xform.Translation);
            Vector closest = default;
            ClosestPoint(local, ref closest);
            return xform * closest;
        }

        public float GetDistanceSquared(in Vector point)
        {
            Vector local = Matrix3.TransposeMultiply(xform.Orientation, point - xform.Translation);
            Vector closest = default;
            bool outside = ClosestPoint(local, ref closest);
            float distance = (local - closest).MagnitudeSquared();
            return outside ? distance : -distance;
        }

        public Transform xform = Transform.Identity;
        public Vector extent;
    }

    public partial class ScaledEllipsoid
    {
        public ScaledEllipsoid(in Transform ellipsoidTransform, in Vector ellipsoidRadii)
        {
            xform = ellipsoidTransform;
            SetRadii(ellipsoidRadii);
        }

        public void SetRadii(in Vector ellipsoidRadii)
        {
            scaled = xform.Orientation;
            radii = ellipsoidRadii;
            global::System.Span<float> scales = [radii.X * radii.X, radii.Y * radii.Y, radii.Z * radii.Z];
            for (int column = 0; column < 3; column++)
            {
                for (int row = 0; row < 3; row++)
                {
                    scaled[row, column] *= scales[column];
                }
            }
        }

        public float GetMinRadius()
        {
            if (radii.X < radii.Y)
            {
                return radii.X < radii.Z ? radii.X : radii.Z;
            }
            return radii.Y < radii.Z ? radii.Y : radii.Z;
        }

        public float GetRadius(in Vector direction)
        {
            double x2 = radii.X * radii.X;
            double y2 = radii.Y * radii.Y;
            double z2 = radii.Z * radii.Z;
            double a = direction.X * direction.X * z2 * y2;
            double b = direction.Z * direction.Z * y2 * x2;
            double c = direction.Y * direction.Y * z2 * x2;
            double denominator = a + b + c;
            double numerator = denominator * (x2 * (y2 * z2));
            if (numerator > 0.0001)
            {
                return (float)(global::System.Math.Sqrt(numerator) / denominator);
            }
            return 0.0f;
        }

        public float GetDistance(in Vector point)
        {
            Vector offset = point - xform.Translation;
            float distance = offset.Magnitude();
            if (distance < 0.0001)
            {
                return -GetMinRadius();
            }
            offset *= (float)(1.0 / distance);
            offset = Matrix3.TransposeMultiply(xform.Orientation, offset);
            return distance - GetRadius(offset);
        }

        public int Classify(Geometry.Plane plane)
        {
            Vector reach = scaled.Transpose() * plane.normal;
            float distance = Vector.Dot(xform.Translation, plane.normal) - plane.offset;
            if (distance * distance >= Vector.Dot(reach, plane.normal))
            {
                return distance < 0.0f ? 2 : 1;
            }
            return 0;
        }

        public Transform xform = Transform.Identity;
        public Vector radii;
        public Matrix3 scaled;
    }

    internal static bool Intersect(Geometry.Sphere sphere, Segment segment, ref Vector point)
    {
        Vector direction = segment.end - segment.start;
        Vector relative = segment.start - sphere.center;
        float a = direction.MagnitudeSquared();
        float b = Vector.Dot(relative, direction);
        float discriminant = b * b - (relative.MagnitudeSquared() - sphere.radius * sphere.radius) * a;
        if (discriminant > 0.0)
        {
            float root = global::System.MathF.Sqrt(discriminant);
            float inverse = (float)(1.0 / a);
            float t0 = (-b - root) * inverse;
            float t1 = (root - b) * inverse;
            if (t0 > 1.0 || t1 < 0.0)
            {
                return false;
            }
            point = segment.start + direction * (t0 >= 0.0f ? t0 : t1);
            return true;
        }
        if (discriminant == 0.0)
        {
            float t = -(b / a);
            if (t >= 0.0 && t <= 1.0)
            {
                point = segment.start + direction * t;
                return true;
            }
        }
        return false;
    }

    internal static bool Intersect(Ellipsoid ellipsoid, Segment segment, ref Vector point)
    {
        Vector start = Matrix3.TransposeMultiply(ellipsoid.xform.Orientation, segment.start - ellipsoid.xform.Translation);
        Vector end = Matrix3.TransposeMultiply(ellipsoid.xform.Orientation, segment.end - ellipsoid.xform.Translation);
        ref readonly Vector radii = ref ellipsoid.radii;
        Segment unitSegment = new(new Vector(start.X * (1.0f / radii.X), start.Y * (1.0f / radii.Y), start.Z * (1.0f / radii.Z)),
            new Vector(end.X * (1.0f / radii.X), end.Y * (1.0f / radii.Y), end.Z * (1.0f / radii.Z)));

        if (!Intersect(new Geometry.Sphere(new Vector(0.0f, 0.0f, 0.0f), 1.0f), unitSegment, ref point))
        {
            return false;
        }
        point = new Vector(point.X * radii.X, point.Y * radii.Y, point.Z * radii.Z);
        point = ellipsoid.xform.Orientation * point;
        point = ellipsoid.xform.Translation + point;
        return true;
    }

    internal static void IntersectCylinderSide(in Vector start, in Vector end, float radius, float half, ref float nearest)
    {
        float dx = end.X - start.X;
        float dz = end.Z - start.Z;
        float a = dz * dz + dx * dx;
        float b = (start.Z * dz + start.X * dx) * 2.0f;
        float discriminant = b * b - (start.Z * start.Z + start.X * start.X - radius * radius) * a * 4.0f;
        float dy = end.Y - start.Y;
        if (discriminant > 0.0f)
        {
            float root = global::System.MathF.Sqrt(discriminant);
            float t0 = (-b - root) / (a + a);
            float t1 = (root - b) / (a + a);
            if (t0 >= 0.0 && t0 <= nearest && global::System.Math.Abs((double)(dy * t0 + start.Y)) <= half)
            {
                nearest = t1 >= 0.0 && t1 <= t0 && global::System.Math.Abs((double)(t1 * dy + start.Y)) <= half ? t1 : t0;
            }
            else if (t1 >= 0.0 && t1 <= nearest && global::System.Math.Abs((double)(dy * t1 + start.Y)) <= half)
            {
                nearest = t1;
            }
        }
        else if (discriminant == 0.0f)
        {
            float t = -b / (a + a);
            if (t >= 0.0 && t <= nearest && global::System.Math.Abs((double)(dy * t + start.Y)) <= half)
            {
                nearest = t;
            }
        }
    }

    internal static void IntersectCap(in Vector start, in Vector end, in Vector direction, float capY, float outer2, float inner2, ref float nearest)
    {
        float d = capY - start.Y;
        if (!((direction.Y > 0.0f && d > 0.0f) || (direction.Y < 0.0f && d < 0.0f)))
        {
            return;
        }
        float t = d / direction.Y;
        if (t > 0.0f && t < nearest)
        {
            Vector p = start + t * (end - start);
            float r2 = p.X * p.X + p.Z * p.Z;
            if (r2 < outer2 && r2 > inner2)
            {
                nearest = t;
            }
        }
    }

    internal static bool Intersect(Cylinder cylinder, Segment segment, ref Vector point)
    {
        Vector start = Matrix3.TransposeMultiply(cylinder.xform.Orientation, segment.start - cylinder.xform.Translation);
        Vector end = Matrix3.TransposeMultiply(cylinder.xform.Orientation, segment.end - cylinder.xform.Translation);
        float half = (float)(cylinder.height * 0.5);
        float nearest = 2.0f;

        IntersectCylinderSide(start, end, cylinder.radius, half, ref nearest);

        Vector direction = Matrix3.TransposeMultiply(cylinder.xform.Orientation, segment.end - segment.start);
        float radius2 = cylinder.radius * cylinder.radius;
        IntersectCap(start, end, direction, -half, radius2, -1.0f, ref nearest);
        IntersectCap(start, end, direction, half, radius2, -1.0f, ref nearest);

        if (nearest >= 0.0f && nearest <= 1.0)
        {
            point = segment.start + nearest * (segment.end - segment.start);
            return true;
        }
        return false;
    }

    internal static bool Intersect(Ring ring, Segment segment, ref Vector point)
    {
        Vector start = Matrix3.TransposeMultiply(ring.xform.Orientation, segment.start - ring.xform.Translation);
        Vector end = Matrix3.TransposeMultiply(ring.xform.Orientation, segment.end - ring.xform.Translation);
        float half = (float)(ring.height * 0.5);
        float nearest = 2.0f;

        IntersectCylinderSide(start, end, ring.outer, half, ref nearest);
        IntersectCylinderSide(start, end, ring.inner, half, ref nearest);

        Vector direction = Matrix3.TransposeMultiply(ring.xform.Orientation, segment.end - segment.start);
        float outer2 = ring.outer * ring.outer;
        float inner2 = ring.inner * ring.inner;
        IntersectCap(start, end, direction, -half, outer2, inner2, ref nearest);
        IntersectCap(start, end, direction, half, outer2, inner2, ref nearest);

        if (nearest >= 0.0f && nearest <= 1.0)
        {
            point = segment.start + (segment.end - segment.start) * nearest;
            return true;
        }
        return false;
    }

    internal static void IntersectBoxFace(in Vector start, in Vector end, in Vector direction, global::System.ReadOnlySpan<float> half, int axis, ref float nearest)
    {
        global::System.Span<float> s = stackalloc float[3];
        start.CopyTo(s);
        global::System.Span<float> dir = stackalloc float[3];
        direction.CopyTo(dir);
        float d;
        if (dir[axis] > 0.0f)
        {
            d = -half[axis] - s[axis];
            if (!(d > 0.0f))
            {
                return;
            }
        }
        else if (dir[axis] < 0.0f)
        {
            d = half[axis] - s[axis];
            if (!(d < 0.0f))
            {
                return;
            }
        }
        else
        {
            return;
        }

        float t = d / dir[axis];
        if (t < nearest)
        {
            Vector hit = start + (end - start) * t;
            global::System.Span<float> h = stackalloc float[3];
            hit.CopyTo(h);
            int u = (axis + 1) % 3;
            int v = (axis + 2) % 3;
            if (global::System.Math.Abs((double)h[u]) < half[u] && global::System.Math.Abs((double)h[v]) < half[v])
            {
                nearest = t;
            }
        }
    }

    internal static bool Intersect(Box box, Segment segment, ref Vector point)
    {
        Vector start = Matrix3.TransposeMultiply(box.xform.Orientation, segment.start - box.xform.Translation);
        Vector end = Matrix3.TransposeMultiply(box.xform.Orientation, segment.end - box.xform.Translation);
        global::System.Span<float> half = [(float)(box.size.X * 0.5), (float)(box.size.Y * 0.5),
            (float)(box.size.Z * 0.5)];
        if (global::System.Math.Abs((double)start.X) < half[0] && global::System.Math.Abs((double)start.Y) < half[1] &&
            global::System.Math.Abs((double)start.Z) < half[2])
        {
            point = segment.start;
            return true;
        }

        Vector direction = Matrix3.TransposeMultiply(box.xform.Orientation, segment.end - segment.start);
        float nearest = 2.0f;
        for (int axis = 0; axis < 3; axis++)
        {
            IntersectBoxFace(start, end, direction, half, axis, ref nearest);
        }

        if (nearest <= 1.0)
        {
            point = segment.start + (segment.end - segment.start) * nearest;
            return true;
        }
        return false;
    }

    internal static float Diagonal(float x, float y, float z)
    {
        return global::System.MathF.Sqrt(x * x + y * y + z * z);
    }

    internal static float CylinderBoundingRadius(double radius, double height)
    {
        return (float)global::System.Math.Sqrt(radius * radius + height * height * 0.25);
    }

    internal static bool Normalize(ref Vector v)
    {
        float length = v.Magnitude();
        if (length < EPSILON)
        {
            return false;
        }
        v *= (float)(1.0 / length);
        return true;
    }

    internal static Vector Rotate(in Vector v, in Vector axis, float angle)
    {
        Quaternion q = new(axis, angle);
        Vector qv = new(q.X, q.Y, q.Z);
        return (q.W * q.W * 2.0f - 1.0f) * v + (Vector.Dot(qv, v) * 2.0f) * qv - (q.W * 2.0f) * Vector.Cross(v, qv);
    }

    internal static bool FrustumCullSphere(Geometry.Frustum frustum, Geometry.Sphere sphere)
    {
        for (int side = 0; side < 6; side++)
        {
            if (frustum.get_plane(side).classify(sphere.center, sphere.radius) == 2)
            {
                return true;
            }
        }
        return false;
    }

    internal static bool FrustumCullEllipsoid(Geometry.Frustum frustum, ScaledEllipsoid ellipsoid)
    {
        global::System.Span<int> sides = stackalloc int[6];
        for (int side = 0; side < 6; side++)
        {
            sides[side] = ellipsoid.Classify(frustum.get_plane(side));
            if (sides[side] == 2)
            {
                return true;
            }
        }
        if (sides[1] != 0)
        {
            return false;
        }

        int cut = (sides[2] == 0 ? 1 : 0) + ((sides[3] == 0 ? 1 : 0) + ((sides[4] == 0 ? 1 : 0) + (sides[5] == 0 ? 1 : 0) * 2) * 2) * 2;
        float depth = frustum.farDistance;
        Vector back = -frustum.transform.Orientation.GetK();
        Geometry.Plane plane = new();

        if ((cut & 3) == 1 || (cut & 3) == 2)
        {
            float half = (float)(global::System.Math.Tan(frustum.horizontalFov * 0.5) * frustum.farDistance);
            Vector edge = frustum.transform.Translation + back * depth;
            float angle;
            if ((cut & 1) != 0)
            {
                edge += frustum.transform.Orientation.GetI() * -half;
                angle = (float)((frustum.horizontalFov + MathConstants.Pi) * -0.5);
            }
            else
            {
                edge += frustum.transform.Orientation.GetI() * half;
                angle = (float)((frustum.horizontalFov + MathConstants.Pi) * 0.5);
            }
            for (int step = 1; step < EDGE_STEPS; step++)
            {
                float turn = step * angle / EDGE_STEPS;
                plane.set(edge, new Vector(global::System.MathF.Sin(turn), 0.0f, -global::System.MathF.Cos(turn)));
                if (ellipsoid.Classify(plane) == 1)
                {
                    return true;
                }
            }
        }

        if ((cut & 12) == 4 || (cut & 12) == 8)
        {
            float half = (float)(global::System.Math.Tan(frustum.verticalFov * 0.5) * frustum.farDistance);
            Vector edge = frustum.transform.Translation + back * depth;
            float angle;
            if ((cut & 4) != 0)
            {
                edge += frustum.transform.Orientation.GetJ() * half;
                angle = (float)((frustum.verticalFov + MathConstants.Pi) * 0.5);
            }
            else
            {
                edge += frustum.transform.Orientation.GetJ() * -half;
                angle = (float)((frustum.verticalFov + MathConstants.Pi) * -0.5);
            }
            for (int step = 1; step < EDGE_STEPS; step++)
            {
                float turn = step * angle / EDGE_STEPS;
                plane.set(edge, new Vector(0.0f, global::System.MathF.Sin(turn), -global::System.MathF.Cos(turn)));
                if (ellipsoid.Classify(plane) == 1)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public partial class ZONE : Universe.IZone
    {
        public ZONE()
        {
            size = new Vector(0.0f, 0.0f, 0.0f);
            fogColor = new Vector(1.0f, 1.0f, 1.0f);
            system.id = 0;
        }

        protected virtual void Destruct()
        {
            if (mesh != -1)
            {
                DALib.Engine.ReleaseArchetype(mesh);
                mesh = -1;
            }
        }

        public void Delete() => Destruct();

        public ID_String id = new();
        public ID_String system = new();
        public Transform xform = Transform.Identity;
        public ZoneShape shape = ZS_NONE;
        public uint properties = 0;
        public Vector size;
        public int mesh = -1;
        public float edgeFraction = 0.0f;
        public int changesFlight = -1;
        public float dragModifier = 1.0f;
        public float damage = 0.0f;
        public float interference = 0.0f;
        public float boundingRadius = -1.0f;
        public ID_String music = new();
        public CacheString spacedust = new();
        public int spacedustMaxParticles = 0;
        public Vector fogColor;
        public CmnAsteroid.LootableZone? lootable;
        public bool pathLabel = false;
        public weighted_vector<uint> population = new();
        public byte visit = 0x20;
        public uint idsName = 0;
        public uint idsInfo = 0;
    }

    public partial class SYSTEM : Universe.ISystem, CommReferrable
    {
        public SYSTEM()
        {
            id.id = 0;
        }

        protected virtual void Destruct()
        {
            if (spatial != null)
            {
                FreeSpatial(spatial);
                spatial = null;
            }
        }

        public void Delete() => Destruct();

        public ID_String id = new();
        public CacheString nickname = new();
        public StdVector<Universe.ISystem.Connection> connections = new(() => new Universe.ISystem.Connection());
        public byte visit = 0;
        public uint stridName = 0;
        public uint idsInfo = 0;
        public CacheString file = new();
        public Vector pos = new(0.0f, 0.0f, 0.0f);
        public StdList<Universe.ISystem.Zone> zones = new(() => new Universe.ISystem.Zone());
        public ISpatialPartition? spatial;
        public float navMapScale = 1.0f;
        public uint music = 0;

        public CommReferrable_State CommReferrable_state { get; } = new();
    }

    public partial class BASE : Universe.IBase
    {
        public ID_String id = new();
        public CacheString nickname = new();
        public uint stridName = 0;
        public CacheString file = new();
        public ID_String system = new();
        public string baseRunBy = "";
        public uint spaceObject = 0;
        public byte visit = 0;
        public uint shipSml01 = 0;
        public uint shipSml02 = 0;
        public uint shipSml03 = 0;
        public uint shipMdm01 = 0;
        public uint shipMdm02 = 0;
        public uint shipMdm03 = 0;
        public uint shipLrg01 = 0;
        public uint shipLrg02 = 0;
        public uint shipLrg03 = 0;
        public uint terrainTiny = 0;
        public uint terrainSml = 0;
        public uint terrainMdm = 0;
        public uint terrainLrg = 0;
        public uint terrainDyna01 = 0;
        public uint terrainDyna02 = 0;
        public bool autosaveForbidden = false;
    }

    internal static StdVector<Universe.ISystem.Object> Objects = new(() => new Universe.ISystem.Object());
    internal static SYSTEM? ObjectsSystem;

    public partial class UNIVERSE
    {
        protected virtual void Destruct()
        {
            clear();
        }

        public void Delete() => Destruct();

        public void clear()
        {
            foreach (ref StdPair<uint, SYSTEM> entry in systems)
            {
                entry.second.Delete();
            }
            systems.clear();
            bases.clear();
            foreach (ref StdPair<uint, ZONE> entry in zones)
            {
                entry.second.Delete();
            }
            zones.clear();
            gates.clear();
            ObjectsSystem = null;
            ClearSolarReputations();
        }

        public StdMap<uint, SYSTEM> systems = new(() => new SYSTEM());
        public StdMap<uint, BASE> bases = new(() => new BASE());
        public StdMap<uint, ZONE> zones = new(() => new ZONE());
        public StdMap<uint, uint> gates = new();
    }

    internal static UNIVERSE TheUniverse = new();
    internal static StdMap<uint, SYSTEM>.Iterator SystemIterator = new();
    internal static StdMap<uint, BASE>.Iterator BaseIterator = new();
    internal static global::Liberty.Files.FileSystems.FileSystem? UniverseFileSystem;
    internal static int StartupCount = 0;

    public partial class ZoneShapeName
    {
        public string? name;
        public ZoneShape shape;
    }

    internal static ZoneShapeName[] ZONE_SHAPES =
    [
        new() { name = "sphere", shape = ZS_SPHERE },
        new() { name = "ellipsoid", shape = ZS_ELLIPSOID },
        new() { name = "BOX", shape = ZS_BOX },
        new() { name = "CYLINDER", shape = ZS_CYLINDER },
        new() { name = "RING", shape = ZS_RING },
        new() { name = "MESH", shape = ZS_MESH },
    ];

    internal static ZoneShape GetShape(string? name)
    {
        foreach (ZoneShapeName entry in ZONE_SHAPES)
        {
            if (CRuntime.StrICmp(name, entry.name) == 0)
            {
                return entry.shape;
            }
        }
        COMMON_WARNING("Common/Systems.cpp", 935, "invalid ZoneShape '%s'\n", name);
        return ZS_NONE;
    }

    internal static void ReadObject(Universe.ISystem.Object @object, INI_Reader ini)
    {
        @object.Zero();

        bool star = false;
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                @object.nickname = ini.get_value_ptr();
            }
            else if (ini.is_value("next_ring"))
            {
                @object.nextRing = ini.get_value_ptr();
            }
            else if (ini.is_value("prev_ring"))
            {
                @object.prevRing = ini.get_value_ptr();
            }
            else if (ini.is_value("pos"))
            {
                float z = (float)ini.value_num(2);
                float y = (float)ini.value_num(1);
                float x = (float)ini.value_num(0);
                @object.position = new Vector(x, y, z);
            }
            else if (ini.is_value("archetype"))
            {
                @object.archID = Archetype.GetSolarID(new ID_String(ini.get_value_ptr()));
            }
            else if (ini.is_value("ids_name"))
            {
                @object.idsName = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("ids_info") || ini.is_value("ids_info_card") || ini.is_value("infocard_ids"))
            {
                @object.idsInfo = (uint)ini.get_value_int(0);
            }
            else if (ini.is_value("goto"))
            {
                @object.gotoSystem = CreateID(ini.get_indexed_value(0));
            }
            else if (ini.is_value("dock_with"))
            {
                @object.dockWith = CreateID(ini.get_indexed_value(0));
            }
            else if (ini.is_value("reputation"))
            {
                @object.reputation = ini.get_indexed_value(0);
            }
            else if (ini.is_value("visit"))
            {
                @object.visit = (byte)ini.get_value_int(0);
            }
            else if (ini.is_value("base"))
            {
                @object.baseID = Universe.get_base_id(ini.get_value_string());
            }
            else if (ini.is_value("star"))
            {
                star = true;
            }
        }
        if (star)
        {
            @object.visit = 1;
        }
    }

    internal static bool LoadObjects(string? file)
    {
        Objects.clear();

        string path = "";
        Universe.get_filename(ref path, file);

        using INI_Reader ini = new();
        if (!ini.open(path, false))
        {
            return false;
        }
        Objects.reserve(300);
        while (ini.read_header())
        {
            if (ini.is_header("Object"))
            {
                Objects.emplace_back();
                ReadObject(Objects.back(), ini);
            }
        }
        return true;
    }

    internal static int GetConnectionType(in ID_String archetype)
    {
        Archetype.Solar? solar = Archetype.GetSolarByName(archetype);
        if (solar == null)
        {
            return 0;
        }
        if ((solar.type & TYPE_JUMP_GATE) != 0)
        {
            return 1;
        }
        if ((solar.type & TYPE_JUMP_HOLE) != 0)
        {
            return 2;
        }
        if ((solar.type & TYPE_AIRLOCK_GATE) != 0)
        {
            return 3;
        }
        return 0;
    }

    internal static global::Liberty.Files.FileSystems.FileSystem? OpenFileSystem(string? directory)
    {
        global::Liberty.Files.FileSystems.OpenDescription desc = new(directory, "DOS");
        global::Liberty.Files.FileSystems.FileSystem? fileSystem;
        return global::Liberty.Files.FileSystems.FileSystemFactory.Create(desc, out fileSystem) ==
            global::Liberty.Files.FileSystems.GenResult.Ok ? fileSystem : null;
    }

    public partial class ZONE
    {
        public void read(INI_Reader ini)
        {
            properties = 0;
            while (ini.read_value())
            {
                if (ini.is_value("nickname") || ini.is_value("name"))
                {
                    id = new ID_String(ini.get_value_string());
                }
                else if (ini.is_value("pos"))
                {
                    xform.Translation.X = ini.get_value_float(0);
                    xform.Translation.Y = ini.get_value_float(1);
                    xform.Translation.Z = ini.get_value_float(2);
                }
                else if (ini.is_value("rotate"))
                {
                    float angleZ = ini.get_value_float(2);
                    float angleY = ini.get_value_float(1);
                    float angleX = ini.get_value_float(0);
                    Vector angles = new(angleX, angleY, angleZ);
                    xform.Orientation = EulerMatrix(angles);
                }
                else if (ini.is_value("shape"))
                {
                    shape = GetShape(ini.get_value_string(0));
                }
                else if (ini.is_value("size"))
                {
                    float x = ini.get_value_float(0);
                    float y = !ini.is_value_empty(1) ? ini.get_value_float(1) : 0.0f;
                    float z = !ini.is_value_empty(2) ? ini.get_value_float(2) : 0.0f;
                    size = new Vector(x, y, z);
                }
                else if (ini.is_value("mesh"))
                {
                    Archetype.Load(ini.get_value_string(), ref mesh,
                        ref global::System.Runtime.CompilerServices.Unsafe.NullRef<global::Liberty.Engine.Scene.Animation.ScriptSet?>());
                }
                else if (ini.is_value("edge_fraction"))
                {
                    float fraction = ini.get_value_float(0);
                    edgeFraction = fraction < 0.0 ? 0.0f : fraction < 1.0 ? fraction : 1.0f;
                }
                else if (ini.is_value("property_flags"))
                {
                    properties |= (uint)ini.get_value_int(0);
                }
                else if (ini.is_value("property_fog_color"))
                {
                    fogColor.X = (float)(ini.get_value_float(0) * (1.0 / 255.0));
                    fogColor.Y = (float)(ini.get_value_float(1) * (1.0 / 255.0));
                    fogColor.Z = (float)(ini.get_value_float(2) * (1.0 / 255.0));
                }
                else if (ini.is_value("drag_modifier"))
                {
                    float drag = ini.get_value_float(0);
                    if (drag < 1.0f)
                    {
                        COMMON_ERROR("Common/Systems.cpp", 1128, "drag modifier should be >= 1.0  in zone (%s) in file (%s)", id.get_string(), ini.get_file_name());
                    }
                    dragModifier = drag < 1.0 ? 1.0f : drag;
                    if (drag > 1.0f)
                    {
                        properties |= ZONE_DRAG;
                    }
                }
                else if (ini.is_value("damage"))
                {
                    damage = ini.get_value_float(0);
                    if (damage > 0.0f)
                    {
                        properties |= ZONE_DAMAGE;
                    }
                }
                else if (ini.is_value("interference"))
                {
                    interference = ini.get_value_float(0);
                    if (interference != 0.0f)
                    {
                        properties |= ZONE_INTERFERENCE;
                    }
                }
                else if (ini.is_value("music"))
                {
                    music = new ID_String(ini.get_value_string());
                    properties |= ZONE_MUSIC;
                }
                else if (ini.is_value("spacedust"))
                {
                    spacedust = new CacheString(ini.get_value_string());
                    properties |= ZONE_SPACEDUST;
                }
                else if (ini.is_value("spacedust_maxparticles"))
                {
                    spacedustMaxParticles = ini.get_value_int(0);
                }
                else if (ini.is_value("faction"))
                {
                    uint faction = MakeId(ini.get_value_string(0));
                    population.push_back(new StdPair<uint, float>(faction, ini.get_value_float(1)));
                }
                else if (ini.is_value("path_label"))
                {
                    pathLabel = true;
                }
                else if (ini.is_value("visit"))
                {
                    set_visit(ini.get_value_int(0));
                }
                else if (ini.is_value("ids_name"))
                {
                    idsName = (uint)ini.get_value_int(0);
                }
                else if (ini.is_value("ids_info"))
                {
                    idsInfo = (uint)ini.get_value_int(0);
                }
            }
        }

        public override uint get_id()
        {
            return id.id;
        }

        public override uint get_system()
        {
            return system.id;
        }

        public override ref readonly Transform get_transform()
        {
            return ref xform;
        }

        public override ref readonly Vector get_position()
        {
            return ref xform.Translation;
        }

        public override ref readonly Matrix3 get_orientation()
        {
            return ref xform.Orientation;
        }

        public override ZoneShape get_shape()
        {
            return shape;
        }

        public override uint get_properties()
        {
            return properties;
        }

        public override bool has_fog()
        {
            return (properties & ZONE_FOG) != 0;
        }

        public override ref readonly Vector get_fog_color()
        {
            return ref fogColor;
        }

        public override Vector get_size()
        {
            return size;
        }

        public override int get_mesh()
        {
            return mesh;
        }

        public override float get_radius()
        {
            if (boundingRadius < 0.0f)
            {
                float radius = 0.0f;
                switch (shape)
                {
                    case ZS_SPHERE:
                        radius = size.X;
                        break;

                    case ZS_ELLIPSOID:
                        radius = global::System.Math.Max(global::System.Math.Max(size.X, size.Y), size.Z);
                        break;

                    case ZS_BOX:
                        radius = (float)(Diagonal(size.X, size.Y, size.Z) * 0.5);
                        break;

                    case ZS_CYLINDER:
                        radius = CylinderBoundingRadius(size.X, size.Y);
                        break;

                    case ZS_RING:
                        radius = CylinderBoundingRadius(size.X, size.Z);
                        break;

                    default:
                        COMMON_WARNING("Common/Systems.cpp", 1274, "%s", ZONE_UNSUPPORTED);
                        break;
                }
                boundingRadius = radius;
            }
            return boundingRadius;
        }

        public override bool in_zone(in Vector position, float radius)
        {
            Vector d = default;
            d = position - xform.Translation;
            float d2 = d.MagnitudeSquared();
            if (d2 < EPSILON)
            {
                return true;
            }

            float reach = get_radius() + radius;
            if (d2 >= reach * reach)
            {
                return false;
            }

            switch (shape)
            {
                case ZS_SPHERE:
                    return true;

                case ZS_ELLIPSOID:
                    {
                        float distance = global::System.MathF.Sqrt(d2);
                        d /= distance;
                        return get_edge_distance(d) + radius >= distance;
                    }

                case ZS_BOX:
                    return new OrientedBox(xform, new Vector(size.X * 0.5f, size.Y * 0.5f, size.Z * 0.5f)).GetDistanceSquared(position) <
                        radius * radius;

                case ZS_CYLINDER:
                    {
                        Vector local = Matrix3.TransposeMultiply(xform.Orientation, position - xform.Translation);
                        if (global::System.Math.Abs((double)local.Y) - radius <= size.Y * 0.5)
                        {
                            float l2 = local.X * local.X + local.Z * local.Z;
                            return l2 - ((2.0f * radius + size.X) * size.X + radius * radius) < 0.0f;
                        }
                        return false;
                    }

                case ZS_RING:
                    {
                        Vector local = Matrix3.TransposeMultiply(xform.Orientation, position - xform.Translation);
                        float inner = CylinderBoundingRadius(size.Y, size.Z);
                        if (global::System.Math.Abs((double)local.Y) - radius <= size.Z * 0.5)
                        {
                            float l2 = local.X * local.X + local.Z * local.Z;
                            return l2 - ((2.0f * radius + size.X) * size.X + radius * radius) <= 0.0f &&
                                l2 - ((2.0f * inner + size.Y) * size.Y + inner * inner) >= 0.0f;
                        }
                        return false;
                    }

                case ZS_MESH:
                    return false;

                default:
                    COMMON_WARNING("Common/Systems.cpp", 1345, "%s", ZONE_UNSUPPORTED);
                    return false;
            }
        }

        public override bool in_zone_xz(in Vector position, float radius)
        {
            Vector d = position - xform.Translation;
            d.Y = 0.0f;
            float d2 = d.Z * d.Z + d.X * d.X;
            if (d2 < EPSILON)
            {
                return true;
            }

            float reach = get_radius() + radius;
            if (d2 >= reach * reach)
            {
                return false;
            }

            switch (shape)
            {
                case ZS_SPHERE:
                    return true;

                case ZS_ELLIPSOID:
                    {
                        float distance = global::System.MathF.Sqrt(d2);
                        d /= distance;
                        return get_edge_distance(d) + radius >= distance;
                    }

                case ZS_BOX:
                    {
                        Transform flat = xform;
                        flat.Translation.Y = 0.0f;
                        return new OrientedBox(flat, new Vector(size.X * 0.5f, size.Y * 0.5f, size.Z * 0.5f)).GetDistanceSquared(position) <
                            radius * radius;
                    }

                case ZS_CYLINDER:
                    {
                        Vector local = Matrix3.TransposeMultiply(xform.Orientation, position - xform.Translation);
                        local.Y = 0.0f;
                        return global::System.Math.Abs((double)local.Y) - radius <= size.Y * 0.5 &&
                            local.X * local.X + local.Z * local.Z - ((2.0f * radius + size.X) * size.X + radius * radius) < 0.0f;
                    }

                case ZS_RING:
                    {
                        Vector local = Matrix3.TransposeMultiply(xform.Orientation, position - xform.Translation);
                        local.Y = 0.0f;
                        float inner = CylinderBoundingRadius(size.Y, size.Z);
                        if (global::System.Math.Abs((double)local.Y) - radius <= size.Z * 0.5)
                        {
                            float l2 = local.X * local.X + local.Z * local.Z;
                            return l2 - ((2.0f * radius + size.X) * size.X + radius * radius) <= 0.0f &&
                                l2 - ((2.0f * inner + size.Y) * size.Y + inner * inner) >= 0.0f;
                        }
                        return false;
                    }

                case ZS_MESH:
                    return false;

                default:
                    COMMON_WARNING("Common/Systems.cpp", 1415, "%s", ZONE_UNSUPPORTED);
                    return false;
            }
        }

        public override float get_distance(in Vector position)
        {
            switch (shape)
            {
                case ZS_SPHERE:
                    return (position - xform.Translation).Magnitude() - size.X;

                case ZS_CYLINDER:
                case ZS_BOX:
                    {
                        Vector extent = shape == ZS_BOX ? size * 0.5f :
                            new Vector(size.X, (float)(size.Y * 0.5), size.X);
                        float d2 = new OrientedBox(xform, extent).GetDistanceSquared(position);
                        return d2 < 0.0f ? -global::System.MathF.Sqrt(-d2) : global::System.MathF.Sqrt(d2);
                    }

                case ZS_ELLIPSOID:
                    return new ScaledEllipsoid(xform, size).GetDistance(position);

                default:
                    {
                        float distance = (get_edge_point(position) - xform.Translation).Magnitude();
                        return in_zone(position, 0.0f) ? -distance : distance;
                    }
            }
        }

        public override float get_edge_distance(in Vector direction)
        {
            switch (shape)
            {
                case ZS_SPHERE:
                    return size.X;

                case ZS_ELLIPSOID:
                    return new ScaledEllipsoid(xform, size).GetRadius(Matrix3.TransposeMultiply(xform.Orientation, direction));

                case ZS_BOX:
                    {
                        Vector local = default;
                        local = Matrix3.TransposeMultiply(xform.Orientation, direction);
                        float x = global::System.MathF.Abs(local.X) > EPSILON ? size.X / global::System.MathF.Abs(local.X) : FAR_AWAY;
                        float y = global::System.MathF.Abs(local.Y) > EPSILON ? size.Y / global::System.MathF.Abs(local.Y) : FAR_AWAY;
                        float z = global::System.MathF.Abs(local.Z) > EPSILON ? size.Z / global::System.MathF.Abs(local.Z) : FAR_AWAY;
                        return (float)(global::System.Math.Min(global::System.Math.Min(x, y), z) * 0.5);
                    }

                case ZS_CYLINDER:
                case ZS_RING:
                    {
                        Vector local = Matrix3.TransposeMultiply(xform.Orientation, direction);
                        float half = (float)((shape == ZS_CYLINDER ? size.Y : size.Z) * 0.5);
                        float y = global::System.MathF.Abs(local.Y);
                        float corner = (float)(half / global::System.Math.Sqrt((double)(size.X * size.X) + half * half));
                        if (y > corner)
                        {
                            return half / y;
                        }
                        return size.X / global::System.MathF.Sqrt(local.X * local.X + local.Z * local.Z);
                    }

                default:
                    COMMON_WARNING("Common/Systems.cpp", 1487, "%s", ZONE_UNSUPPORTED);
                    return get_radius();
            }
        }

        public float RingEdge(in Vector local, ref Vector circle, ref Vector direction, ref float distance)
        {
            circle = new Vector(local.X, 0.0f, local.Z);
            float resize = (float)((size.X + size.Y) * 0.5);
            float inverse = resize / circle.Magnitude();
            circle.X *= inverse;
            circle.Y *= inverse;
            circle.Z *= inverse;
            direction = local - circle;
            distance = direction.Magnitude();
            Normalize(ref direction);

            float half = (float)(size.Z * 0.5);
            float y = global::System.MathF.Abs(direction.Y);
            float corner = half / global::System.MathF.Sqrt(size.X * size.X + half * half);
            if (y > corner)
            {
                return half / y;
            }
            return (float)((size.X - size.Y) * 0.5 / global::System.MathF.Sqrt(direction.X * direction.X + direction.Z * direction.Z));
        }

        public override Vector get_edge_point(in Vector position)
        {
            switch (shape)
            {
                case ZS_RING:
                    {
                        Vector local = Matrix3.TransposeMultiply(xform.Orientation, position - xform.Translation);
                        Vector circle = default;
                        Vector direction = default;
                        float distance = 0.0f;
                        float scale = RingEdge(local, ref circle, ref direction, ref distance);
                        return xform.Translation + xform.Orientation * (circle + direction * scale);
                    }

                case ZS_BOX:
                    return new OrientedBox(xform, size * 0.5f).GetClosestPoint(position);

                default:
                    {
                        Vector direction = position - xform.Translation;
                        if (Normalize(ref direction))
                        {
                            return xform.Translation + direction * get_edge_distance(direction);
                        }
                        return xform.Translation;
                    }
            }
        }

        public override float classify_point(in Vector position)
        {
            switch (shape)
            {
                case ZS_RING:
                    {
                        Vector local = Matrix3.TransposeMultiply(xform.Orientation, position - xform.Translation);
                        Vector circle = default;
                        Vector direction = default;
                        float distance = 0.0f;
                        float edge = RingEdge(local, ref circle, ref direction, ref distance);
                        return edge > EPSILON ? distance / edge : 0.0f;
                    }

                case ZS_BOX:
                    {
                        float distance = new OrientedBox(xform, size * 0.5f).GetDistanceSquared(position);
                        float radius = get_radius();
                        return (distance + radius * radius) / (radius * radius);
                    }

                default:
                    {
                        Vector direction = position - xform.Translation;
                        float distance = direction.Magnitude();
                        if (distance < EPSILON)
                        {
                            return 0.0f;
                        }
                        direction *= (float)(1.0 / distance);
                        float edge = get_edge_distance(direction);
                        return edge > EPSILON ? distance / edge : 0.0f;
                    }
            }
        }

        public override bool intersect(in Vector from, in Vector to, ref Vector intersection)
        {
            Segment segment = new(from, to);
            switch (shape)
            {
                case ZS_ELLIPSOID:
                    return Intersect(new Ellipsoid { xform = this.xform, radii = size }, segment, ref intersection);

                case ZS_CYLINDER:
                    return Intersect(new Cylinder { xform = this.xform, radius = size.X, height = size.Y }, segment, ref intersection);

                case ZS_BOX:
                    return Intersect(new Box { xform = this.xform, size = this.size }, segment, ref intersection);

                case ZS_RING:
                    return Intersect(new Ring { xform = this.xform, outer = size.X, inner = size.Y, height = size.Z }, segment, ref intersection);

                default:
                    COMMON_WARNING("Common/Systems.cpp", 1603, "%s", ZONE_UNSUPPORTED);
                    goto case ZS_SPHERE;
                case ZS_SPHERE:
                    return Intersect(new Geometry.Sphere(xform.Translation, get_radius()), segment, ref intersection);
            }
        }

        public override float get_edge_fraction()
        {
            return edgeFraction;
        }

        public override float get_immersion(in Vector position)
        {
            float radius = get_radius();
            if ((position - xform.Translation).MagnitudeSquared() > radius * radius)
            {
                return 0.0f;
            }
            float depth = classify_point(position);
            if (depth >= 1.0)
            {
                return 0.0f;
            }
            if (depth < 1.0 - edgeFraction || edgeFraction < 0.0001)
            {
                return 1.0f;
            }
            return (float)((1.0 - depth) / edgeFraction);
        }

        public override bool changes_flight()
        {
            if (changesFlight < 0)
            {
                changesFlight = dragModifier > 1.0f || interference > 0.0f || damage > 0.0f ? 1 : 0;
            }
            return changesFlight != 0;
        }

        public override float get_drag_modifier()
        {
            return dragModifier;
        }

        public override float get_damage()
        {
            return damage;
        }

        public override float get_interference()
        {
            return interference;
        }

        public override uint get_faction_count()
        {
            return (uint)population.size();
        }

        public override bool get_faction(int index, ref uint faction, ref float weight)
        {
            if (index < 0 || (uint)index >= (uint)population.size())
            {
                return false;
            }
            faction = population[index].first;
            weight = population[index].second;
            return true;
        }

        public override weighted_vector<uint>? get_population()
        {
            return population;
        }

        public override bool has_path_label()
        {
            return pathLabel;
        }

        public override ID_String get_music()
        {
            return music;
        }

        public override bool get_spacedust(ref CacheString dust, ref int max_particles)
        {
            dust = spacedust;
            max_particles = spacedustMaxParticles;
            return (properties & ZONE_SPACEDUST) != 0;
        }

        public override CmnAsteroid.LootableZone? get_lootable()
        {
            return lootable;
        }

        public override byte get_visit()
        {
            return visit;
        }

        public override uint get_name()
        {
            return idsName;
        }

        public override uint get_ids_info()
        {
            return idsInfo;
        }

        public override void set_lootable(CmnAsteroid.LootableZone? loot)
        {
            lootable = loot;
        }

        public override void set_visit(int zoneVisit)
        {
            visit = (byte)(zoneVisit | 0x20);
        }
    }

    public partial class SYSTEM
    {
        public override uint get_id()
        {
            return id.id;
        }

        public override string GetMsgIdPrefix()
        {
            return CommReferrable_state.msgIdPrefix;
        }

        public override string? get_nickname()
        {
            return nickname.value;
        }

        public override uint get_name()
        {
            return stridName;
        }

        public override uint get_ids_info()
        {
            return idsInfo;
        }

        public override string? get_file()
        {
            return file.value;
        }

        public override StdList<Universe.ISystem.Zone>? get_zones()
        {
            return zones;
        }

        public ISpatialPartition? MakeZoneTree()
        {
            if (spatial == null)
            {
                spatial = NewSpatial("BSP");
                foreach (Universe.ISystem.Zone entry in zones)
                {
                    spatial.add(entry.zone, entry.zone.get_position(),
                        entry.zone.get_radius());
                }
            }
            return spatial;
        }

        public override ISpatialPartition? get_zone_tree()
        {
            return MakeZoneTree();
        }

        public override uint get_zone_properties(Geometry.Sphere sphere)
        {
            MakeZoneTree();
            ISpatialPartition.Result_2048 found = new();
            spatial.query(sphere, found);

            uint best = 0;
            float bestRadius = 0.0f;
            uint others = 0;
            for (uint i = 0; i < found.count; i++)
            {
                Universe.IZone? zone = (Universe.IZone?)found[i];
                if (SphereCull(sphere, zone))
                {
                    continue;
                }
                uint zoneProperties = zone.get_properties();
                if ((zoneProperties & ZONE_DENSITY) == 0)
                {
                    others |= zoneProperties;
                }
                else if (best == 0 || zone.get_radius() < bestRadius)
                {
                    best = zoneProperties;
                    bestRadius = zone.get_radius();
                }
            }
            return best | others;
        }

        public override uint get_nested_properties(Geometry.Sphere sphere)
        {
            ISpatialPartition.Result_2048 found = new();
            MakeZoneTree().query(sphere, found);

            uint zoneProperties = 0;
            for (uint i = 0; i < found.count; i++)
            {
                Universe.IZone? zone = (Universe.IZone?)found[i];
                if (!SphereCull(sphere, zone))
                {
                    zoneProperties |= zone.get_properties();
                }
            }
            return zoneProperties;
        }

        public Universe.IZone? SmallestZone(in Vector position, float reach, global::System.Func<Universe.IZone?, bool> accept)
        {
            ISpatialPartition? tree = MakeZoneTree();
            if (tree == null)
            {
                return null;
            }

            ISpatialPartition.Result_2048 found = new();
            if (tree.query(new Geometry.Sphere(position, reach), found) == 0)
            {
                return null;
            }

            Universe.IZone? best = null;
            float bestRadius = 1e20f;
            for (uint i = 0; i < found.count; i++)
            {
                Universe.IZone? zone = (Universe.IZone?)found[i];
                if (accept(zone) && zone.get_radius() < bestRadius && zone.in_zone(position, 0.0f))
                {
                    best = zone;
                    bestRadius = zone.get_radius();
                }
            }
            return best;
        }

        public override Universe.IZone? find_zone(in Vector position)
        {
            return SmallestZone(position, 0.1f, (Universe.IZone? _) =>
            {
                return true;
            });
        }

        public override Universe.IZone? find_flight_zone(in Vector position)
        {
            return SmallestZone(position, 0.1f, (Universe.IZone? zone) =>
            {
                return zone.changes_flight();
            });
        }

        public override Universe.IZone? find_zone_with_properties(in Vector position, uint zoneProperties)
        {
            return SmallestZone(position, 1.0f, (Universe.IZone? zone) =>
            {
                return (zone.get_properties() & zoneProperties) != 0;
            });
        }

        public override int get_connection_count()
        {
            return connections.size();
        }

        public override bool get_connection(int index, Universe.ISystem.Connection connection)
        {
            if ((uint)index < (uint)connections.size())
            {
                connection.CopyFrom(connections[index]);
            }
            return false;
        }

        public override uint get_object_count()
        {
            if (this != ObjectsSystem)
            {
                LoadObjects(file.value);
                ObjectsSystem = this;
            }
            return (uint)Objects.size();
        }

        public override bool get_object(int index, Universe.ISystem.Object @object)
        {
            if ((uint)index >= get_object_count() || (uint)index >= (uint)Objects.size())
            {
                return false;
            }
            @object.CopyFrom(Objects[index]);
            return true;
        }

        public override ref readonly Vector get_position()
        {
            return ref pos;
        }

        public override byte get_visit()
        {
            return visit;
        }

        public override void set_visit(byte systemVisit)
        {
            visit = systemVisit;
        }

        public override float get_nav_map_scale()
        {
            return navMapScale;
        }

        public override uint get_music()
        {
            return music;
        }
    }

    public partial class BASE
    {
        public override uint get_id()
        {
            return id.id;
        }

        public override string? get_nickname()
        {
            return nickname.value;
        }

        public override uint get_name()
        {
            return stridName;
        }

        public override string? get_file()
        {
            return file.value;
        }

        public override uint get_system()
        {
            return system.id;
        }

        public override string? get_base_run_by()
        {
            return baseRunBy;
        }

        public override uint get_ship_sml_01()
        {
            return shipSml01;
        }

        public override uint get_ship_sml_02()
        {
            return shipSml02;
        }

        public override uint get_ship_sml_03()
        {
            return shipSml03;
        }

        public override uint get_ship_mdm_01()
        {
            return shipMdm01;
        }

        public override uint get_ship_mdm_02()
        {
            return shipMdm02;
        }

        public override uint get_ship_mdm_03()
        {
            return shipMdm03;
        }

        public override uint get_ship_lrg_01()
        {
            return shipLrg01;
        }

        public override uint get_ship_lrg_02()
        {
            return shipLrg02;
        }

        public override uint get_ship_lrg_03()
        {
            return shipLrg03;
        }

        public override uint get_terrain_tiny()
        {
            return terrainTiny;
        }

        public override uint get_terrain_sml()
        {
            return terrainSml;
        }

        public override uint get_terrain_mdm()
        {
            return terrainMdm;
        }

        public override uint get_terrain_lrg()
        {
            return terrainLrg;
        }

        public override uint get_terrain_dyna_01()
        {
            return terrainDyna01;
        }

        public override uint get_terrain_dyna_02()
        {
            return terrainDyna02;
        }

        public override bool is_autosave_forbidden()
        {
            return autosaveForbidden;
        }

        public override void set_system(uint systemID)
        {
            system.id = systemID;
        }

        public override uint get_space_object()
        {
            return spaceObject;
        }

        public override byte get_visit()
        {
            return visit;
        }

        public override void set_space_object(uint @object)
        {
            spaceObject = @object;
        }

        public override void set_visit(byte baseVisit)
        {
            visit = baseVisit;
        }
    }

    public partial class UNIVERSE
    {
        public int create(string? file)
        {
            clear();

            using INI_Reader ini = new();
            if (ini.open(file, false))
            {
                Reputation.BeginStaticVibes();
                while (ini.read_header())
                {
                    if (ini.is_header("Time"))
                    {
                        while (ini.read_value())
                        {
                            if (ini.is_value("seconds_per_day"))
                            {
                                DaysPerSecond = 1.0 / ini.value_num(0);
                                break;
                            }
                        }
                    }

                    if (ini.is_header("System"))
                    {
                        read_system(ini);
                    }
                    else if (ini.is_header("Base"))
                    {
                        read_base(ini);
                    }
                }
                Reputation.EndStaticVibes();
            }
            return systems.size();
        }

        private static string?[] read_system_SILENT_SYSTEMS =
        [
            "St01", "St02", "St03", "St02b", "St02c", "St03b", "Tut", "Ew05", "FP7_system", "Ew06",
        ];

        public void read_system(INI_Reader ini)
        {
            SYSTEM system = new();
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    string? name = ini.get_value_ptr();
                    system.id = new ID_String(name);
                    system.nickname = new CacheString(name);
                }
                else if (((CommReferrable)system).read_comm_ini_data(ini))
                {
                }
                else if (ini.is_value("file"))
                {
                    system.file = new CacheString(ini.get_value_ptr());

                    string path = "";
                    Universe.get_filename(ref path, system.file.value);
                    read_system_file(system, path);
                }
                else if (ini.is_value("strid_name"))
                {
                    system.stridName = (uint)ini.get_value_int(0);
                }
                else if (ini.is_value("ids_info"))
                {
                    system.idsInfo = (uint)ini.get_value_int(0);
                }
                else if (ini.is_value("visit"))
                {
                    system.visit = (byte)ini.get_value_int(0);
                }
                else if (ini.is_value("NavMapScale"))
                {
                    system.navMapScale = (float)ini.value_num(0);
                }
                else if (ini.is_value("links"))
                {
                }
                else if (ini.is_value("pos"))
                {
                    system.pos.X = (float)ini.value_num(0);
                    system.pos.Y = (float)ini.value_num(1);
                    system.pos.Z = (float)(ini.is_value_empty(2) ? 0.0 : ini.value_num(2));
                }
                else if (ini.is_value("real_pos"))
                {
                    system.pos.X = (float)ini.value_num(0);
                    system.pos.Y = (float)ini.value_num(1);
                    system.pos.Z = (float)ini.value_num(2);
                }
            }

            if ((system.id.id & ID_MASK) != 0)
            {
                if (!systems.emplace(system.get_id(), system).second)
                {
                    COMMON_ERROR("Common/Systems.cpp", 2195, "%s", "Failed to insert new system into system DB due to ID collision.\n");
                }
            }
            else
            {
                COMMON_ERROR("Common/Systems.cpp", 2200, "Failed to insert system \"%s\" into system DB due to invalid ID.\n", system.nickname.get_string());
            }

            if (system.GetMsgIdPrefix().Length == 0 && Std.find_if<string?>(read_system_SILENT_SYSTEMS,
                (string? name) =>
                {
                    return string.CompareOrdinal(system.nickname.get_string(), name) == 0;
                }) == read_system_SILENT_SYSTEMS.Length)
            {
                COMMON_ERROR("Common/Systems.cpp", 2215, "System \"%s\" has no msg_id_prefix information, which it will need to be referred to by space GCS - See TAYBRO",
                    system.nickname.get_string());
            }
        }

        public void read_system_file(SYSTEM system, string? path)
        {
            using INI_Reader ini = new();
            if (!ini.open(path, false))
            {
                return;
            }

            ReadSolarReputations(ini);
            ini.reset();
            while (ini.read_header())
            {
                if (ini.is_header("Zone"))
                {
                    Universe.ISystem.Zone entry = new();
                    ini.get_state(entry.state);

                    ZONE zone = new();
                    zone.system = system.id;
                    zone.read(ini);
                    bool kept = false;
                    if (!zone.id.IsEmpty())
                    {
                        StdPair<StdMap<uint, ZONE>.Iterator, bool> result = zones.try_emplace(zone.id.id, zone);
                        if (result.second)
                        {
                            kept = true;
                            entry.zone = result.first.Value.second;
                            system.zones.push_back(entry);
                        }
                    }
                    if (!kept)
                    {
                        zone.Delete();
                    }
                }
                else if (ini.is_header("Music"))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("space"))
                        {
                            system.music = CreateID(ini.get_value_ptr());
                        }
                    }
                }
                else if (ini.is_header("Object"))
                {
                    Vector position = new(-0.1f, -0.1f, -0.1f);
                    byte visit = 0;
                    bool gate = false;
                    ID_String archetype = new();
                    uint @object = 0;
                    uint destination = 0;
                    uint @base = 0;
                    uint idsName = 0;
                    while (ini.read_value())
                    {
                        if (ini.is_value("nickname"))
                        {
                            @object = CreateID(ini.get_indexed_value(0));
                        }
                        else if (ini.is_value("base"))
                        {
                            @base = Universe.get_base_id(ini.get_value_ptr());
                        }
                        else if (ini.is_value("ids_name"))
                        {
                            idsName = (uint)ini.get_value_int(0);
                        }
                        else if (ini.is_value("archetype"))
                        {
                            archetype.id = CreateID(ini.get_indexed_value(0));
                        }
                        else if (ini.is_value("pos"))
                        {
                            float z = ini.get_value_float(2);
                            float y = ini.get_value_float(1);
                            float x = ini.get_value_float(0);
                            position = new Vector(x, y, z);
                        }
                        else if (ini.is_value("visit"))
                        {
                            visit = (byte)ini.get_value_int(0);
                        }
                        else if (ini.is_value("goto"))
                        {
                            destination = CreateID(ini.get_indexed_value(0));
                            gate = true;
                            gates.emplace(@object, destination);
                        }
                    }

                    if (gate)
                    {
                        Universe.ISystem.Connection connection = new();
                        connection.type = GetConnectionType(archetype);
                        connection.@object = destination;
                        connection.destination.id = @object;
                        connection.gate = @object;
                        connection.position = position;
                        connection.visit = visit;
                        system.connections.push_back(connection);
                    }

                    if (@base != 0)
                    {
                        Universe.IBase? universeBase = get_base(@base);
                        if (universeBase != null && idsName == universeBase.get_name())
                        {
                            universeBase.set_space_object(@object);
                            universeBase.set_visit(visit);
                        }
                    }
                }
            }
        }

        public partial class read_base_IdValue
        {
            public string? name;
            public read_base_Member member;
        }

        public delegate ref uint read_base_Member(BASE @base);

        private static read_base_IdValue[] read_base_ID_VALUES =
        [
            new() { name = "ship_sml_01", member = (BASE @base) => ref @base.shipSml01 },
            new() { name = "ship_sml_02", member = (BASE @base) => ref @base.shipSml02 },
            new() { name = "ship_sml_03", member = (BASE @base) => ref @base.shipSml03 },
            new() { name = "ship_mdm_01", member = (BASE @base) => ref @base.shipMdm01 },
            new() { name = "ship_mdm_02", member = (BASE @base) => ref @base.shipMdm02 },
            new() { name = "ship_mdm_03", member = (BASE @base) => ref @base.shipMdm03 },
            new() { name = "ship_lrg_01", member = (BASE @base) => ref @base.shipLrg01 },
            new() { name = "ship_lrg_02", member = (BASE @base) => ref @base.shipLrg02 },
            new() { name = "ship_lrg_03", member = (BASE @base) => ref @base.shipLrg03 },
            new() { name = "terrain_tiny", member = (BASE @base) => ref @base.terrainTiny },
            new() { name = "terrain_sml", member = (BASE @base) => ref @base.terrainSml },
            new() { name = "terrain_mdm", member = (BASE @base) => ref @base.terrainMdm },
            new() { name = "terrain_lrg", member = (BASE @base) => ref @base.terrainLrg },
            new() { name = "terrain_dyna_01", member = (BASE @base) => ref @base.terrainDyna01 },
            new() { name = "terrain_dyna_02", member = (BASE @base) => ref @base.terrainDyna02 },
        ];

        public void read_base(INI_Reader ini)
        {
            BASE @base = new();
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    string? name = ini.get_value_string();
                    @base.id = new ID_String(name);
                    @base.nickname = new CacheString(name);
                }
                else if (ini.is_value("strid_name"))
                {
                    @base.stridName = (uint)ini.get_value_int(0);
                }
                else if (ini.is_value("file"))
                {
                    @base.file = new CacheString(ini.get_value_string());
                }
                else if (ini.is_value("system"))
                {
                    @base.system = new ID_String(ini.get_value_string());
                }
                else if (ini.is_value("BGCS_base_run_by"))
                {
                    @base.baseRunBy = ini.get_value_string();
                }
                else if (ini.is_value("autosave_forbidden"))
                {
                    @base.autosaveForbidden = ini.get_value_bool(0);
                }
                else
                {
                    foreach (read_base_IdValue value in read_base_ID_VALUES)
                    {
                        if (ini.is_value(value.name))
                        {
                            value.member(@base) = CreateID(ini.get_value_string());
                            break;
                        }
                    }
                }
            }

            if ((@base.id.id & ID_MASK) != 0)
            {
                if (!bases.emplace(@base.get_id(), @base).second)
                {
                    COMMON_ERROR("Common/Systems.cpp", 2413, "%s", "Failed to insert new base into system DB due to ID collision.\n");
                }
            }
            else
            {
                COMMON_ERROR("Common/Systems.cpp", 2418, "Failed to insert base \"%s\" into system DB due to invalid ID.\n", @base.nickname.get_string());
            }
        }

        public Universe.ISystem? get_system(uint id)
        {
            if ((id & ID_MASK) == 0)
            {
                return null;
            }
            StdMap<uint, SYSTEM>.Iterator it = systems.find(id);
            if (it == systems.end())
            {
                COMMON_WARNING("Common/Systems.cpp", 2431, "get_system(%#X) failed.\n", id);
                return null;
            }
            return it.Value.second;
        }

        public uint get_system_id(string? name)
        {
            uint id = CreateID(name);
            if (systems.find(id) == systems.end())
            {
                COMMON_WARNING("Common/Systems.cpp", 2442, "get_system(%s) failed.\n", name);
                return 0;
            }
            return id;
        }

        public Universe.IBase? get_base(uint id)
        {
            if ((id & ID_MASK) == 0)
            {
                return null;
            }
            StdMap<uint, BASE>.Iterator it = bases.find(id);
            if (it == bases.end())
            {
                COMMON_WARNING("Common/Systems.cpp", 2457, "get_base(%#X) failed.\n", id);
                return null;
            }
            return it.Value.second;
        }

        public uint get_base_id(string? name)
        {
            uint id = CreateID(name);
            if (bases.find(id) == bases.end())
            {
                COMMON_WARNING("Common/Systems.cpp", 2468, "get_base(%s) failed.\n", name);
                return 0;
            }
            return id;
        }
    }
}
