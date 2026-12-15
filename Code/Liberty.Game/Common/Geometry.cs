namespace Liberty.Game.Common;

public static class Geometry
{
    public class Sphere
    {
        public Sphere()
        {
        }

        public Sphere(in Vector sphereCenter, float sphereRadius)
        {
            Center = sphereCenter;
            Radius = sphereRadius;
        }

        public Vector Center;
        public float Radius;
    }

    public class Plane
    {
        public Plane()
        {
            Normal = new Vector(0.0f, 0.0f, 0.0f);
            Offset = 0.0f;
        }

        public PlaneSide Classify(in Vector point, float sphereRadius)
        {
            float distance = Distance(point);
            if (distance > sphereRadius)
            {
                return PlaneSide.Front;
            }
            if (distance < -sphereRadius)
            {
                return PlaneSide.Behind;
            }
            return PlaneSide.Touching;
        }

        public void Set(in Vector point, in Vector normal)
        {
            Normal = normal;
            Normal.Normalize();
            Offset = Vector.Dot(point, Normal);
        }

        public float Distance(in Vector point)
        {
            return Vector.Dot(point, Normal) - Offset;
        }

        public Vector Normal;
        public float Offset;
    }

    public class Frustum
    {
        public Frustum(in Transform eye, float horizontalFov, float verticalFov, float farDistance)
        {
            Transform = eye;
            HorizontalFov = horizontalFov;
            VerticalFov = verticalFov;
            FarDistance = farDistance;
        }

        public Transform Transform = Transform.Identity;
        public float HorizontalFov;
        public float VerticalFov;
        public float FarDistance;

        public Geometry.Plane GetPlane(int side)
        {
            Vector point = default;
            Vector normal = default;
            switch (side)
            {
                case 0:
                    point = Transform.Translation;
                    normal = -Transform.Orientation.GetK();
                    break;

                case 1:
                    point = Transform.Translation - Transform.Orientation.GetK() * FarDistance;
                    normal = Transform.Orientation.GetK();
                    break;

                case 2:
                    point = Transform.Translation;
                    normal = Rotate(-Transform.Orientation.GetK(), Transform.Orientation.GetJ(), HorizontalFov * 0.5f - MathConstants.Pi / 2);
                    break;

                case 3:
                    point = Transform.Translation;
                    normal = Rotate(-Transform.Orientation.GetK(), Transform.Orientation.GetJ(), MathConstants.Pi / 2 - HorizontalFov * 0.5f);
                    break;

                case 4:
                    point = Transform.Translation;
                    normal = Rotate(-Transform.Orientation.GetK(), Transform.Orientation.GetI(), VerticalFov * 0.5f - MathConstants.Pi / 2);
                    break;

                case 5:
                    point = Transform.Translation;
                    normal = Rotate(-Transform.Orientation.GetK(), Transform.Orientation.GetI(), MathConstants.Pi / 2 - VerticalFov * 0.5f);
                    break;

                default:
                    point = normal = new Vector(0.0f, 0.0f, 0.0f);
                    break;
            }

            Plane plane = new();
            plane.Set(point, normal);
            return plane;
        }
    }

    internal class Segment
    {
        public Segment(in Vector segmentStart, in Vector segmentEnd)
        {
            Start = segmentStart;
            End = segmentEnd;
        }

        public Vector Start;
        public Vector End;
    }

    internal class Ellipsoid
    {
        public Transform Transform = Transform.Identity;
        public Vector Radii;
    }

    internal class Box
    {
        public Transform Transform = Transform.Identity;
        public Vector Size;
    }

    internal class Cylinder
    {
        public Transform Transform = Transform.Identity;
        public float Radius;
        public float Height;
    }

    internal class Ring
    {
        public Transform Transform = Transform.Identity;
        public float Outer;
        public float Inner;
        public float Height;
    }

    internal class OrientedBox
    {
        public OrientedBox(in Transform boxTransform, in Vector boxExtent)
        {
            Transform = boxTransform;
            Extent = boxExtent;
        }

