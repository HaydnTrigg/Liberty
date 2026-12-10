
namespace Liberty.Client.Ximage;

public partial struct BIGIMAGEUV
{
    public float u;
    public float v;
}

public partial class BIGIMAGERECT
{
    public float left;
    public float bottom;
    public float right;
    public float top;
}

public delegate void BIGIMAGERENDERPROC(uint htexture, uint color, BIGIMAGERECT? dst, global::System.Span<BIGIMAGEUV> uv);

public partial class BIGIMAGEDESC
{
    public global::Liberty.Graphics.RenderPipeline? PIPE;
    public global::Liberty.Graphics.Textures.TextureLibrary? TEXLIB;
    public global::Liberty.Graphics.PixelFormat DstFmt;
    public global::Liberty.Graphics.PixelFormat SrcFmt;
    public byte[]? pBits;
    public int Width;
    public int Height;
    public int Stride;
    public BIGIMAGERENDERPROC? RenderProc;

    public BIGIMAGEDESC(global::Liberty.Graphics.RenderPipeline? pipe, global::Liberty.Graphics.Textures.TextureLibrary? texture_library, ref global::Liberty.Graphics.PixelFormat dst_format, global::System.Span<byte> bits, ref global::Liberty.Graphics.PixelFormat src_format, int width, int height, int stride, BIGIMAGERENDERPROC? render_proc)
    {
        PIPE = pipe;
        TEXLIB = texture_library;
        DstFmt = dst_format;
        SrcFmt = src_format;
        pBits = bits.ToArray();
        Width = width;
        Height = height;
        Stride = stride;
        RenderProc = render_proc;
    }
}

public abstract partial class IBigImage
{
    public abstract void RenderRects(global::Liberty.Platform.Interop.Rect? src, global::Liberty.Platform.Interop.Rect? dst);

    public abstract void SetAlpha(float alpha);

    public abstract void SetColor(ref Vector color);
}

public abstract partial class IBigImage2 : IBigImage
{
    public abstract global::Liberty.Files.FileSystems.GenResult UpdateTextures(global::System.Span<byte> bits, ref global::Liberty.Graphics.PixelFormat format, uint width, uint height, int stride);

}

