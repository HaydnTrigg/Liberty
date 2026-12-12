namespace Liberty.Client.Images;

public abstract class UpdatableBigImageBase : BigImageBase
{
    public abstract global::Liberty.Files.FileSystems.GeneralResult UpdateTextures(global::System.Span<byte> bits, global::Liberty.Graphics.PixelFormat format, uint width, uint height, int stride);
}