        public bool ClosestPoint(in Vector point, ref Vector closest)
        {
            bool outside = false;

            float beyondX = global::System.MathF.Abs(point.X) - Extent.X;
            if (beyondX >= 0.0f)
            {
                closest.X = (float)global::System.Math.CopySign((double)Extent.X, (double)point.X);
                outside = true;
            }
            else
            {
                closest.X = point.X;
            }

            float beyondY = global::System.MathF.Abs(point.Y) - Extent.Y;
            if (beyondY >= 0.0f)
            {
                closest.Y = (float)global::System.Math.CopySign((double)Extent.Y, (double)point.Y);
                outside = true;
            }
            else
            {
                closest.Y = point.Y;
            }

            float beyondZ = global::System.MathF.Abs(point.Z) - Extent.Z;
            if (beyondZ >= 0.0f)
            {
                closest.Z = (float)global::System.Math.CopySign((double)Extent.Z, (double)point.Z);
                outside = true;
            }
            else
            {
                closest.Z = point.Z;
            }

            if (!outside)
            {
                if (beyondX >= beyondY)
                {
                    if (beyondX >= beyondZ)
                    {
                        closest.X = (float)global::System.Math.CopySign((double)Extent.X, (double)point.X);
                    }
                    else
                    {
                        closest.Z = (float)global::System.Math.CopySign((double)Extent.Z, (double)point.Z);
                    }
                }
                else if (beyondY >= beyondZ)
                {
                    closest.Y = (float)global::System.Math.CopySign((double)Extent.Y, (double)point.Y);
                }
                else
                {
                    closest.Z = (float)global::System.Math.CopySign((double)Extent.Z, (double)point.Z);
                }
            }
            return outside;
        }

        public Vector GetClosestPoint(in Vector point)
        {
            Vector local = Matrix3.TransposeMultiply(Transform.Orientation, point - Transform.Translation);
            Vector closest = default;
            ClosestPoint(local, ref closest);
            return Transform * closest;
        }

        public float GetDistanceSquared(in Vector point)
        {
            Vector local = Matrix3.TransposeMultiply(Transform.Orientation, point - Transform.Translation);
            Vector closest = default;
            bool outside = ClosestPoint(local, ref closest);
            float distance = (local - closest).MagnitudeSquared();
            return outside ? distance : -distance;
        }

        public Transform Transform = Transform.Identity;
        public Vector Extent;
    }

    internal class ScaledEllipsoid
    {
        public ScaledEllipsoid(in Transform ellipsoidTransform, in Vector ellipsoidRadii)
        {
            Transform = ellipsoidTransform;
            SetRadii(ellipsoidRadii);
        }

        public void SetRadii(in Vector ellipsoidRadii)
        {
            Scaled = Transform.Orientation;
            Radii = ellipsoidRadii;
            global::System.Span<float> scales = [Radii.X * Radii.X, Radii.Y * Radii.Y, Radii.Z * Radii.Z];
            for (int column = 0; column < 3; column++)
            {
                for (int row = 0; row < 3; row++)
                {
                    Scaled[row, column] *= scales[column];
                }
            }
        }

        public float GetMinRadius()
        {
            if (Radii.X < Radii.Y)
            {
                return Radii.X < Radii.Z ? Radii.X : Radii.Z;
            }
            return Radii.Y < Radii.Z ? Radii.Y : Radii.Z;
        }

        public float GetRadius(in Vector direction)
        {
            double radiusXSquared = Radii.X * Radii.X;
            double radiusYSquared = Radii.Y * Radii.Y;
            double radiusZSquared = Radii.Z * Radii.Z;
            double termX = direction.X * direction.X * radiusZSquared * radiusYSquared;
            double termZ = direction.Z * direction.Z * radiusYSquared * radiusXSquared;
            double termY = direction.Y * direction.Y * radiusZSquared * radiusXSquared;
            double denominator = termX + termZ + termY;
            double numerator = denominator * (radiusXSquared * (radiusYSquared * radiusZSquared));
            if (numerator > 0.0001)
            {
                return (float)(global::System.Math.Sqrt(numerator) / denominator);
            }
            return 0.0f;
        }

        public float GetDistance(in Vector point)
        {
            Vector offset = point - Transform.Translation;
            float distance = offset.Magnitude();
            if (distance < 0.0001)
            {
                return -GetMinRadius();
            }
            offset *= (float)(1.0 / distance);
            offset = Matrix3.TransposeMultiply(Transform.Orientation, offset);
            return distance - GetRadius(offset);
        }

