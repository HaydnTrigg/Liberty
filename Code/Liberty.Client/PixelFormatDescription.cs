namespace Liberty.Client;

public class PixelFormatDescription
{
    public uint Format;
    public uint BitsPerPixel;
    public uint RedWidth;
    public uint GreenWidth;
    public uint BlueWidth;
    public uint AlphaWidth;
    public bool HasAlpha;

    public static PixelFormatDescription? Of(global::Liberty.Graphics.PixelFormat format)
    {
        if ((uint)format >= FormatCount)
        {
            return s_pixelFormats[0];
        }
        return s_pixelFormats[(int)format];
    }

    internal const uint FormatCount = 15;
    internal const uint UncompressedCount = 9;
    internal static readonly PixelFormatDescription[] s_pixelFormats = new PixelFormatDescription[]
    {
        new PixelFormatDescription { Format = 0, BitsPerPixel = 0, RedWidth = 0, GreenWidth = 0, BlueWidth = 0, AlphaWidth = 0, HasAlpha = false },
        new PixelFormatDescription { Format = 1, BitsPerPixel = 8, RedWidth = 0, GreenWidth = 0, BlueWidth = 0, AlphaWidth = 0, HasAlpha = false },
        new PixelFormatDescription { Format = 2, BitsPerPixel = 24, RedWidth = 8, GreenWidth = 8, BlueWidth = 8, AlphaWidth = 0, HasAlpha = false },
        new PixelFormatDescription { Format = 3, BitsPerPixel = 16, RedWidth = 5, GreenWidth = 6, BlueWidth = 5, AlphaWidth = 0, HasAlpha = false },
        new PixelFormatDescription { Format = 4, BitsPerPixel = 16, RedWidth = 5, GreenWidth = 5, BlueWidth = 5, AlphaWidth = 0, HasAlpha = false },
        new PixelFormatDescription { Format = 5, BitsPerPixel = 16, RedWidth = 4, GreenWidth = 4, BlueWidth = 4, AlphaWidth = 4, HasAlpha = true },
        new PixelFormatDescription { Format = 6, BitsPerPixel = 16, RedWidth = 5, GreenWidth = 5, BlueWidth = 5, AlphaWidth = 1, HasAlpha = true },
        new PixelFormatDescription { Format = 7, BitsPerPixel = 32, RedWidth = 8, GreenWidth = 8, BlueWidth = 8, AlphaWidth = 8, HasAlpha = true },
        new PixelFormatDescription { Format = 8, BitsPerPixel = 32, RedWidth = 8, GreenWidth = 8, BlueWidth = 8, AlphaWidth = 0, HasAlpha = false },
        new PixelFormatDescription { Format = 9, BitsPerPixel = 0, RedWidth = 0, GreenWidth = 0, BlueWidth = 0, AlphaWidth = 0, HasAlpha = false },
        new PixelFormatDescription { Format = 10, BitsPerPixel = 0, RedWidth = 0, GreenWidth = 0, BlueWidth = 0, AlphaWidth = 1, HasAlpha = true },
        new PixelFormatDescription { Format = 11, BitsPerPixel = 0, RedWidth = 0, GreenWidth = 0, BlueWidth = 0, AlphaWidth = 0, HasAlpha = true },
        new PixelFormatDescription { Format = 12, BitsPerPixel = 0, RedWidth = 0, GreenWidth = 0, BlueWidth = 0, AlphaWidth = 0, HasAlpha = true },
        new PixelFormatDescription { Format = 13, BitsPerPixel = 0, RedWidth = 0, GreenWidth = 0, BlueWidth = 0, AlphaWidth = 0, HasAlpha = true },
        new PixelFormatDescription { Format = 14, BitsPerPixel = 0, RedWidth = 0, GreenWidth = 0, BlueWidth = 0, AlphaWidth = 0, HasAlpha = true },
    };
}
