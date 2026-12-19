using System;

namespace Liberty.Client.Flight;

public static class CameraNebula
{
    public static Nebulae.Nebula? Current;
    public static Nebulae.Nebula RequiredCurrent => Current ?? throw new InvalidOperationException("The camera is in no nebula.");
    public static float FadeDistanceSquared;
    public static NebulaView State;
}
