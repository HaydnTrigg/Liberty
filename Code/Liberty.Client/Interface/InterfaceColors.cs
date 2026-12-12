using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public static class InterfaceColors
{
    public static Rgba LightBlueAlpha = new(135, 195, 224, 192);

    public static Rgba LightBlue = new(135, 195, 224, 255);

    public static Rgba Green = new(59, 191, 29, 255);

    public static Rgba Red = new(191, 29, 29, 255);

    public static Rgba Yellow = new(245, 234, 82, 255);

    public static Rgba Purple = new(136, 0, 194, 255);

    public static Rgba Blue = new(72, 72, 224, 255);

    public static Rgba Gray = new(128, 128, 128, 255);

    public static Rgba LightGreen = new(168, 251, 197, 255);

    public static Rgba Pink = new(255, 126, 253, 255);

    public static Rgba White = new(255, 255, 255, 255);

    public static Rgba Waypoint = new(206, 90, 255, 255);

    public static Rgba Blink()
    {
        return Blink(LightBlue, s_blinkGray, Yellow);
    }

    public static Rgba Blink(Rgba color)
    {
        Rgba half = new();
        half.R = (byte)(color.R - FloatToInt((Yellow.R - color.R) * -0.5f));
        half.G = (byte)(color.G - FloatToInt((Yellow.G - color.G) * -0.5f));
        half.B = (byte)(color.B - FloatToInt((Yellow.B - color.B) * -0.5f));
        byte level = (byte)((half.R + half.G + half.B) / 3);
        Rgba gray = new(level, level, level, 255);

        return Blink(color, gray, Yellow);
    }

    internal static readonly Rgba s_blinkGray = new(185, 185, 185, 255);

    internal static Rgba Blend(in Rgba start, in Rgba end, float amount)
    {
        Rgba color = new();
        color.R = (byte)(start.R + FloatToInt((end.R - start.R) * amount));
        color.G = (byte)(start.G + FloatToInt((end.G - start.G) * amount));
        color.B = (byte)(start.B + FloatToInt((end.B - start.B) * amount));
        color.A = (byte)(start.A + FloatToInt((end.A - start.A) * amount));
        return color;
    }

    internal static Rgba Blink(in Rgba first, in Rgba middle, in Rgba last)
    {
        float blinkTime = WindowManager.GetBlinkTime();
        bool phase = WindowManager.GetBlink();

        if (!phase)
        {
            if (blinkTime < 0.5f)
                return Blend(first, middle, blinkTime * 2.0f);
            return Blend(middle, last, (blinkTime - 0.5f) * 2.0f);
        }

        if (blinkTime < 0.5f)
            return Blend(last, middle, blinkTime * 2.0f);
        return Blend(middle, first, (blinkTime - 0.5f) * 2.0f);
    }
}
