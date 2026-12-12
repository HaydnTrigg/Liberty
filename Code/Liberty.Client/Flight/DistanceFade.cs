namespace Liberty.Client.Flight;

public struct DistanceFade
{
    public float Approach(float target, float seconds)
    {
        if (Level < target)
        {
            Level += seconds * Rate;
            if (Level > target)
            {
                Level = target;
            }
        }
        else if (Level > target)
        {
            Level -= seconds * Rate;
            if (Level < target)
            {
                Level = target;
            }
        }
        return Level;
    }

    public float FarDistance;
    public float NearDistance;
    public float Level;
    public float Rate;

    public DistanceFade()
    {
        Level = 1.0f;
    }

    public void Set(float rate, float firstDistance, float secondDistance)
    {
        FarDistance = secondDistance;
        NearDistance = firstDistance;
        if (firstDistance > secondDistance)
        {
            NearDistance = secondDistance;
            FarDistance = firstDistance;
        }

        this.Rate = rate > 0.0f ? rate : 0.0f;
    }

    public float Update(float seconds, in Vector point, Vector? otherPoint)
    {
        if (otherPoint is not Vector other)
        {
            return Approach(0.0f, seconds);
        }

        float distanceSquared = (point - other).MagnitudeSquared();

        if (distanceSquared >= FarDistance * FarDistance)
        {
            Approach(0.0f, seconds);
        }
        else if (distanceSquared <= NearDistance * NearDistance)
        {
            Approach(1.0f, seconds);
        }
        else
        {
            Approach((float)(1.0 - (global::System.Math.Sqrt(distanceSquared) - NearDistance) / (FarDistance - NearDistance)), seconds);
        }
        return Level;
    }
}
