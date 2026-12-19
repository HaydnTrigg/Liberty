using System;
using Liberty.Graphics;

namespace Liberty.Client.Images;

public delegate void BigImageRenderCallback(PipelineTexture texture, uint color, BigImageRectangle destination, Span<BigImageUv> tileCoordinates);
