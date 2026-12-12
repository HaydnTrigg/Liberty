namespace Liberty.Client.Common;

public struct Rgba
{
    public byte R;
    public byte G;
    public byte B;

    public static implicit operator Rgb(Rgba color) => new Rgb { R = color.R, G = color.G, B = color.B };

    public Rgba()
    {
        R = G = B = A = 0;
    }

    public Rgba(byte red, byte green, byte blue, byte alpha)
    {
        SetRgba(red, green, blue, alpha);
    }

    public Rgba(in Vector color)
    {
        SetRgba(ClampByte(FloatToInt(color.X)), ClampByte(FloatToInt(color.Y)), ClampByte(FloatToInt(color.Z)), 255);
    }

    public void SetRgba(byte red, byte green, byte blue, byte alpha)
    {
        R = red;
        G = green;
        B = blue;
        A = alpha;
    }

    public void Set(float red, float green, float blue, float alpha)
    {
        R = ClampByte(DoubleToInt(red * 255.0));
        G = ClampByte(DoubleToInt(green * 255.0));
        B = ClampByte(DoubleToInt(blue * 255.0));
        A = ClampByte(DoubleToInt(alpha * 255.0));
    }

    public readonly Vector GetVector()
    {
        return new Vector(R * (1.0f / 255.0f), G * (1.0f / 255.0f), B * (1.0f / 255.0f));
    }

    public byte A;

    public static byte ClampByte(int value)
    {
        if (value < 0)
            value = 0;
        if (value > 255)
            value = 255;
        return (byte)value;
    }

    public static byte ComponentToByte(float component)
    {
        return (byte)DoubleToInt(global::System.Math.Floor(component * 255.0 + 0.5));
    }

    public static uint ToArgb(in Rgba color)
    {
        return (uint)((color.A << 24) | (color.R << 16) | (color.G << 8) | color.B);
    }

    public static Rgba Scale(in Rgba color, float factor)
    {
        Rgba result = new();
        result.R = ClampByte(FloatToInt(color.R * factor));
        result.G = ClampByte(FloatToInt(color.G * factor));
        result.B = ClampByte(FloatToInt(color.B * factor));
        result.A = ClampByte(FloatToInt(color.A * factor));
        return result;
    }

    public static Rgba FromArgb(uint color)
    {
        return new Rgba((byte)(color >> 16), (byte)(color >> 8), (byte)color, (byte)(color >> 24));
    }
}
