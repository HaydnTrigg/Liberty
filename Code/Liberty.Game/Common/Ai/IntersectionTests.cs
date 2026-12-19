using System;
using System.Runtime.CompilerServices;

namespace Liberty.Game.Common.Ai;

internal static class IntersectionTests
{
    public static bool IntersectSphere(in Vector origin, in Vector direction, in Vector center, float radius, out float distance)
    {
        Vector toCenter = center - origin;
        float alongRay = Vector.Dot(toCenter, direction);
        float discriminant = alongRay * alongRay - toCenter.MagnitudeSquared() + radius * radius;
        if (discriminant >= 0.0f)
        {
            float root = MathF.Sqrt(discriminant);
            float nearDistance = alongRay - root;
            float farDistance = alongRay + root;
            if (nearDistance < 0.0f)
            {
                if (farDistance >= 0.0f)
                {
                    distance = farDistance;
                    return true;
                }
            }
            else if (farDistance < 0.0f)
            {
                distance = nearDistance;
                return true;
            }
            else
            {
                distance = nearDistance < farDistance ? nearDistance : farDistance;
                return true;
            }
        }
        distance = 0.0f;
        return false;
    }

    public static bool IntersectBox(in Vector origin, in Vector direction, in Transform transform, in BoxExtents extents, ref Vector hit, out bool inside)
    {
        OrientedBox box = new OrientedBox(transform, extents);

        inside = false;

        Vector offset = origin - box.Center;
        Span<float> directionDotAxis = stackalloc float[3];
        Span<float> absDirectionDotAxis = stackalloc float[3];
        for (int axis = 0; axis < 3; axis++)
        {
            directionDotAxis[axis] = Vector.Dot(direction, box.Axes[axis]);
            absDirectionDotAxis[axis] = MathF.Abs(directionDotAxis[axis]);
            float offsetDotAxis = Vector.Dot(offset, box.Axes[axis]);
            if (MathF.Abs(offsetDotAxis) > box.HalfExtents[axis] && offsetDotAxis * directionDotAxis[axis] >= 0.0f)
            {
                return false;
            }
        }

        Vector directionCrossOffset = Vector.Cross(direction, offset);

        if (MathF.Abs(Vector.Dot(directionCrossOffset, box.Axes[0])) > box.HalfExtents[1] * absDirectionDotAxis[2] + box.HalfExtents[2] * absDirectionDotAxis[1])
        {
            return false;
        }
        if (MathF.Abs(Vector.Dot(directionCrossOffset, box.Axes[1])) > box.HalfExtents[0] * absDirectionDotAxis[2] + box.HalfExtents[2] * absDirectionDotAxis[0])
        {
            return false;
        }
        if (MathF.Abs(Vector.Dot(directionCrossOffset, box.Axes[2])) > box.HalfExtents[1] * absDirectionDotAxis[0] + box.HalfExtents[0] * absDirectionDotAxis[1])
        {
            return false;
        }

        int pointCount = 0;
        Span<Vector> points = stackalloc Vector[2];
        FindRayBoxPoints(origin, direction, box, ref pointCount, points);
        if (pointCount == 1)
        {
            inside = true;
            hit = points[0];
            return true;
        }

        Vector toFirst = points[0] - origin;
        Vector toSecond = points[1] - origin;
        hit = toFirst.MagnitudeSquared() < toSecond.MagnitudeSquared() ? points[0] : points[1];
        return true;
    }

    public static bool BoxesCollide(in Transform transformA, in BoxExtents extentsA, in Transform transformB, in BoxExtents extentsB)
    {
        OrientedBox orientedA = new OrientedBox(transformA, extentsA);
        OrientedBox orientedB = new OrientedBox(transformB, extentsB);
        return OrientedBoxesOverlap(orientedA, orientedB);
    }

