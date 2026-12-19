using System;
using Liberty.Graphics.Resources;

namespace Liberty.Graphics;

public sealed class PipelineTexture : IDisposable
{
    public static readonly PipelineTexture None = new(null, 0, null);

    private readonly RenderPipeline? _pipeline;

    internal PipelineTexture(RenderPipeline? pipeline, uint id, Texture? resource)
    {
        _pipeline = pipeline;
        Id = id;
        Resource = resource;
    }

    internal uint Id { get; }

    internal Texture? Resource { get; set; }

    public bool IsLive => Resource != null;

    public PixelFormat Format => Resource == null ? PixelFormat.Unknown : Resource.Format;

    public uint Width => (uint)(Resource?.Width ?? 0);

    public uint Height => (uint)(Resource?.Height ?? 0);

    public bool Upload(PixelRectangle area, ReadOnlySpan<byte> pixels, int pitch) => Resource?.Upload(0, area, pixels, pitch) == true;

    public void Dispose() => _pipeline?.DestroyTexture(this);
}
