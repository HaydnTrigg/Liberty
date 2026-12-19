namespace Liberty.Client.Common;

public static class CameraDistances
{
    public static void ResetFarDistance()
    {
        FadeDistance = DefaultFadeDistance;
        FarDistance = DefaultFadeDistance + FadeRange;
    }

    public static void SetFarDistance(float distance)
    {
        if (distance <= FadeRange)
        {
            distance = FadeRange;
        }
        FarDistance = distance;
        FadeDistance = distance - FadeRange;
    }

    internal const float FadeRange = 1000.0f;
    internal const float DefaultFadeDistance = 20000.0f;

    public static readonly float MaxZFar = 250000.0f;

    public static float FarDistance = CameraDistances.DefaultFadeDistance + CameraDistances.FadeRange;

    public static float FadeDistance = CameraDistances.DefaultFadeDistance;
    public const float CockpitZNear = 0.05f;
    public const float CockpitZFar = 500.0f;
    public const float InterfaceZNear = 0.1f;
    public const float InterfaceZFar = 1000.0f;
}