        public PlaneSide Classify(Geometry.Plane plane)
        {
            Vector reach = Scaled.Transpose() * plane.Normal;
            float distance = Vector.Dot(Transform.Translation, plane.Normal) - plane.Offset;
            if (distance * distance >= Vector.Dot(reach, plane.Normal))
            {
                return distance < 0.0f ? PlaneSide.Behind : PlaneSide.Front;
            }
            return PlaneSide.Touching;
        }

        public Transform Transform = Transform.Identity;
        public Vector Radii;
        public Matrix3 Scaled;
    }

    internal static bool Intersect(Geometry.Sphere sphere, Geometry.Segment segment, ref Vector point)
    {
        Vector direction = segment.End - segment.Start;
        Vector relative = segment.Start - sphere.Center;
        float quadraticTerm = direction.MagnitudeSquared();
        float linearTerm = Vector.Dot(relative, direction);
        float discriminant = linearTerm * linearTerm - (relative.MagnitudeSquared() - sphere.Radius * sphere.Radius) * quadraticTerm;
        if (discriminant > 0.0)
        {
            float root = global::System.MathF.Sqrt(discriminant);
            float inverse = (float)(1.0 / quadraticTerm);
            float entryFraction = (-linearTerm - root) * inverse;
            float exitFraction = (root - linearTerm) * inverse;
            if (entryFraction > 1.0 || exitFraction < 0.0)
            {
                return false;
            }
            point = segment.Start + direction * (entryFraction >= 0.0f ? entryFraction : exitFraction);
            return true;
        }
        if (discriminant == 0.0)
        {
            float touchFraction = -(linearTerm / quadraticTerm);
            if (touchFraction >= 0.0 && touchFraction <= 1.0)
            {
                point = segment.Start + direction * touchFraction;
                return true;
            }
        }
        return false;
    }

    internal static bool Intersect(Geometry.Ellipsoid ellipsoid, Geometry.Segment segment, ref Vector point)
    {
        Vector start = Matrix3.TransposeMultiply(ellipsoid.Transform.Orientation, segment.Start - ellipsoid.Transform.Translation);
        Vector end = Matrix3.TransposeMultiply(ellipsoid.Transform.Orientation, segment.End - ellipsoid.Transform.Translation);
        ref readonly Vector radii = ref ellipsoid.Radii;
        Geometry.Segment unitSegment = new(new Vector(start.X * (1.0f / radii.X), start.Y * (1.0f / radii.Y), start.Z * (1.0f / radii.Z)),
            new Vector(end.X * (1.0f / radii.X), end.Y * (1.0f / radii.Y), end.Z * (1.0f / radii.Z)));

        if (!Geometry.Intersect(new Geometry.Sphere(new Vector(0.0f, 0.0f, 0.0f), 1.0f), unitSegment, ref point))
        {
            return false;
        }
        point = new Vector(point.X * radii.X, point.Y * radii.Y, point.Z * radii.Z);
        point = ellipsoid.Transform.Orientation * point;
        point = ellipsoid.Transform.Translation + point;
        return true;
    }

    internal static bool Intersect(Geometry.Cylinder cylinder, Geometry.Segment segment, ref Vector point)
    {
        Vector start = Matrix3.TransposeMultiply(cylinder.Transform.Orientation, segment.Start - cylinder.Transform.Translation);
        Vector end = Matrix3.TransposeMultiply(cylinder.Transform.Orientation, segment.End - cylinder.Transform.Translation);
        float half = (float)(cylinder.Height * 0.5);
        float nearest = 2.0f;

        IntersectCylinderSide(start, end, cylinder.Radius, half, ref nearest);

        Vector direction = Matrix3.TransposeMultiply(cylinder.Transform.Orientation, segment.End - segment.Start);
        float radiusSquared = cylinder.Radius * cylinder.Radius;
        IntersectCap(start, end, direction, -half, radiusSquared, -1.0f, ref nearest);
        IntersectCap(start, end, direction, half, radiusSquared, -1.0f, ref nearest);

        if (nearest >= 0.0f && nearest <= 1.0)
        {
            point = segment.Start + nearest * (segment.End - segment.Start);
            return true;
        }
        return false;
    }

