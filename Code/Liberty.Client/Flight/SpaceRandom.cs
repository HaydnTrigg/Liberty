namespace Liberty.Client.Flight;

public static class SpaceRandom
{
    public static double NextFraction() => GameRandom.NextSingle();

    public static float Range(float low, float high) => (float)(low + (high - low) * NextFraction());

    public static float NextBelow(float limit) => GameRandom.NextSingle() * limit;
}
