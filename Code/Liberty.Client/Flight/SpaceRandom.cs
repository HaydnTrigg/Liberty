namespace Liberty.Client.Flight;

public static class SpaceRandom
{
    public static double NextFraction()
    {
        return GameRandom.NextSingle();
    }

    public static float Range(float low, float high)
    {
        return (float)(low + (high - low) * NextFraction());
    }

    public static float NextBelow(float limit)
    {
        return GameRandom.NextSingle() * limit;
    }
}