    internal static bool Intersect(Geometry.Ring ring, Geometry.Segment segment, ref Vector point)
    {
        Vector start = Matrix3.TransposeMultiply(ring.Transform.Orientation, segment.Start - ring.Transform.Translation);
        Vector end = Matrix3.TransposeMultiply(ring.Transform.Orientation, segment.End - ring.Transform.Translation);
        float half = (float)(ring.Height * 0.5);
        float nearest = 2.0f;

        IntersectCylinderSide(start, end, ring.Outer, half, ref nearest);
        IntersectCylinderSide(start, end, ring.Inner, half, ref nearest);

        Vector direction = Matrix3.TransposeMultiply(ring.Transform.Orientation, segment.End - segment.Start);
        float outerSquared = ring.Outer * ring.Outer;
        float innerSquared = ring.Inner * ring.Inner;
        IntersectCap(start, end, direction, -half, outerSquared, innerSquared, ref nearest);
        IntersectCap(start, end, direction, half, outerSquared, innerSquared, ref nearest);

        if (nearest >= 0.0f && nearest <= 1.0)
        {
            point = segment.Start + (segment.End - segment.Start) * nearest;
            return true;
        }
        return false;
    }

    internal static bool Intersect(Geometry.Box box, Geometry.Segment segment, ref Vector point)
    {
        Vector start = Matrix3.TransposeMultiply(box.Transform.Orientation, segment.Start - box.Transform.Translation);
        Vector end = Matrix3.TransposeMultiply(box.Transform.Orientation, segment.End - box.Transform.Translation);
        global::System.Span<float> half = [(float)(box.Size.X * 0.5), (float)(box.Size.Y * 0.5),
            (float)(box.Size.Z * 0.5)];
        if (global::System.Math.Abs((double)start.X) < half[0] && global::System.Math.Abs((double)start.Y) < half[1] &&
            global::System.Math.Abs((double)start.Z) < half[2])
        {
            point = segment.Start;
            return true;
        }

        Vector direction = Matrix3.TransposeMultiply(box.Transform.Orientation, segment.End - segment.Start);
        float nearest = 2.0f;
        for (int axis = 0; axis < 3; axis++)
        {
            IntersectBoxFace(start, end, direction, half, axis, ref nearest);
        }

        if (nearest <= 1.0)
        {
            point = segment.Start + (segment.End - segment.Start) * nearest;
            return true;
        }
        return false;
    }

    internal static void IntersectCylinderSide(in Vector start, in Vector end, float radius, float half, ref float nearest)
    {
        float deltaX = end.X - start.X;
        float deltaZ = end.Z - start.Z;
        float quadraticTerm = deltaZ * deltaZ + deltaX * deltaX;
        float linearTerm = (start.Z * deltaZ + start.X * deltaX) * 2.0f;
        float discriminant = linearTerm * linearTerm - (start.Z * start.Z + start.X * start.X - radius * radius) * quadraticTerm * 4.0f;
        float deltaY = end.Y - start.Y;
        if (discriminant > 0.0f)
        {
            float root = global::System.MathF.Sqrt(discriminant);
            float entryFraction = (-linearTerm - root) / (quadraticTerm + quadraticTerm);
            float exitFraction = (root - linearTerm) / (quadraticTerm + quadraticTerm);
            if (entryFraction >= 0.0 && entryFraction <= nearest && global::System.Math.Abs((double)(deltaY * entryFraction + start.Y)) <= half)
            {
                nearest = exitFraction >= 0.0 && exitFraction <= entryFraction && global::System.Math.Abs((double)(exitFraction * deltaY + start.Y)) <= half ? exitFraction : entryFraction;
            }
            else if (exitFraction >= 0.0 && exitFraction <= nearest && global::System.Math.Abs((double)(deltaY * exitFraction + start.Y)) <= half)
            {
                nearest = exitFraction;
            }
        }
        else if (discriminant == 0.0f)
        {
            float touchFraction = -linearTerm / (quadraticTerm + quadraticTerm);
            if (touchFraction >= 0.0 && touchFraction <= nearest && global::System.Math.Abs((double)(deltaY * touchFraction + start.Y)) <= half)
            {
                nearest = touchFraction;
            }
        }
    }

