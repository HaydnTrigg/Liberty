
namespace Liberty.Client;
using static Liberty.Client.Colors_cpp;

public static partial class Globals
{
    public static RGBA BlinkColor()
    {
        return Blink(colorLightBlue, blinkGrey, colorYellow);
    }

    public static RGBA BlinkColor(RGBA color)
    {
        RGBA half = new();
        half.r = (byte)(color.r - FloatToInt((colorYellow.r - color.r) * -0.5f));
        half.g = (byte)(color.g - FloatToInt((colorYellow.g - color.g) * -0.5f));
        half.b = (byte)(color.b - FloatToInt((colorYellow.b - color.b) * -0.5f));
        byte level = (byte)((half.r + half.g + half.b) / 3);
        RGBA grey = new(level, level, level, 255);

        return Blink(color, grey, colorYellow);
    }
}

internal static partial class Colors_cpp
{
    internal static readonly RGBA blinkGrey = new(185, 185, 185, 255);

    internal static RGBA BlendColor(in RGBA from, in RGBA to, float f)
    {
        RGBA color = new();
        color.r = (byte)(from.r + FloatToInt((to.r - from.r) * f));
        color.g = (byte)(from.g + FloatToInt((to.g - from.g) * f));
        color.b = (byte)(from.b + FloatToInt((to.b - from.b) * f));
        color.a = (byte)(from.a + FloatToInt((to.a - from.a) * f));
        return color;
    }

    internal static RGBA Blink(in RGBA first, in RGBA middle, in RGBA last)
    {
        float t = Win3D_GetBlinkTime();
        bool phase = Win3D_GetBlink();

        if (!phase)
        {
            if (t < 0.5f)
                return BlendColor(first, middle, t * 2.0f);
            return BlendColor(middle, last, (t - 0.5f) * 2.0f);
        }

        if (t < 0.5f)
            return BlendColor(last, middle, t * 2.0f);
        return BlendColor(middle, first, (t - 0.5f) * 2.0f);
    }
}
