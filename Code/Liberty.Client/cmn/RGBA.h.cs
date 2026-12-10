
namespace Liberty.Client;

public partial struct RGBA
{
    public byte r;
    public byte g;
    public byte b;

    public static implicit operator RGB(RGBA c) => new RGB { r = c.r, g = c.g, b = c.b };

    public RGBA()
    {
        r = g = b = a = 0;
    }

    public RGBA(byte red, byte green, byte blue, byte alpha)
    {
        set_rgba(red, green, blue, alpha);
    }

    public RGBA(in Vector v)
    {
        set_rgba(ClampByte(FloatToInt(v.X)), ClampByte(FloatToInt(v.Y)), ClampByte(FloatToInt(v.Z)), 255);
    }

    public void set_rgba(byte red, byte green, byte blue, byte alpha)
    {
        r = red;
        g = green;
        b = blue;
        a = alpha;
    }

    public void set(float red, float green, float blue, float alpha)
    {
        r = ClampByte(DoubleToInt(red * 255.0));
        g = ClampByte(DoubleToInt(green * 255.0));
        b = ClampByte(DoubleToInt(blue * 255.0));
        a = ClampByte(DoubleToInt(alpha * 255.0));
    }

    public readonly Vector get_vector()
    {
        return new Vector(r * (1.0f / 255.0f), g * (1.0f / 255.0f), b * (1.0f / 255.0f));
    }

    public byte a;
}

public static partial class Globals
{
    public static byte ClampByte(int value)
    {
        if (value < 0)
            value = 0;
        if (value > 255)
            value = 255;
        return (byte)value;
    }

    public static byte ColorByte(float c)
    {
        return (byte)DoubleToInt(global::System.Math.Floor(c * 255.0 + 0.5));
    }

    public static uint ColorToARGB(in RGBA c)
    {
        return (uint)((c.a << 24) | (c.r << 16) | (c.g << 8) | c.b);
    }

    public static RGBA ScaleColor(in RGBA c, float factor)
    {
        RGBA result = new();
        result.r = ClampByte(FloatToInt(c.r * factor));
        result.g = ClampByte(FloatToInt(c.g * factor));
        result.b = ClampByte(FloatToInt(c.b * factor));
        result.a = ClampByte(FloatToInt(c.a * factor));
        return result;
    }

    public static RGBA ColorToRGBA(uint color)
    {
        return new RGBA((byte)(color >> 16), (byte)(color >> 8), (byte)color, (byte)(color >> 24));
    }
}