    internal static void IntersectCap(in Vector start, in Vector end, in Vector direction, float capY, float outerSquared, float innerSquared, ref float nearest)
    {
        float heightToCap = capY - start.Y;
        if (!((direction.Y > 0.0f && heightToCap > 0.0f) || (direction.Y < 0.0f && heightToCap < 0.0f)))
        {
            return;
        }
        float capFraction = heightToCap / direction.Y;
        if (capFraction > 0.0f && capFraction < nearest)
        {
            Vector capPoint = start + capFraction * (end - start);
            float axisDistanceSquared = capPoint.X * capPoint.X + capPoint.Z * capPoint.Z;
            if (axisDistanceSquared < outerSquared && axisDistanceSquared > innerSquared)
            {
                nearest = capFraction;
            }
        }
    }

    internal static void IntersectBoxFace(in Vector start, in Vector end, in Vector direction, global::System.ReadOnlySpan<float> half, int axis, ref float nearest)
    {
        global::System.Span<float> startCoordinates = stackalloc float[3];
        start.CopyTo(startCoordinates);
        global::System.Span<float> directionCoordinates = stackalloc float[3];
        direction.CopyTo(directionCoordinates);
        float toFace;
        if (directionCoordinates[axis] > 0.0f)
        {
            toFace = -half[axis] - startCoordinates[axis];
            if (!(toFace > 0.0f))
            {
                return;
            }
        }
        else if (directionCoordinates[axis] < 0.0f)
        {
            toFace = half[axis] - startCoordinates[axis];
            if (!(toFace < 0.0f))
            {
                return;
            }
        }
        else
        {
            return;
        }

        float faceFraction = toFace / directionCoordinates[axis];
        if (faceFraction < nearest)
        {
            Vector hit = start + (end - start) * faceFraction;
            global::System.Span<float> hitCoordinates = stackalloc float[3];
            hit.CopyTo(hitCoordinates);
            int firstOtherAxis = (axis + 1) % 3;
            int secondOtherAxis = (axis + 2) % 3;
            if (global::System.Math.Abs((double)hitCoordinates[firstOtherAxis]) < half[firstOtherAxis] && global::System.Math.Abs((double)hitCoordinates[secondOtherAxis]) < half[secondOtherAxis])
            {
                nearest = faceFraction;
            }
        }
    }

    internal static float Diagonal(float x, float y, float z)
    {
        return global::System.MathF.Sqrt(x * x + y * y + z * z);
    }

    internal static float CylinderBoundingRadius(double radius, double height)
    {
        return (float)global::System.Math.Sqrt(radius * radius + height * height * 0.25);
    }

    internal static bool TryNormalize(ref Vector vector)
    {
        float length = vector.Magnitude();
        if (length < Epsilon)
        {
            return false;
        }
        vector *= (float)(1.0 / length);
        return true;
    }

    internal static Vector Rotate(in Vector vector, in Vector axis, float angle)
    {
        Quaternion turn = new(axis, angle);
        Vector turnVector = new(turn.X, turn.Y, turn.Z);
        return (turn.W * turn.W * 2.0f - 1.0f) * vector + (Vector.Dot(turnVector, vector) * 2.0f) * turnVector - (turn.W * 2.0f) * Vector.Cross(vector, turnVector);
    }

    internal static bool FrustumCullSphere(Geometry.Frustum frustum, Geometry.Sphere sphere)
    {
        for (int side = 0; side < 6; side++)
        {
            if (frustum.GetPlane(side).Classify(sphere.Center, sphere.Radius) == PlaneSide.Behind)
            {
                return true;
            }
        }
        return false;
    }

