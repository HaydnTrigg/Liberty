namespace Liberty.Client.Images;

public class BigImageDescription
{
    public global::Liberty.Graphics.RenderPipeline? RenderPipeline;
    public global::Liberty.Graphics.Textures.TextureLibrary? TextureLibrary;
    public global::Liberty.Graphics.PixelFormat DestinationFormat;
    public global::Liberty.Graphics.PixelFormat SourceFormat;
    public byte[]? Bits;
    public int Width;
    public int Height;
    public int Stride;
    public BigImageRenderCallback? RenderCallback;

    public BigImageDescription(global::Liberty.Graphics.RenderPipeline? renderPipeline, global::Liberty.Graphics.Textures.TextureLibrary? textureLibrary, ref global::Liberty.Graphics.PixelFormat destinationFormat, global::System.Span<byte> bits, ref global::Liberty.Graphics.PixelFormat sourceFormat, int width, int height, int stride, BigImageRenderCallback? renderCallback)
    {
        RenderPipeline = renderPipeline;
        TextureLibrary = textureLibrary;
        DestinationFormat = destinationFormat;
        SourceFormat = sourceFormat;
        Bits = bits.ToArray();
        Width = width;
        Height = height;
        Stride = stride;
        RenderCallback = renderCallback;
    }
}
