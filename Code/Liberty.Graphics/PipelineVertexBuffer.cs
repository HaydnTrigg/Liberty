using System;
using System.Runtime.InteropServices;
using Liberty.Graphics.Resources;

namespace Liberty.Graphics;

public sealed class PipelineVertexBuffer : IDisposable
{
    public static readonly PipelineVertexBuffer None = new(null);

    private readonly RenderPipeline? _pipeline;

    internal PipelineVertexBuffer(RenderPipeline? pipeline) => _pipeline = pipeline;

    internal uint Id;
    internal GeometryBuffer? Resource;

    public void Update<T>(ReadOnlySpan<T> vertices) where T : unmanaged => _pipeline?.Update(Resource, MemoryMarshal.AsBytes(vertices));

    public void Dispose() => _pipeline?.DestroyVertexBuffer(this);
}
