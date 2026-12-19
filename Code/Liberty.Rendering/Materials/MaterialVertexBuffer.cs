using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

public readonly record struct MaterialVertexBuffer(PipelineVertexBuffer Handle, uint BaseVertex)
{
    private readonly PipelineVertexBuffer? _handle = Handle;

    public PipelineVertexBuffer Handle
    {
        get => _handle ?? PipelineVertexBuffer.None;
        init => _handle = value;
    }
}
