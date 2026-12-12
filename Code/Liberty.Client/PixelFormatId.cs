namespace Liberty.Client;

public class PixelFormatId
{
    public PixelFormatId()
    {
        Format = global::Liberty.Graphics.PixelFormat.Unknown;
    }

    public PixelFormatId(uint bits, uint redBits, uint greenBits, uint blueBits, uint alphaBits)
    {
        Initialize(bits, redBits, greenBits, blueBits, alphaBits);
    }

    public uint GetBits()
    {
        return PixelFormatDescription.Of(Format).BitsPerPixel;
    }

    public bool HasAlpha()
    {
        return PixelFormatDescription.Of(Format).HasAlpha;
    }

    public bool IsCompressed()
    {
        return Format >= global::Liberty.Graphics.PixelFormat.Dxt1 && Format <= global::Liberty.Graphics.PixelFormat.Dxt5;
    }

    public global::Liberty.Graphics.PixelFormat Format;

    public bool Initialize(uint bits, uint redBits, uint greenBits, uint blueBits, uint alphaBits)
    {
        for (uint formatIndex = 0; formatIndex < PixelFormatDescription.UncompressedCount; formatIndex++)
        {
            PixelFormatDescription description = PixelFormatDescription.s_pixelFormats[formatIndex];

            if (description.BitsPerPixel == bits && (alphaBits != 0) == description.HasAlpha && redBits == description.RedWidth && greenBits == description.GreenWidth &&
                blueBits == description.BlueWidth && alphaBits == description.AlphaWidth)
            {
                Format = (global::Liberty.Graphics.PixelFormat)description.Format;
                return true;
            }
        }
        Format = global::Liberty.Graphics.PixelFormat.Unknown;
        return false;
    }
}
