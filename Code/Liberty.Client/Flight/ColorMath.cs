namespace Liberty.Client.Flight;

public static class ColorMath
{
    public static Vector Modulate(in Vector color, in Vector modulator)
    {
        return new Vector(color.X * modulator.X, color.Y * modulator.Y, color.Z * modulator.Z);
    }

    public static void Saturate(ref Vector color)
    {
        color.X = color.X < 1.0f ? color.X : 1.0f;
        color.Y = color.Y < 1.0f ? color.Y : 1.0f;
        color.Z = color.Z < 1.0f ? color.Z : 1.0f;
    }
}
