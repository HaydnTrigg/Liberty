using System;
using Liberty.Files.FileSystems;
using Liberty.Graphics;

namespace Liberty.Client.Images;

public abstract class UpdatableBigImageBase : BigImageBase
{
    public abstract GeneralResult UpdateTextures(Span<byte> bits, PixelFormat format, uint width, uint height, int stride);
}
