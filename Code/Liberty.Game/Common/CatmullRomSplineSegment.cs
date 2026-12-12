namespace Liberty.Game.Common;

public class CatmullRomSplineSegment
{
    public Vector[] Points = new Vector[4];
    public uint Steps;

    public CatmullRomSplineSegment()
    {
        Steps = 20;
    }

    public Vector CalculateSplineVector(float fraction)
    {
        float fractionSquared = fraction * fraction;
        float fractionCubed = fractionSquared * fraction;
        return 0.5f * ((-Points[0] + 3.0f * Points[1] - 3.0f * Points[2] + Points[3]) * fractionCubed
            + (2.0f * Points[0] - 5.0f * Points[1] + 4.0f * Points[2] - Points[3]) * fractionSquared
            + (-Points[0] + Points[2]) * fraction
            + 2.0f * Points[1]);
    }

    public float GetSplineLength()
    {
        float result = 0.0f;
        Vector last = Points[1];

        for (uint stepIndex = 1; stepIndex <= Steps; stepIndex++)
        {
            Vector point = CalculateSplineVector((float)stepIndex / Steps);
            result += (point - last).Magnitude();
            last = point;
        }
        return result;
    }

    public float FindFractionNearPoint(in Vector point, float startFraction, float step)
    {
        float result = startFraction;
        float best = (CalculateSplineVector(startFraction) - point).MagnitudeSquared();

        while (true)
        {
            float next = result + step;
            float distance = (CalculateSplineVector(next) - point).MagnitudeSquared();
            if (distance > best)
            {
                break;
            }
            result = next;
            best = distance;
        }
        return result;
    }
}
