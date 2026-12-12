namespace Liberty.Client.Flight;

public static class SpaceMath
{
    private const float HalfPi = MathConstants.Pi / 2.0f;

    public static float HeadingAngle(float x, float y)
    {
        float absoluteX = global::System.MathF.Abs(x);
        float absoluteY = global::System.MathF.Abs(y);
        if (x == 0.0f && y == 0.0f)
        {
            return 0.0f;
        }

        if (absoluteX > absoluteY)
        {
            float angle = global::System.MathF.Atan(y / absoluteX);
            if (x > 0.0f)
            {
                return angle - HalfPi;
            }
            return HalfPi - angle;
        }

        float heading = global::System.MathF.Atan(-(x / absoluteY));
        if (y < 0.0f)
        {
            if (heading > 0.0f)
            {
                return MathConstants.Pi - heading;
            }
            return -MathConstants.Pi - heading;
        }
        return heading;
    }
}