    public static bool IntersectCapsule(in Vector origin, in Vector direction, PathfindManager.Capsule capsule, ref Vector hit)
    {
        Span<float> hitParameters = stackalloc float[2];
        int hitCount = FindCapsuleIntersections(origin, direction, capsule, hitParameters);
        int frontHitCount = 0;
        Span<Vector> points = stackalloc Vector[2];
        for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
        {
            if (hitParameters[hitIndex] >= 0.0f)
            {
                points[frontHitCount++] = hitParameters[hitIndex] * direction + origin;
            }
        }
        hit = points[0];
        return frontHitCount > 0;
    }

    public static bool InCapsule(in Vector point, PathfindManager.Capsule capsule)
    {
        Vector offset = point - capsule.Axis.Start;
        float alongAxis = Vector.Dot(offset, capsule.Axis.Delta);
        if (alongAxis > 0.0f)
        {
            float axisLengthSquared = capsule.Axis.Delta.MagnitudeSquared();
            if (alongAxis >= axisLengthSquared)
            {
                offset -= capsule.Axis.Delta;
            }
            else
            {
                alongAxis /= axisLengthSquared;
                offset -= alongAxis * capsule.Axis.Delta;
            }
        }
        return offset.MagnitudeSquared() <= capsule.Radius * capsule.Radius;
    }

    [InlineArray(3)]
    internal struct BoxAxes
    {
        private Vector _element;
    }

    [InlineArray(3)]
    internal struct BoxHalfExtents
    {
        private float _element;
    }

    internal struct OrientedBox
    {
        public OrientedBox(in Transform transform, in BoxExtents extents)
        {
            Center = transform.Translation;
            Axes[0] = transform.Orientation.GetI();
            Axes[1] = transform.Orientation.GetJ();
            Axes[2] = transform.Orientation.GetK();
            HalfExtents[0] = MathF.Abs(extents.HighX - extents.LowX) * 0.5f;
            HalfExtents[1] = MathF.Abs(extents.HighY - extents.LowY) * 0.5f;
            HalfExtents[2] = MathF.Abs(extents.HighZ - extents.LowZ) * 0.5f;
            Vector lowCorner = new Vector(extents.LowX, extents.LowY, extents.LowZ);
            Center = transform.RotateTranslate(lowCorner + new Vector(HalfExtents[0], HalfExtents[1], HalfExtents[2]));
        }

        public Vector Center;
        public BoxAxes Axes;
        public BoxHalfExtents HalfExtents;
    }

    internal static bool ClipToSlab(float denominator, float numerator, ref float entry, ref float exit)
    {
        if (denominator > 0.0f)
        {
            if (numerator > denominator * exit)
            {
                return false;
            }
            if (numerator > denominator * entry)
            {
                entry = numerator / denominator;
            }
            return true;
        }
        if (denominator < 0.0f)
        {
            if (numerator > denominator * entry)
            {
                return false;
            }
            if (numerator > denominator * exit)
            {
                exit = numerator / denominator;
            }
            return true;
        }
        return numerator <= 0.0f;
    }

    internal static bool ClipLineToBox(in Vector origin, in Vector direction, ReadOnlySpan<float> halfExtents, ref float entry, ref float exit)
    {
        float originalEntry = entry;
        float originalExit = exit;

        bool notEntirelyClipped =
            IntersectionTests.ClipToSlab(+direction.X, -origin.X - halfExtents[0], ref entry, ref exit) &&
            IntersectionTests.ClipToSlab(-direction.X, +origin.X - halfExtents[0], ref entry, ref exit) &&
            IntersectionTests.ClipToSlab(+direction.Y, -origin.Y - halfExtents[1], ref entry, ref exit) &&
            IntersectionTests.ClipToSlab(-direction.Y, +origin.Y - halfExtents[1], ref entry, ref exit) &&
            IntersectionTests.ClipToSlab(+direction.Z, -origin.Z - halfExtents[2], ref entry, ref exit) &&
            IntersectionTests.ClipToSlab(-direction.Z, +origin.Z - halfExtents[2], ref entry, ref exit);

        return notEntirelyClipped && (entry != originalEntry || exit != originalExit);
    }

