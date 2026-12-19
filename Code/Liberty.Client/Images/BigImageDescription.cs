using System;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Client.Images;

public class BigImageDescription
{
    public RenderPipeline? RenderPipeline;
    public TextureLibrary? TextureLibrary;
    public PixelFormat DestinationFormat;
    public PixelFormat SourceFormat;
    public byte[]? Bits;
    public int Width;
    public int Height;
    public int Stride;
    public BigImageRenderCallback? RenderCallback;

    public BigImageDescription(RenderPipeline? renderPipeline, TextureLibrary? textureLibrary, ref PixelFormat destinationFormat, Span<byte> bits, ref PixelFormat sourceFormat, int width, int height, int stride, BigImageRenderCallback? renderCallback)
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
