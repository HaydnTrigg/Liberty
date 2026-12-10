global using static Liberty.Client.Ximage.IBigImage_h;

namespace Liberty.Client.Ximage;
using static Liberty.Client.Ximage.Globals;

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
    public IImageSource? SrcImage;
    public global::Liberty.Graphics.PixelFormat DstFmt;
    public global::Liberty.Graphics.PixelFormat SrcFmt;
    public byte[]? pBits;
    public int Width;
    public int Height;
    public int Stride;
    public BIGIMAGERENDERPROC? RenderProc;

    public BIGIMAGEDESC(global::Liberty.Graphics.RenderPipeline? pipe, global::Liberty.Graphics.Textures.TextureLibrary? texture_library, IImageSource? source, ref global::Liberty.Graphics.PixelFormat dst_format, BIGIMAGERENDERPROC? render_proc)
    {
        PIPE = pipe;
        TEXLIB = texture_library;
        SrcImage = source;
        DstFmt = dst_format;
        SrcFmt = global::Liberty.Graphics.PixelFormat.Unknown;
        pBits = null;
        Width = 0;
        Height = 0;
        Stride = 0;
        RenderProc = render_proc;
    }

    public BIGIMAGEDESC(global::Liberty.Graphics.RenderPipeline? pipe, global::Liberty.Graphics.Textures.TextureLibrary? texture_library, ref global::Liberty.Graphics.PixelFormat dst_format, global::System.Span<byte> bits, ref global::Liberty.Graphics.PixelFormat src_format, int width, int height, int stride, BIGIMAGERENDERPROC? render_proc)
    {
        PIPE = pipe;
        TEXLIB = texture_library;
        SrcImage = null;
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
    public abstract void RenderSquare(global::Liberty.Platform.Interop.Rect? src, ref Vector pnts);

    public abstract void RenderRects(global::Liberty.Platform.Interop.Rect? src, global::Liberty.Platform.Interop.Rect? dst);

    public abstract void GetDimensions(ref uint out_width, ref uint out_height);

    public abstract void SetAlpha(float alpha);

    public abstract void SetColor(ref Vector color);
}

public abstract partial class IBigImage2 : IBigImage
{
    public abstract uint GetNumTextures();

    public abstract global::Liberty.Files.FileSystems.GenResult GetTexture(int index, ref uint out_htexture, ref global::Liberty.Platform.Interop.Rect out_rect);

    public abstract global::Liberty.Files.FileSystems.GenResult UpdateTextures(global::System.Span<byte> bits, ref global::Liberty.Graphics.PixelFormat format, uint width, uint height, int stride);

    public abstract global::Liberty.Files.FileSystems.GenResult Reserved(object? arg);
}

public static partial class Globals
{
    public static string? __dacom_uuidof()
    {
        return IID_IBigImage;
    }
}

public static partial class IBigImage_h
{
    public const string CLSID_BigImage = "BigImage";
    public const string IID_IBigImage = "IBigImage";
    public const string IID_IBigImage2 = "IBigImage2";
}
