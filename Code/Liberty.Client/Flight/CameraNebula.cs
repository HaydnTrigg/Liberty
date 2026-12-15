using System;

namespace Liberty.Client.Flight;

public static class CameraNebula
{
    public static INebula? Current;
    public static INebula RequiredCurrent => Current ?? throw new InvalidOperationException("The camera is in no nebula.");
    public static float FadeDistanceSquared = 0.0f;
    public static NebulaView State = NebulaView.None;
}
