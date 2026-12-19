using System;
using Liberty.Graphics.Resources;

namespace Liberty.Graphics;

public sealed class PipelineIndexBuffer : IDisposable
{
    public static readonly PipelineIndexBuffer None = new(null);

    private readonly RenderPipeline? _pipeline;

    internal PipelineIndexBuffer(RenderPipeline? pipeline) => _pipeline = pipeline;

    internal uint Id;
    internal GeometryBuffer? Resource;

    public void Update(ReadOnlySpan<ushort> indices) => _pipeline?.Update(Resource, indices);

    public void Dispose() => _pipeline?.DestroyIndexBuffer(this);
}
