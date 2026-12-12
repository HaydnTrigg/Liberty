namespace Liberty.Graphics;

public static class PixelFormatExtensions
{
    public static uint BitsPerPixel(this PixelFormat format) =>
        format > PixelFormat.Unknown && format < PixelFormat.MaxUncompressed ?
            (uint)Resources.SurfaceFormats.Layout(Resources.SurfaceFormats.FromPixelFormat(format)).Bits : 0;
}
