
namespace Liberty.Client;

public static partial class Globals
{
    public static double frand()
    {
        return CRuntime.rand() * (1.0f / 32768);
    }

    public static float RandRange(float lo, float hi)
    {
        return (float)(lo + (hi - lo) * frand());
    }

    public static Vector modulate(in Vector a, in Vector b)
    {
        return new Vector(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
    }

    public static void saturate(ref Vector color)
    {
        color.X = color.X < 1.0f ? color.X : 1.0f;
        color.Y = color.Y < 1.0f ? color.Y : 1.0f;
        color.Z = color.Z < 1.0f ? color.Z : 1.0f;
    }
}