    internal static void FindRayBoxPoints(in Vector origin, in Vector direction, in IntersectionTests.OrientedBox box, ref int pointCount, Span<Vector> points)
    {
        Vector offset = origin - box.Center;
        Vector boxOrigin = new Vector(Vector.Dot(offset, box.Axes[0]), Vector.Dot(offset, box.Axes[1]),
            Vector.Dot(offset, box.Axes[2]));
        Vector boxDirection = new Vector(Vector.Dot(direction, box.Axes[0]), Vector.Dot(direction, box.Axes[1]), Vector.Dot(direction, box.Axes[2]));

        float entry = 0.0f;
        float exit = float.MaxValue;
        bool intersects = IntersectionTests.ClipLineToBox(boxOrigin, boxDirection, box.HalfExtents, ref entry, ref exit);

        if (intersects)
        {
            if (entry > 0.0f)
            {
                pointCount = 2;
                points[0] = entry * direction + origin;
                points[1] = exit * direction + origin;
            }
            else
            {
                pointCount = 1;
                points[0] = exit * direction + origin;
            }
        }
        else
        {
            pointCount = 0;
        }
    }

    internal static bool OrientedBoxesOverlap(in IntersectionTests.OrientedBox boxA, in IntersectionTests.OrientedBox boxB)
    {
        ReadOnlySpan<Vector> axesA = boxA.Axes;
        ReadOnlySpan<Vector> axesB = boxB.Axes;
        ReadOnlySpan<float> extentsA = boxA.HalfExtents;
        ReadOnlySpan<float> extentsB = boxB.HalfExtents;

        Vector centerOffset = boxB.Center - boxA.Center;

        Span<float> axisDots = stackalloc float[9];
        Span<float> absAxisDots = stackalloc float[9];
        Span<float> axisDotOffset = stackalloc float[3];
        float radiusA, radiusB, centerDistance;

        for (int axisA = 0; axisA < 3; axisA++)
        {
            axisDots[axisA * 3 + 0] = Vector.Dot(axesA[axisA], axesB[0]);
            axisDots[axisA * 3 + 1] = Vector.Dot(axesA[axisA], axesB[1]);
            axisDots[axisA * 3 + 2] = Vector.Dot(axesA[axisA], axesB[2]);
            axisDotOffset[axisA] = Vector.Dot(axesA[axisA], centerOffset);
            absAxisDots[axisA * 3 + 0] = MathF.Abs(axisDots[axisA * 3 + 0]);
            absAxisDots[axisA * 3 + 1] = MathF.Abs(axisDots[axisA * 3 + 1]);
            absAxisDots[axisA * 3 + 2] = MathF.Abs(axisDots[axisA * 3 + 2]);
            centerDistance = MathF.Abs(axisDotOffset[axisA]);
            radiusB = extentsB[0] * absAxisDots[axisA * 3 + 0] + extentsB[1] * absAxisDots[axisA * 3 + 1] + extentsB[2] * absAxisDots[axisA * 3 + 2];
            if (centerDistance > extentsA[axisA] + radiusB)
            {
                return false;
            }
        }

        for (int axisB = 0; axisB < 3; axisB++)
        {
            centerDistance = MathF.Abs(Vector.Dot(axesB[axisB], centerOffset));
            radiusA = extentsA[0] * absAxisDots[0 * 3 + axisB] + extentsA[1] * absAxisDots[1 * 3 + axisB] + extentsA[2] * absAxisDots[2 * 3 + axisB];
            if (centerDistance > radiusA + extentsB[axisB])
            {
                return false;
            }
        }

        centerDistance = MathF.Abs(axisDotOffset[2] * axisDots[1 * 3 + 0] - axisDotOffset[1] * axisDots[2 * 3 + 0]);
        radiusA = extentsA[1] * absAxisDots[2 * 3 + 0] + extentsA[2] * absAxisDots[1 * 3 + 0];
        radiusB = extentsB[1] * absAxisDots[0 * 3 + 2] + extentsB[2] * absAxisDots[0 * 3 + 1];
        if (centerDistance > radiusA + radiusB)
        {
            return false;
        }

        centerDistance = MathF.Abs(axisDotOffset[2] * axisDots[1 * 3 + 1] - axisDotOffset[1] * axisDots[2 * 3 + 1]);
        radiusA = extentsA[1] * absAxisDots[2 * 3 + 1] + extentsA[2] * absAxisDots[1 * 3 + 1];
        radiusB = extentsB[0] * absAxisDots[0 * 3 + 2] + extentsB[2] * absAxisDots[0 * 3 + 0];
        if (centerDistance > radiusA + radiusB)
        {
            return false;
        }

        centerDistance = MathF.Abs(axisDotOffset[2] * axisDots[1 * 3 + 2] - axisDotOffset[1] * axisDots[2 * 3 + 2]);
        radiusA = extentsA[1] * absAxisDots[2 * 3 + 2] + extentsA[2] * absAxisDots[1 * 3 + 2];
        radiusB = extentsB[0] * absAxisDots[0 * 3 + 1] + extentsB[1] * absAxisDots[0 * 3 + 0];
        if (centerDistance > radiusA + radiusB)
        {
            return false;
        }

        centerDistance = MathF.Abs(axisDotOffset[0] * axisDots[2 * 3 + 0] - axisDotOffset[2] * axisDots[0 * 3 + 0]);
        radiusA = extentsA[0] * absAxisDots[2 * 3 + 0] + extentsA[2] * absAxisDots[0 * 3 + 0];
        radiusB = extentsB[1] * absAxisDots[1 * 3 + 2] + extentsB[2] * absAxisDots[1 * 3 + 1];
        if (centerDistance > radiusA + radiusB)
        {
            return false;
        }

        centerDistance = MathF.Abs(axisDotOffset[0] * axisDots[2 * 3 + 1] - axisDotOffset[2] * axisDots[0 * 3 + 1]);
        radiusA = extentsA[0] * absAxisDots[2 * 3 + 1] + extentsA[2] * absAxisDots[0 * 3 + 1];
        radiusB = extentsB[0] * absAxisDots[1 * 3 + 2] + extentsB[2] * absAxisDots[1 * 3 + 0];
        if (centerDistance > radiusA + radiusB)
        {
            return false;
        }

        centerDistance = MathF.Abs(axisDotOffset[0] * axisDots[2 * 3 + 2] - axisDotOffset[2] * axisDots[0 * 3 + 2]);
        radiusA = extentsA[0] * absAxisDots[2 * 3 + 2] + extentsA[2] * absAxisDots[0 * 3 + 2];
        radiusB = extentsB[0] * absAxisDots[1 * 3 + 1] + extentsB[1] * absAxisDots[1 * 3 + 0];
        if (centerDistance > radiusA + radiusB)
        {
            return false;
        }

        centerDistance = MathF.Abs(axisDotOffset[1] * axisDots[0 * 3 + 0] - axisDotOffset[0] * axisDots[1 * 3 + 0]);
        radiusA = extentsA[0] * absAxisDots[1 * 3 + 0] + extentsA[1] * absAxisDots[0 * 3 + 0];
        radiusB = extentsB[1] * absAxisDots[2 * 3 + 2] + extentsB[2] * absAxisDots[2 * 3 + 1];
        if (centerDistance > radiusA + radiusB)
        {
            return false;
        }

        centerDistance = MathF.Abs(axisDotOffset[1] * axisDots[0 * 3 + 1] - axisDotOffset[0] * axisDots[1 * 3 + 1]);
        radiusA = extentsA[0] * absAxisDots[1 * 3 + 1] + extentsA[1] * absAxisDots[0 * 3 + 1];
        radiusB = extentsB[0] * absAxisDots[2 * 3 + 2] + extentsB[2] * absAxisDots[2 * 3 + 0];
        if (centerDistance > radiusA + radiusB)
        {
            return false;
        }

        centerDistance = MathF.Abs(axisDotOffset[1] * axisDots[0 * 3 + 2] - axisDotOffset[0] * axisDots[1 * 3 + 2]);
        radiusA = extentsA[0] * absAxisDots[1 * 3 + 2] + extentsA[1] * absAxisDots[0 * 3 + 2];
        radiusB = extentsB[0] * absAxisDots[2 * 3 + 1] + extentsB[1] * absAxisDots[2 * 3 + 0];
        if (centerDistance > radiusA + radiusB)
        {
            return false;
        }

        return true;
    }

