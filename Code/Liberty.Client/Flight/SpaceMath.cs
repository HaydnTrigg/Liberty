using System;

namespace Liberty.Client.Flight;

public static class SpaceMath
{
    public static float HeadingAngle(float x, float y)
    {
        float absoluteX = MathF.Abs(x);
        float absoluteY = MathF.Abs(y);
        if (x == 0.0f && y == 0.0f)
        {
            return 0.0f;
        }

        if (absoluteX > absoluteY)
        {
            float angle = MathF.Atan(y / absoluteX);
            if (x > 0.0f)
            {
                return angle - MathConstants.HalfPi;
            }
            return MathConstants.HalfPi - angle;
        }

        float heading = MathF.Atan(-(x / absoluteY));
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
