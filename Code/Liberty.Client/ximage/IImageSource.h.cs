global using static Liberty.Client.Ximage.IImageSource_h;

namespace Liberty.Client.Ximage;
using static Liberty.Client.Ximage.Globals;

public abstract partial class IImageSource
{
    public abstract global::Liberty.Files.FileSystems.GenResult GetImage(global::Liberty.Graphics.PixelFormat desired_format, global::System.Span<byte> buffer, int buffer_stride, global::Liberty.Platform.Interop.Rect? rect = null);

    public abstract global::Liberty.Files.FileSystems.GenResult GetColorTable(ref uint out_num_colors, ref uint out_packed_argb);

    public abstract global::Liberty.Files.FileSystems.GenResult GetDimensions(ref uint out_width, ref uint out_height);

    public abstract global::Liberty.Files.FileSystems.GenResult GetPreferredFormat(ref global::Liberty.Graphics.PixelFormat out_format);
}

public static partial class Globals
{
}

public static partial class IImageSource_h
{
    public const string IID_IImageSource = "IImageSource";
}
