using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public static class SpaceGeometry
{
    public static float GetDistanceSquared(ObjectId firstObject, ObjectId secondObject)
    {
        Vector firstPosition = default;
        Vector secondPosition = default;
        Matrix3 orientation = default;

        if (!SpaceObjects.GetLocation(firstObject, ref firstPosition, ref orientation))
        {
            return -1.0f;
        }
        if (!SpaceObjects.GetLocation(secondObject, ref secondPosition, ref orientation))
        {
            return -1.0f;
        }
        return (firstPosition - secondPosition).MagnitudeSquared();
    }

    public static float GetDistanceSquared(ObjectId @object, Vector position)
    {
        Vector location = default;
        Matrix3 orientation = default;

        if (!SpaceObjects.GetLocation(@object, ref location, ref orientation))
        {
            return -1.0f;
        }
        return (location - position).MagnitudeSquared();
    }

    public static void GetRandomPlacement(in Transform origin, float angle, float distance, ref Transform placement)
    {
        Vector offset = new((float)(global::System.Math.Cos(angle) * distance), 0.0f, (float)(-(global::System.Math.Sin(angle) * distance)));
        placement.Translation = origin.RotateTranslate(offset);

        Vector forward = placement.Translation - origin.Translation;
        forward.Normalize();
        Vector right = Vector.Cross(new Vector(0.0f, 1.0f, 0.0f), forward);
        right.Normalize();
        Vector upward = -Vector.Cross(right, forward);

        placement.Orientation = new Matrix3(right.X, upward.X, forward.X, right.Y, upward.Y, forward.Y, right.Z, upward.Z, forward.Z);
    }
}
