using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

public sealed class CatmullRomCurve : ParameterCurve
{
    public override float Evaluate(float time)
    {
        IReadOnlyList<Key> sorted = SortedKeys;
        for (int keyIndex = 0; keyIndex < sorted.Count; keyIndex++)
        {
            Key key = sorted[keyIndex];
            if (key.Time > time)
            {
                if (keyIndex == 0)
                {
                    break;
                }

                Key previous = sorted[keyIndex - 1];
                float point1 = previous.Value;
                float point2 = key.Value;
                float point0 = keyIndex >= 2 ? sorted[keyIndex - 2].Value : point1;
                float point3 = keyIndex + 1 < sorted.Count ? sorted[keyIndex + 1].Value : point2;

                float fraction = (float)(((double)time - previous.Time) / ((double)key.Time - previous.Time));
                return Spline(point0, point1, point2, point3, fraction);
            }
            if (key.Time == time)
            {
                return key.Value;
            }
        }
        return 0;
    }

    private static float Spline(double point0, double point1, double point2, double point3, double fraction)
    {
        double fractionSquared = fraction * fraction;
        double fractionCubed = fraction * fractionSquared;
        return (float)(((fractionCubed * (-point0 + (point1 * 3) - (point2 * 3) + point3)) +
            (fractionSquared * ((point0 * 2) - (point1 * 5) + (point2 * 4) - point3)) +
            (fraction * (-point0 + point2)) +
            (point1 * 2)) * 0.5);
    }
}