    internal static bool FrustumCullEllipsoid(Geometry.Frustum frustum, Geometry.ScaledEllipsoid ellipsoid)
    {
        global::System.Span<PlaneSide> sides = stackalloc PlaneSide[6];
        for (int side = 0; side < 6; side++)
        {
            sides[side] = ellipsoid.Classify(frustum.GetPlane(side));
            if (sides[side] == PlaneSide.Behind)
            {
                return true;
            }
        }
        if (sides[1] != PlaneSide.Touching)
        {
            return false;
        }

        bool cutsLeft = sides[2] == PlaneSide.Touching;
        bool cutsRight = sides[3] == PlaneSide.Touching;
        bool cutsTop = sides[4] == PlaneSide.Touching;
        bool cutsBottom = sides[5] == PlaneSide.Touching;
        float depth = frustum.FarDistance;
        Vector back = -frustum.Transform.Orientation.GetK();
        Geometry.Plane plane = new();

        if (cutsLeft != cutsRight)
        {
            float half = (float)(global::System.Math.Tan(frustum.HorizontalFov * 0.5) * frustum.FarDistance);
            Vector edge = frustum.Transform.Translation + back * depth;
            float angle;
            if (cutsLeft)
            {
                edge += frustum.Transform.Orientation.GetI() * -half;
                angle = (float)((frustum.HorizontalFov + MathConstants.Pi) * -0.5);
            }
            else
            {
                edge += frustum.Transform.Orientation.GetI() * half;
                angle = (float)((frustum.HorizontalFov + MathConstants.Pi) * 0.5);
            }
            for (int step = 1; step < EdgeSteps; step++)
            {
                float turn = step * angle / EdgeSteps;
                plane.Set(edge, new Vector(global::System.MathF.Sin(turn), 0.0f, -global::System.MathF.Cos(turn)));
                if (ellipsoid.Classify(plane) == PlaneSide.Front)
                {
                    return true;
                }
            }
        }

        if (cutsTop != cutsBottom)
        {
            float half = (float)(global::System.Math.Tan(frustum.VerticalFov * 0.5) * frustum.FarDistance);
            Vector edge = frustum.Transform.Translation + back * depth;
            float angle;
            if (cutsTop)
            {
                edge += frustum.Transform.Orientation.GetJ() * half;
                angle = (float)((frustum.VerticalFov + MathConstants.Pi) * 0.5);
            }
            else
            {
                edge += frustum.Transform.Orientation.GetJ() * -half;
                angle = (float)((frustum.VerticalFov + MathConstants.Pi) * -0.5);
            }
            for (int step = 1; step < EdgeSteps; step++)
            {
                float turn = step * angle / EdgeSteps;
                plane.Set(edge, new Vector(0.0f, global::System.MathF.Sin(turn), -global::System.MathF.Cos(turn)));
                if (ellipsoid.Classify(plane) == PlaneSide.Front)
                {
                    return true;
                }
            }
        }
        return false;
    }

    internal const float Epsilon = 0.0001f;

    internal const int EdgeSteps = 5;

    public static bool FrustumCull(Geometry.Frustum frustum, Universe.Zone? zone)
    {
        if (zone == null)
        {
            return false;
        }
        if (zone.GetShape() == ZoneShape.Ellipsoid)
        {
            return Geometry.FrustumCullEllipsoid(frustum, new Geometry.ScaledEllipsoid(zone.GetTransform(), zone.GetSize()));
        }
        return Geometry.FrustumCullSphere(frustum, new Geometry.Sphere(zone.GetPosition(), zone.GetRadius()));
    }

    public static bool SphereCull(Geometry.Sphere sphere, Universe.Zone? zone)
    {
        if (zone == null)
        {
            return false;
        }

        switch (zone.GetShape())
        {
            case ZoneShape.Ellipsoid:
                return !(new Geometry.ScaledEllipsoid(zone.GetTransform(), zone.GetSize()).GetDistance(sphere.Center) < sphere.Radius);

            case ZoneShape.Box:
                return !(new Geometry.OrientedBox(zone.GetTransform(), zone.GetSize() * 0.5f).GetDistanceSquared(sphere.Center) <
                    sphere.Radius * sphere.Radius);

            case ZoneShape.Cylinder:
                {
                    Vector size = zone.GetSize();
                    Vector extent = new(size.X, (float)(size.Y * 0.5), size.X);
                    return !(new Geometry.OrientedBox(zone.GetTransform(), extent).GetDistanceSquared(sphere.Center) < sphere.Radius * sphere.Radius);
                }

            default:
                {
                    ref readonly Vector center = ref zone.GetPosition();
                    float offsetX = sphere.Center.X - center.X;
                    float offsetY = sphere.Center.Y - center.Y;
                    float offsetZ = sphere.Center.Z - center.Z;
                    float reach = zone.GetRadius() + sphere.Radius;
                    return !(offsetX * offsetX + offsetZ * offsetZ + offsetY * offsetY < reach * reach);
                }
        }
    }
}