    internal static void GenerateOrthonormalBasis(ref Vector firstPerpendicular, ref Vector secondPerpendicular, ref Vector axis, bool axisIsUnitLength)
    {
        if (!axisIsUnitLength)
        {
            axis.Normalize();
        }

        if (MathF.Abs(axis.X) >= MathF.Abs(axis.Y))
        {
            float inverseLength = FastMath.InverseSquareRoot(axis.X * axis.X + axis.Z * axis.Z);
            firstPerpendicular.X = -axis.Z * inverseLength;
            firstPerpendicular.Y = 0.0f;
            firstPerpendicular.Z = +axis.X * inverseLength;
        }
        else
        {
            float inverseLength = FastMath.InverseSquareRoot(axis.Y * axis.Y + axis.Z * axis.Z);
            firstPerpendicular.X = 0.0f;
            firstPerpendicular.Y = +axis.Z * inverseLength;
            firstPerpendicular.Z = -axis.Y * inverseLength;
        }

        secondPerpendicular = Vector.Cross(axis, firstPerpendicular);
    }

    internal static int FindCapsuleIntersections(in Vector origin, in Vector direction, PathfindManager.Capsule capsule, Span<float> hitParameters)
    {
        Vector firstPerpendicular = default, secondPerpendicular = default;
        Vector axis = capsule.Axis.Delta;
        float axisLengthSquared = axis.MagnitudeSquared();
        float axisLength = axisLengthSquared * FastMath.InverseSquareRoot(axisLengthSquared);
        axis.Normalize();
        IntersectionTests.GenerateOrthonormalBasis(ref firstPerpendicular, ref secondPerpendicular, ref axis, true);
        Vector localDirection = new Vector(Vector.Dot(firstPerpendicular, direction), Vector.Dot(secondPerpendicular, direction), Vector.Dot(axis, direction));
        float directionLengthSquared = localDirection.MagnitudeSquared();
        float inverseDirectionLength = 1.0f / (directionLengthSquared * FastMath.InverseSquareRoot(directionLengthSquared));
        Vector offset = origin - capsule.Axis.Start;
        Vector localOrigin = new Vector(Vector.Dot(firstPerpendicular, offset), Vector.Dot(secondPerpendicular, offset), Vector.Dot(axis, offset));
        float radiusSquared = capsule.Radius * capsule.Radius;

        float root, lineParameter, height;

        if (MathF.Abs(localDirection.Z) >= 0.999999999999)
        {
            height = radiusSquared - localOrigin.X * localOrigin.X - localOrigin.Y * localOrigin.Y;
            if (height >= 0.0f)
            {
                root = MathF.Sqrt(height);
                hitParameters[0] = -(localOrigin.Z + root) * inverseDirectionLength;
                hitParameters[1] = (axisLength - localOrigin.Z + root) * inverseDirectionLength;
                return 2;
            }
            return 0;
        }

        float quadraticA = localDirection.X * localDirection.X + localDirection.Y * localDirection.Y;
        float quadraticB = localOrigin.X * localDirection.X + localOrigin.Y * localDirection.Y;
        float quadraticC = localOrigin.X * localOrigin.X + localOrigin.Y * localOrigin.Y - radiusSquared;
        float discriminant = quadraticB * quadraticB - quadraticA * quadraticC;
        if (discriminant < 0.0f)
        {
            return 0;
        }

        int parameterCount = 0;

        if (discriminant > 0.0f)
        {
            root = MathF.Sqrt(discriminant);
            float inverseA = 1.0f / quadraticA;
            lineParameter = (-quadraticB - root) * inverseA;
            height = localOrigin.Z + lineParameter * localDirection.Z;
            if (0.0f <= height && height <= axisLength)
            {
                hitParameters[parameterCount++] = lineParameter * inverseDirectionLength;
            }

            lineParameter = (-quadraticB + root) * inverseA;
            height = localOrigin.Z + lineParameter * localDirection.Z;
            if (0.0f <= height && height <= axisLength)
            {
                hitParameters[parameterCount++] = lineParameter * inverseDirectionLength;
            }

            if (parameterCount == 2)
            {
                return 2;
            }
        }
        else
        {
            lineParameter = -quadraticB / quadraticA;
            height = localOrigin.Z + lineParameter * localDirection.Z;
            if (0.0f <= height && height <= axisLength)
            {
                hitParameters[0] = lineParameter * inverseDirectionLength;
                return 1;
            }
        }

        quadraticB += localOrigin.Z * localDirection.Z;
        quadraticC += localOrigin.Z * localOrigin.Z;
        discriminant = quadraticB * quadraticB - quadraticC;
        if (discriminant > 0.0f)
        {
            root = MathF.Sqrt(discriminant);
            lineParameter = -quadraticB - root;
            height = localOrigin.Z + lineParameter * localDirection.Z;
            if (height <= 0.0f)
            {
                hitParameters[parameterCount++] = lineParameter * inverseDirectionLength;
                if (parameterCount == 2)
                {
                    return 2;
                }
            }

            lineParameter = -quadraticB + root;
            height = localOrigin.Z + lineParameter * localDirection.Z;
            if (height <= 0.0f)
            {
                hitParameters[parameterCount++] = lineParameter * inverseDirectionLength;
                if (parameterCount == 2)
                {
                    return 2;
                }
            }
        }
        else if (discriminant == 0.0f)
        {
            lineParameter = -quadraticB;
            height = localOrigin.Z + lineParameter * localDirection.Z;
            if (height <= 0.0f)
            {
                hitParameters[parameterCount++] = lineParameter * inverseDirectionLength;
                if (parameterCount == 2)
                {
                    return 2;
                }
            }
        }

        quadraticB -= localDirection.Z * axisLength;
        quadraticC += axisLength * (axisLength - 2.0f * localOrigin.Z);
        discriminant = quadraticB * quadraticB - quadraticC;
        if (discriminant > 0.0f)
        {
            root = MathF.Sqrt(discriminant);
            lineParameter = -quadraticB - root;
            height = localOrigin.Z + lineParameter * localDirection.Z;
            if (height >= axisLength)
            {
                hitParameters[parameterCount++] = lineParameter * inverseDirectionLength;
                if (parameterCount == 2)
                {
                    return 2;
                }
            }

            lineParameter = -quadraticB + root;
            height = localOrigin.Z + lineParameter * localDirection.Z;
            if (height >= axisLength)
            {
                hitParameters[parameterCount++] = lineParameter * inverseDirectionLength;
                if (parameterCount == 2)
                {
                    return 2;
                }
            }
        }
        else if (discriminant == 0.0f)
        {
            lineParameter = -quadraticB;
            height = localOrigin.Z + lineParameter * localDirection.Z;
            if (height >= axisLength)
            {
                hitParameters[parameterCount++] = lineParameter * inverseDirectionLength;
                if (parameterCount == 2)
                {
                    return 2;
                }
            }
        }

        return parameterCount;
    }
}
