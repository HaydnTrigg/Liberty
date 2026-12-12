namespace Liberty.Client.Flight;

public static class CameraNebula
{
    public const int None = 0;
    public const int Near = 1;
    public const int Inside = 2;

    public static INebula? Current;
    public static float FadeDistanceSquared = 0.0f;
    public static int State = 0;
}
